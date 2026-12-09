//! AQW build: generic display-only SWF `EditText` text-override hook.
//!
//! Only `EditText` layout/rendering consults this module; underlying `EditText::text()` and
//! `html_text()` remain untouched original text so ActionScript, ExternalInterface, bots,
//! Maid, Quest Pinner, and boss handlers continue matching original strings without breakage.
//!
//! This module is completely language-agnostic and dormant (`ENABLED == false`) unless a host
//! or plugin pushes override tables via the C FFI (`grim_engine_text_override_*`).

use std::collections::{HashMap, HashSet};
use std::sync::atomic::{AtomicBool, AtomicU64, Ordering};
use std::sync::{Arc, OnceLock, RwLock};

const MAX_MISS_SEEN: usize = 8_192;

/// Semantic context of an `EditText` field inferred from its Flash instance name / ancestors.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
#[repr(u8)]
pub enum FieldContext {
    /// General UI labels, buttons, headers, quest/skill/item descriptions, NPC dialogues, cutscenes.
    Ui = 0,
    /// Chat history log and speech bubbles: system patterns always apply; player chat is only
    /// cached/forwarded when `translate_chat` is explicitly enabled by the host/plugin.
    ChatLog = 1,
    /// Name/proper-noun fields (player IGN, username, guild, monster, item, map, NPC):
    /// never translated so usernames/IGNs and proper nouns stay untouched.
    ProperNoun = 2,
}

/// Result of attempting to resolve a display-only override for a text segment.
#[derive(Clone, Debug, PartialEq, Eq)]
pub enum TranslateOutcome {
    /// Replacement text ready for display (from exact dictionary, pattern rule, or cache).
    Translated(String),
    /// Eligible string missed local tables and was forwarded asynchronously to the host;
    /// display original for now and relayout when `cache_generation()` advances.
    Pending,
    /// Should not be modified.
    Skip,
}

/// Generic, zero-regex pattern rule pushed by a host/plugin for 0 ms dynamic text replacement
/// (numbers, counters, progress percentages, status prefixes/suffixes, etc.).
#[derive(Clone, Debug)]
pub enum TextPattern {
    /// Case-insensitive prefix match: `match_lower` followed by `{0}`.
    /// Optionally applies exact trimmed value map (`value_map`) or substring replacements (`subs`).
    Prefix {
        match_lower: String,
        out_template: String,
        subs: Vec<(String, String)>,
        value_map: Vec<(String, String)>,
    },
    /// Case-insensitive suffix match: `{0}` followed by `match_lower`, optionally requiring
    /// `contains_lower` anywhere in the string.
    Suffix {
        match_lower: String,
        out_template: String,
        contains_lower: Option<String>,
        trim_capture: bool,
    },
    /// Case-insensitive prefix + suffix wrap: `prefix_lower` + `{0}` + `suffix_lower`.
    Wrap {
        prefix_lower: String,
        suffix_lower: String,
        out_template: String,
    },
    /// Case-insensitive prefix + middle separator: `prefix_lower` + `{0}` + `sep_lower` + `{1}`.
    Split {
        prefix_lower: String,
        sep_lower: String,
        out_template: String,
    },
}

pub type MissHandlerFn = Arc<dyn Fn(&str, FieldContext) + Send + Sync>;

#[derive(Default)]
struct OverrideStore {
    /// Exact case-insensitive dictionary (`lowercase -> replacement`).
    exact_ci: HashMap<String, String>,
    /// Exact trimmed string cache (`original -> replacement`), consulted for `Ui` (and `ChatLog`
    /// when `TRANSLATE_CHAT` is enabled).
    exact: HashMap<String, String>,
    /// Ordered generic dynamic text pattern rules.
    patterns: Vec<TextPattern>,
    /// Exact case-insensitive exclusion set (e.g. player usernames / IGNs) that must NEVER be
    /// translated in any `EditText` context.
    ignore_ci: HashSet<String>,
    /// Deduplication set of strings already forwarded to `on_miss` for the active rule set.
    miss_seen: HashSet<String>,
    /// Optional non-blocking callback invoked on cache miss.
    on_miss: Option<MissHandlerFn>,
}

static ENABLED: AtomicBool = AtomicBool::new(false);
static TRANSLATE_CHAT: AtomicBool = AtomicBool::new(false);
static LANG_GEN: AtomicU64 = AtomicU64::new(0);
static CACHE_GEN: AtomicU64 = AtomicU64::new(0);
static STORE: OnceLock<RwLock<OverrideStore>> = OnceLock::new();

fn store() -> &'static RwLock<OverrideStore> {
    STORE.get_or_init(|| RwLock::new(OverrideStore::default()))
}

#[inline]
pub fn is_enabled() -> bool {
    ENABLED.load(Ordering::Relaxed)
}

#[inline]
pub fn is_chat_enabled() -> bool {
    TRANSLATE_CHAT.load(Ordering::Relaxed)
}

/// Toggles display-only SWF text overrides on or off. Bumps `lang_generation` so all visible
/// non-editable `EditText` instances relayout immediately.
pub fn set_enabled(on: bool) {
    let prev = ENABLED.swap(on, Ordering::SeqCst);
    if prev != on {
        LANG_GEN.fetch_add(1, Ordering::Release);
    }
}

#[inline]
pub fn lang_generation() -> u64 {
    LANG_GEN.load(Ordering::Acquire)
}

#[inline]
pub fn cache_generation() -> u64 {
    CACHE_GEN.load(Ordering::Acquire)
}

/// Bumps cache generation so previously pending `EditText` instances relayout.
pub fn notify_cache_updated() {
    CACHE_GEN.fetch_add(1, Ordering::Release);
}

/// Replaces or merges override tables pushed by the host/plugin.
///
/// Returns `true` when the stage needs to relayout (e.g. tables changed, `translate_chat` toggled,
/// or a newly ignored name collided with an active translation). Pure `ignore` updates for names
/// that do not collide with any dictionary/cache entry return `false` so crowded rooms never
/// trigger needless full-stage `EditText` relayouts.
pub fn load_overrides(
    dict: Option<Vec<(String, String)>>,
    cache: Option<Vec<(String, String)>>,
    patterns: Option<Vec<TextPattern>>,
    ignore: Option<Vec<String>>,
    translate_chat: Option<bool>,
    clear_existing: bool,
) -> bool {
    let mut bump_lang = clear_existing;
    let mut bump_cache = false;

    if let Some(chat_on) = translate_chat {
        let prev = TRANSLATE_CHAT.swap(chat_on, Ordering::SeqCst);
        if prev != chat_on {
            bump_lang = true;
        }
    }

    if let Ok(mut guard) = store().write() {
        if clear_existing {
            guard.exact_ci.clear();
            guard.exact.clear();
            guard.patterns.clear();
            guard.ignore_ci.clear();
            guard.miss_seen.clear();
        } else if translate_chat.is_some() && bump_lang {
            // Re-evaluate previously skipped/seen chat lines when chat translation toggles.
            guard.miss_seen.clear();
        }

        if let Some(entries) = dict {
            for (k, v) in entries {
                let key = k.trim().to_ascii_lowercase();
                let val = v.trim().to_string();
                if !key.is_empty() && !val.is_empty() {
                    guard.exact_ci.insert(key, val);
                    bump_cache = true;
                }
            }
        }
        if let Some(entries) = cache {
            for (k, v) in entries {
                let key = k.trim().to_string();
                let val = v.trim().to_string();
                if !key.is_empty() && !val.is_empty() {
                    guard.miss_seen.remove(&key);
                    guard.exact.insert(key, val);
                    bump_cache = true;
                }
            }
        }
        if let Some(pats) = patterns {
            if clear_existing {
                guard.patterns = pats;
            } else if !pats.is_empty() {
                guard.patterns.extend(pats);
                bump_cache = true;
            }
        }
        if let Some(names) = ignore {
            for name in names {
                let norm = name.trim().to_ascii_lowercase();
                if norm.len() >= 2 && guard.ignore_ci.insert(norm.clone()) {
                    // Only force a stage relayout if this IGN could actually have been translated.
                    if guard.exact_ci.contains_key(&norm)
                        || guard.exact.keys().any(|k| k.eq_ignore_ascii_case(&norm))
                    {
                        bump_lang = true;
                    }
                }
            }
        }
    }

    if bump_lang {
        LANG_GEN.fetch_add(1, Ordering::Release);
        true
    } else if bump_cache {
        CACHE_GEN.fetch_add(1, Ordering::Release);
        true
    } else {
        false
    }
}

/// Clears all override tables, disables text overrides, and bumps `lang_generation` so the stage
/// reverts to original SWF text immediately.
pub fn clear_overrides() {
    ENABLED.store(false, Ordering::SeqCst);
    TRANSLATE_CHAT.store(false, Ordering::SeqCst);
    if let Ok(mut guard) = store().write() {
        guard.exact_ci.clear();
        guard.exact.clear();
        guard.patterns.clear();
        guard.ignore_ci.clear();
        guard.miss_seen.clear();
    }
    LANG_GEN.fetch_add(1, Ordering::Release);
}

/// Installs or removes the asynchronous miss callback invoked when an eligible string is not
/// present in the in-memory override store.
pub fn set_miss_handler(handler: Option<MissHandlerFn>) {
    if let Ok(mut guard) = store().write() {
        guard.on_miss = handler;
        guard.miss_seen.clear();
    }
}

/// Looks up a display-only override for `text` in the given `FieldContext`.
///
/// Hot path (dictionary, patterns, cache) executes purely in-memory with zero FFI round-trips.
pub fn translate(text: &str, ctx: FieldContext) -> TranslateOutcome {
    if !is_enabled() || text.is_empty() {
        return TranslateOutcome::Skip;
    }

    // Never translate proper-noun fields (player IGNs, usernames, guild/monster/item/map names).
    if ctx == FieldContext::ProperNoun {
        return TranslateOutcome::Skip;
    }

    // When `Translate chat` is unchecked, leave chat logs and speech bubbles 100% untouched.
    let chat_on = is_chat_enabled();
    if ctx == FieldContext::ChatLog && !chat_on {
        return TranslateOutcome::Skip;
    }

    let trimmed = text.trim();
    if trimmed.is_empty() {
        return TranslateOutcome::Skip;
    }

    // In chat logs, HTML <font> spans often isolate the speaker tag (e.g. "Shadow:",
    // "[Guild] Shadow:", "From King:"). Never translate standalone speaker tags ending in ':'.
    if ctx == FieldContext::ChatLog && trimmed.ends_with(':') {
        return TranslateOutcome::Skip;
    }

    let lower = trimmed.to_ascii_lowercase();

    // Fast read-locked lookup path (0 ms, zero contention across readers).
    let miss_candidate = {
        let Ok(guard) = store().read() else {
            return TranslateOutcome::Skip;
        };

        // 0. Never translate known usernames / IGNs (exact, `<AFK> Name`, or `Name:`).
        if is_ignored_name(&lower, &guard.ignore_ci) {
            return TranslateOutcome::Skip;
        }

        // 1. Exact case-insensitive dictionary match.
        if let Some(hit) = guard.exact_ci.get(&lower) {
            return TranslateOutcome::Translated(match_case(trimmed, hit));
        }
        // Also retry without trailing ':', '!', or '?' (e.g. "Options:", "Accept!").
        if let Some(last) = trimmed.chars().last()
            && matches!(last, ':' | '!' | '?')
        {
            let stem = trimmed[..trimmed.len() - last.len_utf8()].trim_end();
            if !stem.is_empty()
                && !guard.ignore_ci.contains(&lower[..stem.len()])
                && let Some(hit) = guard.exact_ci.get(&lower[..stem.len()])
            {
                let mut out = match_case(stem, hit);
                out.push(last);
                return TranslateOutcome::Translated(out);
            }
        }

        // 2. Generic dynamic text pattern rules (0 ms).
        for pat in &guard.patterns {
            if let Some(hit) = apply_pattern(pat, trimmed, &lower) {
                return TranslateOutcome::Translated(hit);
            }
        }

        // For ChatLog fields, only consult online cache / miss callback when `translate_chat` is on.
        if ctx == FieldContext::ChatLog && !chat_on {
            return TranslateOutcome::Skip;
        }

        // 3. Exact trimmed cache match (0 ms).
        if let Some(hit) = guard.exact.get(trimmed) {
            return TranslateOutcome::Translated(hit.clone());
        }

        // 4. Check whether a host miss callback is registered and the string is eligible.
        let eligible = match ctx {
            FieldContext::Ui => passes_cheap_miss_filter(trimmed),
            FieldContext::ChatLog => chat_on && passes_cheap_chat_miss_filter(trimmed),
            FieldContext::ProperNoun => false,
        };
        if guard.on_miss.is_none() || !eligible {
            return TranslateOutcome::Skip;
        }
        if guard.miss_seen.contains(trimmed) {
            return TranslateOutcome::Pending;
        }
        true
    };

    if !miss_candidate {
        return TranslateOutcome::Skip;
    }

    // Record in `miss_seen` and clone the callback handle before dropping the write lock so the
    // callback never runs while holding the store lock.
    let cb = {
        let Ok(mut guard) = store().write() else {
            return TranslateOutcome::Skip;
        };
        if let Some(hit) = guard.exact.get(trimmed) {
            return TranslateOutcome::Translated(hit.clone());
        }
        if guard.miss_seen.contains(trimmed) {
            return TranslateOutcome::Pending;
        }
        if guard.miss_seen.len() >= MAX_MISS_SEEN {
            guard.miss_seen.clear();
        }
        guard.miss_seen.insert(trimmed.to_string());
        guard.on_miss.clone()
    };

    if let Some(handler) = cb {
        handler(trimmed, ctx);
        TranslateOutcome::Pending
    } else {
        TranslateOutcome::Skip
    }
}

fn is_ignored_name(lower: &str, ignore_ci: &HashSet<String>) -> bool {
    if ignore_ci.is_empty() {
        return false;
    }
    if ignore_ci.contains(lower) {
        return true;
    }
    if let Some(rest) = lower.strip_prefix("<afk> ")
        && ignore_ci.contains(rest.trim())
    {
        return true;
    }
    if let Some(stem) = lower.strip_suffix(':')
        && ignore_ci.contains(stem.trim())
    {
        return true;
    }
    false
}

/// Preserves ALL-CAPS styling when the original label was ALL-CAPS (e.g. `"OPTIONS"` -> `"PENGATURAN"`).
fn match_case(original: &str, replacement: &str) -> String {
    let has_alpha = original.chars().any(|c| c.is_ascii_alphabetic());
    let all_upper = has_alpha
        && original
            .chars()
            .filter(|c| c.is_ascii_alphabetic())
            .all(|c| c.is_ascii_uppercase());
    if all_upper && original.len() <= 24 {
        replacement.to_uppercase()
    } else {
        replacement.to_string()
    }
}

fn apply_pattern(pat: &TextPattern, s: &str, lower: &str) -> Option<String> {
    match pat {
        TextPattern::Prefix {
            match_lower,
            out_template,
            subs,
            value_map,
        } => {
            if !lower.starts_with(match_lower.as_str()) || !s.is_char_boundary(match_lower.len()) {
                return None;
            }
            let rest = &s[match_lower.len()..];
            let captured = if !value_map.is_empty() {
                let rest_key = rest.trim().to_ascii_lowercase();
                value_map
                    .iter()
                    .find(|(k, _)| k == &rest_key)
                    .map(|(_, v)| v.clone())
                    .unwrap_or_else(|| rest.to_string())
            } else if !subs.is_empty() {
                let mut tmp = rest.to_string();
                for (from, to) in subs {
                    tmp = tmp.replace(from.as_str(), to.as_str());
                }
                tmp
            } else {
                rest.to_string()
            };
            Some(out_template.replace("{0}", &captured))
        }
        TextPattern::Suffix {
            match_lower,
            out_template,
            contains_lower,
            trim_capture,
        } => {
            if let Some(req) = contains_lower
                && !lower.contains(req.as_str())
            {
                return None;
            }
            if !lower.ends_with(match_lower.as_str()) {
                return None;
            }
            let cut = s.len().checked_sub(match_lower.len())?;
            if !s.is_char_boundary(cut) {
                return None;
            }
            let prefix = if *trim_capture {
                s[..cut].trim()
            } else {
                &s[..cut]
            };
            Some(out_template.replace("{0}", prefix))
        }
        TextPattern::Wrap {
            prefix_lower,
            suffix_lower,
            out_template,
        } => {
            if !lower.starts_with(prefix_lower.as_str())
                || !lower.ends_with(suffix_lower.as_str())
                || s.len() < prefix_lower.len() + suffix_lower.len()
            {
                return None;
            }
            let start = prefix_lower.len();
            let end = s.len() - suffix_lower.len();
            if !s.is_char_boundary(start) || !s.is_char_boundary(end) {
                return None;
            }
            Some(out_template.replace("{0}", &s[start..end]))
        }
        TextPattern::Split {
            prefix_lower,
            sep_lower,
            out_template,
        } => {
            if !lower.starts_with(prefix_lower.as_str()) || !s.is_char_boundary(prefix_lower.len())
            {
                return None;
            }
            let rest = &s[prefix_lower.len()..];
            let rest_lower = &lower[prefix_lower.len()..];
            let sep_idx = rest_lower.find(sep_lower.as_str())?;
            let right_start = sep_idx + sep_lower.len();
            if !rest.is_char_boundary(sep_idx) || !rest.is_char_boundary(right_start) {
                return None;
            }
            let left = rest[..sep_idx].trim();
            let right = rest[right_start..].trim();
            Some(
                out_template
                    .replace("{0}", left)
                    .replace("{1}", right),
            )
        }
    }
}

/// Fast language-agnostic sanity filter for general UI strings.
fn passes_cheap_miss_filter(text: &str) -> bool {
    let len = text.len();
    if !(4..=1500).contains(&len) || !text.contains(' ') {
        return false;
    }
    if text.starts_with('/')
        || text.starts_with('[')
        || text.starts_with('<')
        || (text.starts_with('*') && text.ends_with('*'))
    {
        return false;
    }
    let lower_head: String = text.chars().take(8).map(|c| c.to_ascii_lowercase()).collect();
    if lower_head.starts_with("http://")
        || lower_head.starts_with("https://")
        || lower_head.starts_with("www.")
    {
        return false;
    }
    text.bytes().filter(|b| b.is_ascii_alphabetic()).count() >= 4
}

/// Fast sanity filter for chat lines and speech bubbles when `translate_chat` is enabled.
/// Allows `[Guild] Player: msg` and short chat messages, while skipping slash commands, URLs,
/// `<AFK>` tags, and `*aura fades*` notices.
fn passes_cheap_chat_miss_filter(text: &str) -> bool {
    let len = text.len();
    if !(2..=600).contains(&len) {
        return false;
    }
    if text.starts_with('/')
        || text.starts_with('<')
        || text.ends_with(':')
        || (text.starts_with('*') && text.ends_with('*'))
    {
        return false;
    }
    let lower_head: String = text.chars().take(8).map(|c| c.to_ascii_lowercase()).collect();
    if lower_head.starts_with("http://")
        || lower_head.starts_with("https://")
        || lower_head.starts_with("www.")
    {
        return false;
    }
    text.bytes().filter(|b| b.is_ascii_alphabetic()).count() >= 2
}
