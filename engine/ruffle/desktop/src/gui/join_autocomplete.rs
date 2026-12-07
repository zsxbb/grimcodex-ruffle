use egui::text::{LayoutJob, TextFormat};
use egui::{
    Area, Color32, CornerRadius, FontId, Frame, Id, Margin, Order, Rect, Sense, Stroke, pos2, vec2,
};
use ruffle_core::{FocusedEditTextState, Player};
use std::path::PathBuf;
use std::time::{Duration, Instant, SystemTime};
use winit::keyboard::{Key, NamedKey};

const EMBEDDED_MAP_CSV: &str = include_str!("../../../../../data/locations_mapnames.csv");
const RELOAD_CHECK_INTERVAL: Duration = Duration::from_secs(5);

const MAX_VISIBLE: usize = 4;
const POPUP_MIN_WIDTH: f32 = 210.0;
const POPUP_MAX_WIDTH: f32 = 275.0;
const ROW_HEIGHT: f32 = 18.0;

// Visual palette matching user spec:
// `/join` = blue, `map_name` = white, `slug` = dark gray
// Note: egui Color32 uses premultiplied alpha (RGB must be <= A).
const COLOR_BG: Color32 = Color32::from_rgba_premultiplied(15, 17, 22, 236);
const COLOR_BORDER: Color32 = Color32::from_rgb(50, 56, 68);
const COLOR_SELECTED_BG: Color32 = Color32::from_rgba_premultiplied(14, 30, 56, 62);
const COLOR_HOVER_BG: Color32 = Color32::from_rgba_premultiplied(20, 20, 20, 20);
const COLOR_JOIN_BLUE: Color32 = Color32::from_rgb(96, 165, 250);
const COLOR_MAP_WHITE: Color32 = Color32::from_rgb(245, 247, 250);
const COLOR_SLUG_DARK_GRAY: Color32 = Color32::from_rgb(112, 118, 130);

#[derive(Debug, Clone)]
pub struct MapEntry {
    pub map_name: String,
    pub map_name_lower: String,
    pub slug: String,
    pub slug_lower: String,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum KeyAction {
    NotHandled,
    /// Selection or visibility changed; GUI needs redraw.
    UiChanged,
    /// Chatbox EditText was updated; both movie and GUI need redraw.
    TextUpdated,
}

#[derive(Debug, Clone, PartialEq, Eq)]
struct ExternalCsvSignature {
    path: PathBuf,
    modified: Option<SystemTime>,
    len: u64,
}

pub struct JoinAutocomplete {
    entries: Vec<MapEntry>,
    loaded_source: Option<ExternalCsvSignature>,
    last_reload_check: Instant,
    active_state: Option<FocusedEditTextState>,
    last_text: String,
    dismissed_text: Option<String>,
    matches: Vec<usize>,
    selected: usize,
    /// Tracks whether we consumed KeyDown for Tab/Up/Down/Esc so we can eat the matching KeyUp.
    consumed_nav_key: bool,
}

impl JoinAutocomplete {
    pub fn new() -> Self {
        let (entries, loaded_source) = load_map_entries();
        tracing::info!(
            "Loaded {} AQW /join autocomplete map entries",
            entries.len()
        );
        Self {
            entries,
            loaded_source,
            last_reload_check: Instant::now(),
            active_state: None,
            last_text: String::new(),
            dismissed_text: None,
            matches: Vec::new(),
            selected: 0,
            consumed_nav_key: false,
        }
    }

    pub fn is_visible(&self) -> bool {
        self.active_state.is_some() && !self.matches.is_empty()
    }

    pub fn take_consumed_nav_key(&mut self) -> bool {
        std::mem::take(&mut self.consumed_nav_key)
    }

    /// Synchronizes autocomplete state from the player's currently focused editable `EditText`.
    pub fn sync_from_player(&mut self, player: &mut Player) {
        let Some(state) = player.focused_edit_text_state() else {
            self.clear();
            return;
        };

        if self.dismissed_text.as_deref() == Some(state.text.as_str()) {
            self.active_state = None;
            self.matches.clear();
            self.last_text = state.text;
            return;
        }
        // Text changed since dismissal -> re-enable autocomplete.
        if self.dismissed_text.is_some() {
            self.dismissed_text = None;
        }

        let Some(query) = parse_join_query(&state.text) else {
            self.active_state = None;
            self.matches.clear();
            self.selected = 0;
            self.last_text = state.text;
            return;
        };

        // Only check disk for hot-reloaded CSV when the user is actually typing `/join ...`
        // so regular chat typing never hits synchronous filesystem metadata syscalls.
        self.maybe_reload_external_csv();

        let text_changed = state.text != self.last_text;
        if text_changed || self.active_state.is_none() {
            self.matches = compute_matches(&self.entries, query, MAX_VISIBLE);
            if text_changed {
                self.selected = 0;
            } else if self.selected >= self.matches.len() {
                self.selected = 0;
            }
            self.last_text = state.text.clone();
        }

        if self.matches.is_empty() {
            self.active_state = None;
        } else {
            self.active_state = Some(state);
        }
    }

    /// Handles `Tab`, `ArrowUp`, `ArrowDown`, and `Escape` when the `/join` popup is active.
    pub fn handle_key_pressed(&mut self, logical_key: &Key, player: &mut Player) -> KeyAction {
        if !matches!(
            logical_key,
            Key::Named(
                NamedKey::Tab | NamedKey::ArrowUp | NamedKey::ArrowDown | NamedKey::Escape
            )
        ) {
            return KeyAction::NotHandled;
        }

        // Always sync first so fast typing followed immediately by Tab uses the latest text.
        self.sync_from_player(player);

        if !self.is_visible() {
            return KeyAction::NotHandled;
        }

        match logical_key {
            Key::Named(NamedKey::Tab) => {
                self.consumed_nav_key = true;
                if self.apply_completion(self.selected, player) {
                    KeyAction::TextUpdated
                } else {
                    KeyAction::UiChanged
                }
            }
            Key::Named(NamedKey::ArrowDown) => {
                self.consumed_nav_key = true;
                if !self.matches.is_empty() {
                    self.selected = (self.selected + 1) % self.matches.len();
                }
                KeyAction::UiChanged
            }
            Key::Named(NamedKey::ArrowUp) => {
                self.consumed_nav_key = true;
                if !self.matches.is_empty() {
                    self.selected = if self.selected == 0 {
                        self.matches.len() - 1
                    } else {
                        self.selected - 1
                    };
                }
                KeyAction::UiChanged
            }
            Key::Named(NamedKey::Escape) => {
                self.consumed_nav_key = true;
                self.dismissed_text = Some(self.last_text.clone());
                self.active_state = None;
                self.matches.clear();
                KeyAction::UiChanged
            }
            _ => KeyAction::NotHandled,
        }
    }

    /// Completes the selected map into the chatbox as `/join <map_name>` and closes the popup.
    fn apply_completion(&mut self, match_pos: usize, player: &mut Player) -> bool {
        let Some(&entry_idx) = self.matches.get(match_pos) else {
            return false;
        };
        let next_text = format!("/join {}", self.entries[entry_idx].map_name);

        let updated = if self.last_text.eq_ignore_ascii_case(&next_text) {
            false
        } else {
            player.set_focused_edit_text(&next_text)
        };

        self.last_text = next_text.clone();
        self.dismissed_text = Some(next_text);
        self.active_state = None;
        self.matches.clear();
        self.selected = 0;

        updated
    }

    /// Updates from `player` and renders the floating completion popup above the chatbox.
    /// Returns `true` if clicking an item updated the Flash `EditText` (caller should re-render movie).
    pub fn show(
        &mut self,
        egui_ctx: &egui::Context,
        player: &mut Player,
        movie_to_window: impl Fn(f64, f64) -> (f64, f64),
    ) -> bool {
        // Fast path: when no `/join` popup is open, skip per-frame player arena/bounds queries.
        // Typing (`KeyboardInput` / `Ime::Commit`) calls `sync_from_player` directly.
        if !self.is_visible() {
            return false;
        }
        self.sync_from_player(player);

        let Some(state) = self.active_state.clone() else {
            return false;
        };
        if self.matches.is_empty() {
            return false;
        }

        let ppp = egui_ctx.pixels_per_point().max(1.0);
        let (x_min, y_min, x_max, y_max) = state.movie_rect;
        let (win_x0, win_y0) = movie_to_window(x_min, y_min);
        let (win_x1, win_y1) = movie_to_window(x_max, y_max);

        let chat_left = (win_x0 as f32) / ppp;
        let chat_top = (win_y0 as f32) / ppp;
        let chat_right = (win_x1 as f32) / ppp;
        let chat_bottom = (win_y1 as f32) / ppp;
        let chat_width = (chat_right - chat_left).abs();

        let screen = egui_ctx.content_rect();
        let popup_width = chat_width
            .clamp(POPUP_MIN_WIDTH, POPUP_MAX_WIDTH)
            .min((screen.width() - 12.0).max(160.0));

        let rows_h = self.matches.len() as f32 * ROW_HEIGHT;
        let padding_v = 6.0;
        let estimated_h = rows_h + padding_v;

        // Place directly above the chat input; fall back below if near the top edge.
        let mut popup_x = chat_left;
        if popup_x + popup_width > screen.right() - 6.0 {
            popup_x = (screen.right() - 6.0 - popup_width).max(screen.left() + 6.0);
        }
        popup_x = popup_x.max(screen.left() + 6.0);

        let mut popup_y = chat_top - estimated_h - 4.0;
        if popup_y < screen.top() + 6.0 {
            popup_y = (chat_bottom + 4.0)
                .min((screen.bottom() - estimated_h - 6.0).max(screen.top() + 6.0));
        }

        let mut clicked_pos: Option<usize> = None;

        Area::new(Id::new("grimcodex_join_autocomplete"))
            .order(Order::Foreground)
            .fixed_pos(pos2(popup_x, popup_y))
            .interactable(true)
            .show(egui_ctx, |ui| {
                Frame::NONE
                    .fill(COLOR_BG)
                    .stroke(Stroke::new(1.0, COLOR_BORDER))
                    .corner_radius(CornerRadius::same(5))
                    .inner_margin(Margin::symmetric(4, 3))
                    .show(ui, |ui| {
                        ui.set_width(popup_width - 8.0);
                        ui.spacing_mut().item_spacing = vec2(0.0, 0.0);

                        for (pos, &entry_idx) in self.matches.iter().enumerate() {
                            let entry = &self.entries[entry_idx];
                            let is_selected = pos == self.selected;

                            let (rect, response) = ui.allocate_exact_size(
                                vec2(ui.available_width(), ROW_HEIGHT),
                                Sense::click(),
                            );

                            if response.hovered() {
                                self.selected = pos;
                            }
                            if response.clicked() {
                                clicked_pos = Some(pos);
                            }

                            let painter = ui.painter();
                            if is_selected {
                                painter.rect_filled(
                                    rect,
                                    CornerRadius::same(3),
                                    COLOR_SELECTED_BG,
                                );
                                // Crisp blue accent bar on the left of the active row.
                                let accent = Rect::from_min_max(
                                    pos2(rect.left() + 1.0, rect.top() + 2.5),
                                    pos2(rect.left() + 3.0, rect.bottom() - 2.5),
                                );
                                painter.rect_filled(accent, CornerRadius::same(1), COLOR_JOIN_BLUE);
                            } else if response.hovered() {
                                painter.rect_filled(rect, CornerRadius::same(3), COLOR_HOVER_BG);
                            }

                            let job = build_row_layout_job(entry, ui.available_width() - 12.0);
                            let galley = painter.layout_job(job);
                            let text_y = rect.center().y - galley.size().y * 0.5;
                            painter.galley(
                                pos2(rect.left() + 7.0, text_y),
                                galley,
                                COLOR_MAP_WHITE,
                            );
                        }
                    });
            });

        if let Some(pos) = clicked_pos {
            return self.apply_completion(pos, player);
        }

        false
    }

    fn clear(&mut self) {
        self.active_state = None;
        self.matches.clear();
        self.selected = 0;
        self.last_text.clear();
        self.dismissed_text = None;
    }

    /// Hot-reloads `data/locations_mapnames.csv` if the background sync wrote or updated it.
    fn maybe_reload_external_csv(&mut self) {
        if self.last_reload_check.elapsed() < RELOAD_CHECK_INTERVAL {
            return;
        }
        self.last_reload_check = Instant::now();

        let Some(sig) = detect_external_csv_signature() else {
            return;
        };
        if self.loaded_source.as_ref() == Some(&sig) {
            return;
        }

        if let Ok(content) = std::fs::read_to_string(&sig.path) {
            let parsed = parse_csv(&content);
            if !parsed.is_empty() {
                tracing::info!(
                    "Reloaded {} AQW /join autocomplete map entries from {}",
                    parsed.len(),
                    sig.path.display()
                );
                self.entries = parsed;
                self.loaded_source = Some(sig);
                self.last_text.clear();
                self.matches.clear();
                self.selected = 0;
            }
        }
    }
}

fn build_row_layout_job(entry: &MapEntry, max_width: f32) -> LayoutJob {
    let mut job = LayoutJob {
        wrap: egui::text::TextWrapping {
            max_width: max_width.max(80.0),
            max_rows: 1,
            break_anywhere: true,
            overflow_character: Some('…'),
        },
        ..Default::default()
    };

    let font_cmd = FontId::proportional(11.0);
    let font_slug = FontId::proportional(10.0);

    // `/join ` -> blue
    job.append(
        "/join ",
        0.0,
        TextFormat {
            font_id: font_cmd.clone(),
            color: COLOR_JOIN_BLUE,
            ..Default::default()
        },
    );

    // `map_name` -> white
    job.append(
        &entry.map_name,
        0.0,
        TextFormat {
            font_id: font_cmd,
            color: COLOR_MAP_WHITE,
            ..Default::default()
        },
    );

    // `slug` -> dark gray
    if !entry.slug.is_empty() {
        job.append(
            "  ",
            0.0,
            TextFormat {
                font_id: font_slug.clone(),
                color: COLOR_SLUG_DARK_GRAY,
                ..Default::default()
            },
        );
        job.append(
            &entry.slug,
            0.0,
            TextFormat {
                font_id: font_slug,
                color: COLOR_SLUG_DARK_GRAY,
                ..Default::default()
            },
        );
    }

    job
}

/// Extracts the map query after `/join ` if autocomplete should be active.
/// Requires at least 1 character after `/join ` and returns `None` once `-` (room number) is typed.
pub fn parse_join_query(text: &str) -> Option<&str> {
    if text.len() < 7 {
        return None;
    }
    let prefix = text.get(..6)?;
    if !prefix.eq_ignore_ascii_case("/join ") {
        return None;
    }
    let after = &text[6..];
    if after.trim().is_empty() || after.contains('-') {
        return None;
    }
    Some(after)
}

fn compute_matches(entries: &[MapEntry], raw_query: &str, limit: usize) -> Vec<usize> {
    let q = raw_query.trim().to_ascii_lowercase();
    if q.is_empty() {
        return (0..entries.len().min(limit)).collect();
    }

    let tokens: Vec<&str> = q.split_whitespace().collect();
    let multi_word = tokens.len() > 1;

    // Score tuple: (tier, match_pos, entry_idx)
    // Lower tier = higher priority. Tiers 0..=2 are map_names, tiers 3..=7 are slug.
    // Within each tier, results are ordered alphabetically by the letters following the match.
    let mut scored: Vec<(u8, usize, usize)> = Vec::new();

    for (idx, entry) in entries.iter().enumerate() {
        let score = if entry.map_name_lower == q {
            Some((0u8, 0usize))
        } else if entry.map_name_lower.starts_with(&q) {
            Some((1, 0))
        } else if let Some(pos) = entry.map_name_lower.find(&q) {
            Some((2, pos))
        } else if entry.slug_lower == q {
            Some((3, 0))
        } else if entry.slug_lower.starts_with(&q) {
            Some((4, 0))
        } else if let Some(pos) = find_word_prefix(&entry.slug_lower, &q) {
            Some((5, pos))
        } else if let Some(pos) = entry.slug_lower.find(&q) {
            Some((6, pos))
        } else if multi_word
            && tokens
                .iter()
                .all(|tok| entry.map_name_lower.contains(tok) || entry.slug_lower.contains(tok))
        {
            Some((7, 0))
        } else {
            None
        };

        if let Some((tier, pos)) = score {
            scored.push((tier, pos, idx));
        }
    }

    scored.sort_unstable_by(|a, b| {
        a.0.cmp(&b.0).then_with(|| {
            let ea = &entries[a.2];
            let eb = &entries[b.2];
            match a.0 {
                // map_name exact / prefix: alphabetical order by map_name (i.e. letters after prefix)
                0 | 1 => ea.map_name_lower.cmp(&eb.map_name_lower),
                // map_name contains: alphabetical by suffix from match, then full map_name
                2 => ea.map_name_lower[a.1..]
                    .cmp(&eb.map_name_lower[b.1..])
                    .then_with(|| ea.map_name_lower.cmp(&eb.map_name_lower)),
                // slug exact / prefix: alphabetical by slug, then map_name
                3 | 4 => ea
                    .slug_lower
                    .cmp(&eb.slug_lower)
                    .then_with(|| ea.map_name_lower.cmp(&eb.map_name_lower)),
                // slug word-prefix / contains: alphabetical from matched position, then slug
                5 | 6 => ea.slug_lower[a.1..]
                    .cmp(&eb.slug_lower[b.1..])
                    .then_with(|| ea.slug_lower.cmp(&eb.slug_lower))
                    .then_with(|| ea.map_name_lower.cmp(&eb.map_name_lower)),
                // multi-word fallback: alphabetical by map_name
                _ => ea.map_name_lower.cmp(&eb.map_name_lower),
            }
        })
    });

    scored.into_iter().take(limit).map(|x| x.2).collect()
}

fn find_word_prefix(haystack: &str, needle: &str) -> Option<usize> {
    let bytes = haystack.as_bytes();
    let mut start = 0usize;
    while start < bytes.len() {
        while start < bytes.len() && bytes[start].is_ascii_whitespace() {
            start += 1;
        }
        if start < bytes.len() && haystack[start..].starts_with(needle) {
            return Some(start);
        }
        while start < bytes.len() && !bytes[start].is_ascii_whitespace() {
            start += 1;
        }
    }
    None
}

fn detect_external_csv_signature() -> Option<ExternalCsvSignature> {
    for candidate in external_csv_candidates() {
        if let Ok(meta) = std::fs::metadata(&candidate)
            && meta.is_file()
            && meta.len() > 0
        {
            return Some(ExternalCsvSignature {
                path: candidate,
                modified: meta.modified().ok(),
                len: meta.len(),
            });
        }
    }
    None
}

fn load_map_entries() -> (Vec<MapEntry>, Option<ExternalCsvSignature>) {
    for candidate in external_csv_candidates() {
        if let Ok(meta) = std::fs::metadata(&candidate)
            && meta.is_file()
            && meta.len() > 0
            && let Ok(content) = std::fs::read_to_string(&candidate)
        {
            let parsed = parse_csv(&content);
            if !parsed.is_empty() {
                tracing::info!(
                    "Loaded /join map list from external file: {}",
                    candidate.display()
                );
                let sig = ExternalCsvSignature {
                    path: candidate,
                    modified: meta.modified().ok(),
                    len: meta.len(),
                };
                return (parsed, Some(sig));
            }
        }
    }
    (parse_csv(EMBEDDED_MAP_CSV), None)
}

fn external_csv_candidates() -> Vec<PathBuf> {
    let mut out = Vec::new();
    if let Ok(exe) = std::env::current_exe()
        && let Some(dir) = exe.parent()
    {
        out.push(dir.join("data").join("locations_mapnames.csv"));
        if let Some(parent) = dir.parent() {
            out.push(parent.join("data").join("locations_mapnames.csv"));
        }
    }
    out
}

fn parse_csv(content: &str) -> Vec<MapEntry> {
    let mut entries = Vec::new();
    for (line_idx, raw_line) in content.lines().enumerate() {
        let line = raw_line.trim().trim_start_matches('\u{feff}');
        if line.is_empty() {
            continue;
        }
        let Some((col1, col2)) = line.split_once(',') else {
            continue;
        };
        let col1 = col1.trim();
        let slug = col2.trim();
        if line_idx == 0 && col1.eq_ignore_ascii_case("map_names") {
            continue;
        }
        let map_name = if col1.len() >= 6 && col1[..6].eq_ignore_ascii_case("/join ") {
            col1[6..].trim()
        } else {
            col1.trim_start_matches('/')
        };
        if map_name.is_empty() {
            continue;
        }
        entries.push(MapEntry {
            map_name: map_name.to_string(),
            map_name_lower: map_name.to_ascii_lowercase(),
            slug: slug.to_string(),
            slug_lower: slug.to_ascii_lowercase(),
        });
    }
    entries
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn embeds_and_parses_locations_csv() {
        let entries = parse_csv(EMBEDDED_MAP_CSV);
        assert!(entries.len() > 1300, "expected >1300 maps, got {}", entries.len());
        assert_eq!(entries[0].map_name, "aqw3d");
        assert_eq!(entries[0].slug, "3d battleon");
    }

    #[test]
    fn prioritizes_map_name_over_slug() {
        let entries = parse_csv(EMBEDDED_MAP_CSV);
        let hits = compute_matches(&entries, "digitalmain", 8);
        assert!(!hits.is_empty());
        assert_eq!(entries[hits[0]].map_name, "digitalmain");

        // Searching by slug still finds digitalmain
        let slug_hits = compute_matches(&entries, "8 bit battleon", 8);
        assert!(slug_hits.iter().any(|&i| entries[i].map_name == "digitalmain"));

        // Searching "battleon" puts exact map_name "battleon" first before "3d battleon" (aqw3d)
        let battleon_hits = compute_matches(&entries, "battleon", 8);
        assert_eq!(entries[battleon_hits[0]].map_name, "battleon");
    }

    #[test]
    fn hides_autocomplete_after_room_dash() {
        assert_eq!(parse_join_query("/join digitalmain"), Some("digitalmain"));
        assert_eq!(parse_join_query("/join a"), Some("a"));
        assert_eq!(parse_join_query("/join "), None);
        assert_eq!(parse_join_query("/join   "), None);
        assert_eq!(parse_join_query("/join digitalmain-"), None);
        assert_eq!(parse_join_query("/join digitalmain-9999"), None);
        assert_eq!(parse_join_query("hello"), None);
    }
}

