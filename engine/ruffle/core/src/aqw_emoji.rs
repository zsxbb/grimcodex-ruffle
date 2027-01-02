//! AQW build: display-only in-game chat & speech-bubble emoji registry and per-frame placement
//! collector.
//!
//! `EditText::render_layout_box` consults this module for read-only chat logs and speech bubbles:
//! matching `:code:` tokens are hidden from glyph rendering (leaving clean layout space while
//! keeping ActionScript `EditText::text()` untouched) and their exact movie-space bounding boxes
//! are recorded so the desktop `egui` overlay can draw animated GIF / PNG emojis on top.

use std::collections::HashSet;
use std::sync::atomic::{AtomicBool, AtomicU64, Ordering};
use std::sync::{Arc, Mutex, OnceLock, RwLock};

pub(crate) const MAX_EMOJIS_PER_BOX: usize = 6;
const MAX_PLACEMENTS_PER_FRAME: usize = 96;

/// A single visible `:code:` emoji instance recorded during stage rendering.
#[derive(Clone, Debug)]
pub struct EmojiPlacement {
    pub code: String,
    /// Emoji square in movie-space pixels `(x_min, y_min, x_max, y_max)`.
    pub movie_rect: (f64, f64, f64, f64),
    /// Optional rounded square white speech-bubble card drawn behind pure-emoji bubbles
    /// in movie-space pixels `(x_min, y_min, x_max, y_max)`.
    pub bubble_box: Option<(f64, f64, f64, f64)>,
    /// Containing `EditText` clip rectangle in movie-space pixels `(x_min, y_min, x_max, y_max)`.
    pub clip_rect: (f64, f64, f64, f64),
    /// Effective opacity (`0.0..=1.0`) from the `EditText` color transform.
    pub alpha: f32,
    /// `true` when rendered inside a character speech bubble (drawn larger than chat log).
    pub is_bubble: bool,
}

static HAS_EMOJIS: AtomicBool = AtomicBool::new(false);
static HAS_ACTIVE_PLACEMENTS: AtomicBool = AtomicBool::new(false);
static HAS_ACTIVE_BUBBLES: AtomicBool = AtomicBool::new(false);
static EMOJI_GEN: AtomicU64 = AtomicU64::new(0);

static KNOWN_CODES: OnceLock<RwLock<HashSet<String>>> = OnceLock::new();
static PENDING_PLACEMENTS: OnceLock<Mutex<Vec<EmojiPlacement>>> = OnceLock::new();
static ACTIVE_PLACEMENTS: OnceLock<Mutex<Arc<Vec<EmojiPlacement>>>> = OnceLock::new();

fn known_codes() -> &'static RwLock<HashSet<String>> {
    KNOWN_CODES.get_or_init(|| RwLock::new(HashSet::new()))
}

fn pending_placements() -> &'static Mutex<Vec<EmojiPlacement>> {
    PENDING_PLACEMENTS.get_or_init(|| Mutex::new(Vec::new()))
}

fn active_placements() -> &'static Mutex<Arc<Vec<EmojiPlacement>>> {
    ACTIVE_PLACEMENTS.get_or_init(Default::default)
}

#[inline]
pub fn has_emojis() -> bool {
    HAS_EMOJIS.load(Ordering::Relaxed)
}

#[inline]
pub fn has_active_placements() -> bool {
    HAS_ACTIVE_PLACEMENTS.load(Ordering::Relaxed)
}

#[inline]
pub fn has_active_bubbles() -> bool {
    HAS_ACTIVE_BUBBLES.load(Ordering::Relaxed)
}

#[inline]
pub fn generation() -> u64 {
    EMOJI_GEN.load(Ordering::Acquire)
}

/// Replaces the set of known lowercase emoji codes discovered in `data/emoji/`.
pub fn set_known_codes<I: IntoIterator<Item = String>>(codes: I) {
    let mut set = HashSet::new();
    for code in codes {
        let norm = code.trim().to_ascii_lowercase();
        if !norm.is_empty() && norm.len() <= 32 {
            set.insert(norm);
        }
    }
    let non_empty = !set.is_empty();
    if let Ok(mut guard) = known_codes().write() {
        *guard = set;
    }
    HAS_EMOJIS.store(non_empty, Ordering::SeqCst);
    EMOJI_GEN.fetch_add(1, Ordering::Release);
}

/// Starts collecting emoji placements for a newly walked frame.
pub fn begin_frame() {
    if !has_emojis() {
        if has_active_placements() {
            if let Ok(mut active) = active_placements().lock() {
                *active = Arc::default();
            }
            HAS_ACTIVE_PLACEMENTS.store(false, Ordering::Relaxed);
            HAS_ACTIVE_BUBBLES.store(false, Ordering::Relaxed);
        }
        return;
    }
    if let Ok(mut pending) = pending_placements().lock() {
        pending.clear();
    }
}

/// Records one visible emoji placement during `EditText::render_layout_box`.
pub fn record_placement(placement: EmojiPlacement) {
    if let Ok(mut pending) = pending_placements().lock()
        && pending.len() < MAX_PLACEMENTS_PER_FRAME
    {
        pending.push(placement);
    }
}

/// Commits the walked frame's placements as the active snapshot for the desktop overlay.
pub fn end_frame() {
    if !has_emojis() {
        return;
    }
    let next = if let Ok(mut pending) = pending_placements().lock() {
        std::mem::take(&mut *pending)
    } else {
        Vec::new()
    };
    let any = !next.is_empty();
    let any_bubble = next.iter().any(|p| p.is_bubble);
    if let Ok(mut active) = active_placements().lock() {
        // A renderer can retain an older snapshot without blocking the next frame.
        let mut previous = if let Some(buffer) = Arc::get_mut(&mut *active) {
            std::mem::replace(buffer, next)
        } else {
            *active = Arc::new(next);
            Vec::new()
        };
        drop(active);
        previous.clear();
        if let Ok(mut pending) = pending_placements().lock() {
            *pending = previous;
        }
    }
    HAS_ACTIVE_PLACEMENTS.store(any, Ordering::Relaxed);
    HAS_ACTIVE_BUBBLES.store(any_bubble, Ordering::Relaxed);
}

/// Returns a snapshot of the active frame's visible emoji placements.
pub fn snapshot_placements() -> Arc<Vec<EmojiPlacement>> {
    active_placements()
        .lock()
        .map(|g| Arc::clone(&*g))
        .unwrap_or_default()
}

/// Returns `true` when `text` contains at least one known `:code:` emoji token and no other
/// non-whitespace characters (e.g. `":kekw:"` or `":kekw: :clappepe:"`).
pub fn is_pure_emoji_text(text: &str) -> bool {
    let spans = find_emoji_spans(text);
    !spans.is_empty()
        && text
            .chars()
            .enumerate()
            .all(|(ci, ch)| ch.is_whitespace() || spans.iter().any(|(s, e, _)| ci >= *s && ci < *e))
}

/// Finds valid `:code:` emoji tokens in `text`, returning `(char_start, char_end_exclusive, code)`
/// where indices are Unicode scalar (`char`) positions matching `Font::evaluate`'s `pos`.
///
/// Works anywhere in a message (start, middle, end, multiple emojis) while avoiding false matches
/// inside timestamps (`12:30`), URLs (`https://`), or speaker prefixes (`Shadow:kekw:`).
pub fn find_emoji_spans(text: &str) -> Vec<(usize, usize, String)> {
    if !has_emojis() || text.len() < 3 || !text.contains(':') {
        return Vec::new();
    }

    let Ok(codes) = known_codes().read() else {
        return Vec::new();
    };
    if codes.is_empty() {
        return Vec::new();
    }

    // Positions are Unicode scalar indices. Only the bounded ASCII token needs storage.
    let mut out = Vec::new();
    let mut left_ok = true;
    let mut skip_until = 0;
    let mut scratch = [0u8; 32];
    for (i, (byte, ch)) in text.char_indices().enumerate() {
        let opening = left_ok && ch == ':' && i >= skip_until;
        left_ok = ch.is_whitespace() || matches!(ch, '(' | '[' | '{' | '"' | '\'' | '>');
        if !opening {
            continue;
        }
        let tail = &text[byte + 1..];
        let mut len = 0;
        for b in tail.bytes().take(scratch.len()) {
            if !(b.is_ascii_alphanumeric() || matches!(b, b'_' | b'-')) {
                break;
            }
            scratch[len] = b.to_ascii_lowercase();
            len += 1;
        }
        if len == 0 || tail.as_bytes().get(len) != Some(&b':') {
            continue;
        }
        if let Some(next) = tail[len + 1..].chars().next()
            && !next.is_whitespace()
            && !matches!(next, '.' | ',' | '!' | '?' | ')' | ']' | '}' | '"' | '\'' | ';' | ':' | '<')
        {
            continue;
        }
        let code = std::str::from_utf8(&scratch[..len]).expect("ASCII emoji code");
        if codes.contains(code) {
            skip_until = i + len + 2;
            out.push((i, skip_until, code.to_owned()));
            if out.len() == MAX_EMOJIS_PER_BOX {
                break;
            }
        }
    }

    out
}

