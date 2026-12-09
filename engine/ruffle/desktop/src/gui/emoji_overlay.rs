use crate::gui::join_autocomplete::KeyAction;
use egui::text::{LayoutJob, TextFormat};
use egui::{
    Area, Color32, ColorImage, CornerRadius, FontId, Frame, Id, LayerId, Margin, Order, Rect,
    Sense, Stroke, TextureHandle, TextureOptions, pos2, vec2,
};
use ruffle_core::{FocusedEditTextState, Player};
use std::collections::HashMap;
use std::path::{Path, PathBuf};
use std::time::{Duration, Instant, SystemTime};
use winit::keyboard::{Key, NamedKey};

const RELOAD_CHECK_INTERVAL: Duration = Duration::from_secs(5);
const MAX_VISIBLE_ROWS: usize = 5;
const POPUP_MIN_WIDTH: f32 = 185.0;
const POPUP_MAX_WIDTH: f32 = 250.0;
const ROW_HEIGHT: f32 = 24.0;
const PREVIEW_SIZE: f32 = 20.0;
const MAX_GIF_FRAMES: usize = 120;
const MAX_GIF_DIM: u32 = 256;

// Visual palette matching GrimCodex dark autocomplete style, with green `:` accent.
const COLOR_BG: Color32 = Color32::from_rgba_premultiplied(15, 17, 22, 236);
const COLOR_BORDER: Color32 = Color32::from_rgb(50, 56, 68);
const COLOR_SELECTED_BG: Color32 = Color32::from_rgba_premultiplied(16, 48, 28, 72);
const COLOR_HOVER_BG: Color32 = Color32::from_rgba_premultiplied(20, 20, 20, 20);
const COLOR_COLON_GREEN: Color32 = Color32::from_rgb(74, 222, 128);
const COLOR_CODE_WHITE: Color32 = Color32::from_rgb(245, 247, 250);

#[derive(Debug, Clone)]
struct EmojiEntry {
    code: String,
    path: PathBuf,
}

#[derive(Debug, Clone, PartialEq, Eq)]
struct FileSig {
    name: String,
    len: u64,
    modified: Option<SystemTime>,
}

struct EmojiFrame {
    texture: TextureHandle,
    delay_ms: u64,
}

struct DecodedEmoji {
    frames: Vec<EmojiFrame>,
    total_ms: u64,
}

pub struct EmojiOverlay {
    entries: Vec<EmojiEntry>,
    code_to_path: HashMap<String, PathBuf>,
    decoded: HashMap<String, Option<DecodedEmoji>>,
    dir_sig: Vec<FileSig>,
    last_reload_check: Instant,
    anim_epoch: Instant,

    active_state: Option<FocusedEditTextState>,
    active_colon_byte: usize,
    last_text: String,
    dismissed_text: Option<String>,
    matches: Vec<usize>,
    selected: usize,
    consumed_nav_key: bool,
}

impl EmojiOverlay {
    pub fn new() -> Self {
        let mut this = Self {
            entries: Vec::new(),
            code_to_path: HashMap::new(),
            decoded: HashMap::new(),
            dir_sig: Vec::new(),
            last_reload_check: Instant::now() - RELOAD_CHECK_INTERVAL,
            anim_epoch: Instant::now(),
            active_state: None,
            active_colon_byte: 0,
            last_text: String::new(),
            dismissed_text: None,
            matches: Vec::new(),
            selected: 0,
            consumed_nav_key: false,
        };
        this.reload_catalog(true);
        this
    }

    pub fn is_popup_visible(&self) -> bool {
        self.active_state.is_some() && !self.matches.is_empty()
    }

    pub fn has_visible_content(&self, low_resource: bool) -> bool {
        self.is_popup_visible()
            || (!low_resource
                && ruffle_core::frame_interpolation::enabled()
                && ruffle_core::aqw_emoji::has_active_placements())
    }

    pub fn take_consumed_nav_key(&mut self) -> bool {
        std::mem::take(&mut self.consumed_nav_key)
    }

    fn reload_catalog(&mut self, force: bool) {
        if !force && self.last_reload_check.elapsed() < RELOAD_CHECK_INTERVAL {
            return;
        }
        self.last_reload_check = Instant::now();

        let Some(dir) = resolve_emoji_dir() else {
            if !self.entries.is_empty() {
                self.entries.clear();
                self.code_to_path.clear();
                self.decoded.clear();
                self.dir_sig.clear();
                ruffle_core::aqw_emoji::set_known_codes(std::iter::empty());
            }
            return;
        };

        let (entries, sig) = scan_emoji_dir(&dir);
        if !force && sig == self.dir_sig {
            return;
        }

        let mut code_to_path = HashMap::with_capacity(entries.len());
        let mut codes = Vec::with_capacity(entries.len());
        for entry in &entries {
            code_to_path.insert(entry.code.clone(), entry.path.clone());
            codes.push(entry.code.clone());
        }

        tracing::info!(
            "Loaded {} AQW in-game emojis from {}",
            entries.len(),
            dir.display()
        );

        self.entries = entries;
        self.code_to_path = code_to_path;
        self.decoded.clear();
        self.dir_sig = sig;
        ruffle_core::aqw_emoji::set_known_codes(codes);
    }

    /// Synchronizes emoji autocomplete state from the player's currently focused editable `EditText`.
    pub fn sync_from_player(&mut self, player: &mut Player) {
        let Some(state) = player.focused_edit_text_state() else {
            self.clear_popup();
            return;
        };

        if self.dismissed_text.as_deref() == Some(state.text.as_str()) {
            self.active_state = None;
            self.matches.clear();
            self.last_text = state.text;
            return;
        }
        if self.dismissed_text.is_some() {
            self.dismissed_text = None;
        }

        // Don't compete with `/join` autocomplete.
        if state.text.trim_start().to_ascii_lowercase().starts_with("/join ") {
            self.clear_popup();
            self.last_text = state.text;
            return;
        }

        let Some((colon_byte, query)) = parse_emoji_query(&state.text) else {
            self.active_state = None;
            self.matches.clear();
            self.selected = 0;
            self.last_text = state.text;
            return;
        };

        self.reload_catalog(false);
        if self.entries.is_empty() {
            self.clear_popup();
            return;
        }

        let text_changed = state.text != self.last_text;
        if text_changed || self.active_state.is_none() {
            self.matches = match_emojis(&self.entries, query);
            if self.selected >= self.matches.len() {
                self.selected = 0;
            }
            if text_changed {
                self.selected = 0;
            }
            self.last_text = state.text.clone();
        }
        self.active_colon_byte = colon_byte;
        self.active_state = Some(state);
    }

    pub fn handle_key_pressed(&mut self, logical_key: &Key, player: &mut Player) -> KeyAction {
        if !self.is_popup_visible() {
            return KeyAction::NotHandled;
        }

        match logical_key {
            Key::Named(NamedKey::Tab) => {
                self.consumed_nav_key = true;
                if self.apply_selection(self.selected, player) {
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
                self.selected = 0;
                KeyAction::UiChanged
            }
            _ => KeyAction::NotHandled,
        }
    }

    fn apply_selection(&mut self, match_pos: usize, player: &mut Player) -> bool {
        let Some(&entry_idx) = self.matches.get(match_pos) else {
            return false;
        };
        let code = &self.entries[entry_idx].code;
        let prefix = self
            .last_text
            .get(..self.active_colon_byte)
            .unwrap_or_default();
        let next_text = format!("{prefix}:{code}: ");

        let updated = if self.last_text == next_text {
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

    fn clear_popup(&mut self) {
        self.active_state = None;
        self.matches.clear();
        self.selected = 0;
        self.dismissed_text = None;
    }

    /// Renders both:
    /// 1. In-game animated `:emoji:` overlays over chat log & speech bubbles (display-only).
    /// 2. Floating green `:` autocomplete popup with live animated previews above the chatbox.
    ///
    /// Returns `true` if clicking an autocomplete row updated the Flash `EditText`.
    pub fn show(
        &mut self,
        egui_ctx: &egui::Context,
        player: &mut Player,
        low_resource: bool,
        show_popup: bool,
        movie_to_window: impl Fn(f64, f64) -> (f64, f64),
    ) -> bool {
        let mut min_anim_delay_ms: Option<u64> = None;

        // 1. In-game chat log & speech bubble animated emoji overlays
        if !low_resource && ruffle_core::aqw_emoji::has_active_placements() {
            let placements = ruffle_core::aqw_emoji::snapshot_placements();
            if !placements.is_empty() {
                let ppp = egui_ctx.pixels_per_point().max(1.0);
                let screen = egui_ctx.content_rect();
                let base_painter = egui_ctx.layer_painter(LayerId::new(
                    Order::Middle,
                    Id::new("grimcodex_emoji_overlay"),
                ));

                let clipped = base_painter.with_clip_rect(screen);

                // Pass 1: draw unified rounded square white speech-bubble + comic pointer tail.
                for p in &placements {
                    if let Some(b) = p.bubble_box {
                        let (bx0, by0) = movie_to_window(b.0, b.1);
                        let (bx1, by1) = movie_to_window(b.2, b.3);
                        let box_rect = Rect::from_min_max(
                            pos2((bx0 as f32) / ppp, (by0 as f32) / ppp),
                            pos2((bx1 as f32) / ppp, (by1 as f32) / ppp),
                        );
                        if box_rect.intersects(screen) {
                            let alpha_u8 = (p.alpha.clamp(0.0, 1.0) * 255.0).round() as u8;
                            let fill = Color32::from_rgba_unmultiplied(255, 255, 255, alpha_u8);
                            let border = Color32::from_rgba_unmultiplied(22, 22, 26, alpha_u8);
                            let radius = CornerRadius::same(9);
                            let stroke = Stroke::new(1.5, border);

                            // Main square bubble body
                            clipped.rect_filled(box_rect, radius, fill);
                            clipped.rect_stroke(
                                box_rect,
                                radius,
                                stroke,
                                egui::StrokeKind::Inside,
                            );

                            // Seamless comic pointer tail centered at bottom of square bubble
                            let tail_w = 10.0;
                            let tail_h = 7.0;
                            let cx = box_rect.center().x;
                            let by = box_rect.bottom();
                            let tl = pos2(cx - tail_w * 0.5, by - 1.5);
                            let tr = pos2(cx + tail_w * 0.5, by - 1.5);
                            let tip = pos2(cx, by + tail_h);
                            clipped.add(egui::Shape::convex_polygon(
                                vec![tl, tr, tip],
                                fill,
                                Stroke::NONE,
                            ));
                            clipped.line_segment([pos2(cx - tail_w * 0.5, by - 0.5), tip], stroke);
                            clipped.line_segment([tip, pos2(cx + tail_w * 0.5, by - 0.5)], stroke);
                        }
                    }
                }

                // Pass 2: draw animated emoji frames dead-center inside their slots.
                for p in &placements {
                    if let Some((tex_id, delay_ms)) = self.current_frame(egui_ctx, &p.code) {
                        if let Some(d) = delay_ms {
                            min_anim_delay_ms = Some(min_anim_delay_ms.map_or(d, |cur| cur.min(d)));
                        }

                        let (wx0, wy0) = movie_to_window(p.movie_rect.0, p.movie_rect.1);
                        let (wx1, wy1) = movie_to_window(p.movie_rect.2, p.movie_rect.3);
                        let rect = Rect::from_min_max(
                            pos2((wx0 as f32) / ppp, (wy0 as f32) / ppp),
                            pos2((wx1 as f32) / ppp, (wy1 as f32) / ppp),
                        );

                        if rect.intersects(screen) {
                            let alpha_u8 = (p.alpha.clamp(0.0, 1.0) * 255.0).round() as u8;
                            let tint = Color32::from_rgba_unmultiplied(255, 255, 255, alpha_u8);
                            clipped.image(
                                tex_id,
                                rect,
                                Rect::from_min_max(pos2(0.0, 0.0), pos2(1.0, 1.0)),
                                tint,
                            );
                        }
                    }
                }
            }
        }

        // 2. Floating `:` autocomplete popup with live animated previews
        let mut mutated = false;
        if show_popup && self.is_popup_visible() {
            self.sync_from_player(player);
            if let Some(state) = self.active_state.clone()
                && !self.matches.is_empty()
            {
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
                let estimated_h = rows_h + 6.0;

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

                // Pre-resolve preview textures for visible rows before borrowing `self` inside closure.
                let row_data: Vec<(usize, String, Option<egui::TextureId>)> = self
                    .matches
                    .clone()
                    .into_iter()
                    .enumerate()
                    .map(|(pos, entry_idx)| {
                        let code = self.entries[entry_idx].code.clone();
                        let tex = self.current_frame(egui_ctx, &code).map(|(tid, delay)| {
                            if let Some(d) = delay {
                                min_anim_delay_ms =
                                    Some(min_anim_delay_ms.map_or(d, |cur| cur.min(d)));
                            }
                            tid
                        });
                        (pos, code, tex)
                    })
                    .collect();

                let mut clicked_pos: Option<usize> = None;

                Area::new(Id::new("grimcodex_emoji_autocomplete"))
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

                                for (pos, code, tex_opt) in &row_data {
                                    let is_selected = *pos == self.selected;

                                    let (rect, response) = ui.allocate_exact_size(
                                        vec2(ui.available_width(), ROW_HEIGHT),
                                        Sense::click(),
                                    );

                                    if response.hovered() {
                                        self.selected = *pos;
                                    }
                                    if response.clicked() {
                                        clicked_pos = Some(*pos);
                                    }

                                    let painter = ui.painter();
                                    if is_selected {
                                        painter.rect_filled(
                                            rect,
                                            CornerRadius::same(3),
                                            COLOR_SELECTED_BG,
                                        );
                                    } else if response.hovered() {
                                        painter.rect_filled(
                                            rect,
                                            CornerRadius::same(3),
                                            COLOR_HOVER_BG,
                                        );
                                    }

                                    // Left: animated GIF/PNG preview
                                    let preview_rect = Rect::from_min_size(
                                        pos2(
                                            rect.left() + 4.0,
                                            rect.center().y - PREVIEW_SIZE * 0.5,
                                        ),
                                        vec2(PREVIEW_SIZE, PREVIEW_SIZE),
                                    );
                                    if let Some(tid) = tex_opt {
                                        painter.image(
                                            *tid,
                                            preview_rect,
                                            Rect::from_min_max(pos2(0.0, 0.0), pos2(1.0, 1.0)),
                                            Color32::WHITE,
                                        );
                                    }

                                    // Right: green `:` + white code + green `:`
                                    let mut job = LayoutJob::default();
                                    job.append(
                                        ":",
                                        0.0,
                                        TextFormat {
                                            font_id: FontId::proportional(11.5),
                                            color: COLOR_COLON_GREEN,
                                            ..Default::default()
                                        },
                                    );
                                    job.append(
                                        code,
                                        0.0,
                                        TextFormat {
                                            font_id: FontId::proportional(11.5),
                                            color: COLOR_CODE_WHITE,
                                            ..Default::default()
                                        },
                                    );
                                    job.append(
                                        ":",
                                        0.0,
                                        TextFormat {
                                            font_id: FontId::proportional(11.5),
                                            color: COLOR_COLON_GREEN,
                                            ..Default::default()
                                        },
                                    );

                                    let galley = ui.fonts_mut(|f| f.layout_job(job));
                                    let text_pos = pos2(
                                        preview_rect.right() + 7.0,
                                        rect.center().y - galley.size().y * 0.5,
                                    );
                                    painter.galley(text_pos, galley, COLOR_CODE_WHITE);
                                }
                            });
                    });

                if let Some(pos) = clicked_pos {
                    mutated = self.apply_selection(pos, player);
                }
            }
        }

        // Schedule next animation tick only when Smooth Motion is ON.
        // When Smooth Motion is OFF, both in-chat emojis and `:` popup previews animate in
        // lockstep with AQW's native 24 FPS cadence (keyboard/mouse input still updates instantly).
        if let Some(delay_ms) = min_anim_delay_ms && ruffle_core::frame_interpolation::enabled() {
            egui_ctx.request_repaint_after(Duration::from_millis(delay_ms.clamp(20, 250)));
        }

        mutated
    }

    /// Lazily decodes `code` into GPU textures and returns `(TextureId, optional_anim_delay_ms)`.
    fn current_frame(
        &mut self,
        egui_ctx: &egui::Context,
        code: &str,
    ) -> Option<(egui::TextureId, Option<u64>)> {
        if !self.decoded.contains_key(code) {
            let decoded = self
                .code_to_path
                .get(code)
                .and_then(|path| decode_emoji_file(egui_ctx, code, path));
            self.decoded.insert(code.to_string(), decoded);
        }

        let emoji = self.decoded.get(code)?.as_ref()?;
        if emoji.frames.is_empty() {
            return None;
        }
        if emoji.frames.len() == 1 || emoji.total_ms == 0 {
            return Some((emoji.frames[0].texture.id(), None));
        }

        let elapsed = (self.anim_epoch.elapsed().as_millis() as u64) % emoji.total_ms;
        let mut acc = 0u64;
        for frame in &emoji.frames {
            acc += frame.delay_ms;
            if elapsed < acc {
                let remaining = (acc - elapsed).max(20);
                return Some((frame.texture.id(), Some(remaining)));
            }
        }
        let last = emoji.frames.last()?;
        Some((last.texture.id(), Some(last.delay_ms)))
    }
}

/// Detects an active `:query` token at the end of chat input (anywhere in the sentence:
/// `:`, `:ke`, `wkwk :pepe`). Returns `(colon_byte_index, query_slice)`.
fn parse_emoji_query(text: &str) -> Option<(usize, &str)> {
    let colon_idx = text.rfind(':')?;
    let query = &text[colon_idx + 1..];

    // Query must not contain spaces or another ':' (already closed or past token).
    if query.len() > 32
        || !query
            .bytes()
            .all(|b| b.is_ascii_alphanumeric() || b == b'_' || b == b'-')
    {
        return None;
    }

    // Opening ':' must be at start of string or preceded by whitespace / opening delimiter.
    let left_ok = if colon_idx == 0 {
        true
    } else {
        text[..colon_idx]
            .chars()
            .next_back()
            .is_some_and(|c| c.is_whitespace() || matches!(c, '(' | '[' | '{' | '"' | '\''))
    };

    if left_ok {
        Some((colon_idx, query))
    } else {
        None
    }
}

fn match_emojis(entries: &[EmojiEntry], query: &str) -> Vec<usize> {
    let q = query.trim().to_ascii_lowercase();
    if q.is_empty() {
        return (0..entries.len().min(MAX_VISIBLE_ROWS)).collect();
    }

    let mut ranked: Vec<(u8, usize)> = Vec::new();
    for (idx, entry) in entries.iter().enumerate() {
        let rank = if entry.code == q {
            0
        } else if entry.code.starts_with(&q) {
            1
        } else if entry.code.contains(&q) {
            2
        } else {
            continue;
        };
        ranked.push((rank, idx));
    }

    ranked.sort_by(|a, b| a.0.cmp(&b.0).then_with(|| entries[a.1].code.cmp(&entries[b.1].code)));
    ranked
        .into_iter()
        .take(MAX_VISIBLE_ROWS)
        .map(|(_, idx)| idx)
        .collect()
}

fn resolve_emoji_dir() -> Option<PathBuf> {
    if let Ok(exe) = std::env::current_exe()
        && let Some(dir) = exe.parent()
    {
        let direct = dir.join("data").join("emoji");
        if direct.is_dir() {
            return Some(direct);
        }
        if let Some(parent) = dir.parent() {
            let up = parent.join("data").join("emoji");
            if up.is_dir() {
                return Some(up);
            }
        }
    }
    let cwd = PathBuf::from("data").join("emoji");
    if cwd.is_dir() {
        return Some(cwd);
    }
    None
}

fn scan_emoji_dir(dir: &Path) -> (Vec<EmojiEntry>, Vec<FileSig>) {
    let Ok(rd) = std::fs::read_dir(dir) else {
        return (Vec::new(), Vec::new());
    };

    let mut entries = Vec::new();
    let mut sigs = Vec::new();

    for item in rd.flatten() {
        let path = item.path();
        if !path.is_file() {
            continue;
        }
        let Some(ext) = path.extension().and_then(|e| e.to_str()) else {
            continue;
        };
        let ext_lower = ext.to_ascii_lowercase();
        if !matches!(ext_lower.as_str(), "gif" | "png") {
            continue;
        }
        let Some(stem) = path.file_stem().and_then(|s| s.to_str()) else {
            continue;
        };
        let code: String = stem
            .trim()
            .chars()
            .filter(|c| c.is_ascii_alphanumeric() || *c == '_' || *c == '-')
            .map(|c| c.to_ascii_lowercase())
            .collect();
        if code.is_empty() || code.len() > 32 {
            continue;
        }

        let meta = item.metadata().ok();
        let file_name = path
            .file_name()
            .and_then(|n| n.to_str())
            .unwrap_or_default()
            .to_string();
        sigs.push(FileSig {
            name: file_name,
            len: meta.as_ref().map(|m| m.len()).unwrap_or(0),
            modified: meta.and_then(|m| m.modified().ok()),
        });
        entries.push(EmojiEntry { code, path });
    }

    entries.sort_by(|a, b| a.code.cmp(&b.code));
    entries.dedup_by(|a, b| a.code == b.code);
    sigs.sort_by(|a, b| a.name.cmp(&b.name));
    (entries, sigs)
}

fn decode_emoji_file(
    egui_ctx: &egui::Context,
    code: &str,
    path: &Path,
) -> Option<DecodedEmoji> {
    let bytes = std::fs::read(path).ok()?;
    let is_gif = path
        .extension()
        .and_then(|e| e.to_str())
        .is_some_and(|e| e.eq_ignore_ascii_case("gif"));

    if is_gif {
        decode_gif(egui_ctx, code, &bytes)
    } else {
        decode_static_image(egui_ctx, code, &bytes)
    }
}

fn decode_static_image(
    egui_ctx: &egui::Context,
    code: &str,
    bytes: &[u8],
) -> Option<DecodedEmoji> {
    let img = image::load_from_memory(bytes).ok()?.to_rgba8();
    let size = [img.width() as usize, img.height() as usize];
    if size[0] == 0 || size[1] == 0 {
        return None;
    }
    let color_img = ColorImage::from_rgba_unmultiplied(size, img.as_raw());
    let texture = egui_ctx.load_texture(
        format!("emoji_{code}_0"),
        color_img,
        TextureOptions::LINEAR,
    );
    Some(DecodedEmoji {
        frames: vec![EmojiFrame {
            texture,
            delay_ms: 0,
        }],
        total_ms: 0,
    })
}

fn decode_gif(
    egui_ctx: &egui::Context,
    code: &str,
    bytes: &[u8],
) -> Option<DecodedEmoji> {
    let mut opts = gif::DecodeOptions::new();
    opts.set_color_output(gif::ColorOutput::RGBA);
    let mut decoder = opts.read_info(std::io::Cursor::new(bytes)).ok()?;

    let canvas_w = decoder.width() as usize;
    let canvas_h = decoder.height() as usize;
    if canvas_w == 0 || canvas_h == 0 || canvas_w as u32 > MAX_GIF_DIM || canvas_h as u32 > MAX_GIF_DIM
    {
        // Still allow larger GIFs up to 512x512 by checking reasonable cap.
        if canvas_w == 0 || canvas_h == 0 || canvas_w > 512 || canvas_h > 512 {
            return None;
        }
    }

    let mut canvas = vec![0u8; canvas_w * canvas_h * 4];
    let mut prev_canvas = vec![0u8; canvas_w * canvas_h * 4];
    let mut frames = Vec::new();
    let mut total_ms = 0u64;

    while let Ok(Some(frame)) = decoder.read_next_frame() {
        if frames.len() >= MAX_GIF_FRAMES {
            break;
        }

        let dispose = frame.dispose;
        if dispose == gif::DisposalMethod::Previous {
            prev_canvas.copy_from_slice(&canvas);
        }

        let fw = frame.width as usize;
        let fh = frame.height as usize;
        let fx = frame.left as usize;
        let fy = frame.top as usize;

        for row in 0..fh {
            let dst_y = fy + row;
            if dst_y >= canvas_h {
                break;
            }
            for col in 0..fw {
                let dst_x = fx + col;
                if dst_x >= canvas_w {
                    break;
                }
                let src_idx = (row * fw + col) * 4;
                if src_idx + 3 >= frame.buffer.len() {
                    continue;
                }
                let sa = frame.buffer[src_idx + 3];
                if sa > 0 {
                    let dst_idx = (dst_y * canvas_w + dst_x) * 4;
                    canvas[dst_idx] = frame.buffer[src_idx];
                    canvas[dst_idx + 1] = frame.buffer[src_idx + 1];
                    canvas[dst_idx + 2] = frame.buffer[src_idx + 2];
                    canvas[dst_idx + 3] = sa;
                }
            }
        }

        let delay_ms = if frame.delay == 0 {
            100
        } else {
            (u64::from(frame.delay) * 10).max(20)
        };
        let color_img = ColorImage::from_rgba_unmultiplied([canvas_w, canvas_h], &canvas);
        let texture = egui_ctx.load_texture(
            format!("emoji_{code}_{}", frames.len()),
            color_img,
            TextureOptions::LINEAR,
        );
        frames.push(EmojiFrame { texture, delay_ms });
        total_ms += delay_ms;

        match dispose {
            gif::DisposalMethod::Background => {
                for row in 0..fh {
                    let dst_y = fy + row;
                    if dst_y >= canvas_h {
                        break;
                    }
                    for col in 0..fw {
                        let dst_x = fx + col;
                        if dst_x >= canvas_w {
                            break;
                        }
                        let dst_idx = (dst_y * canvas_w + dst_x) * 4;
                        canvas[dst_idx..dst_idx + 4].fill(0);
                    }
                }
            }
            gif::DisposalMethod::Previous => {
                canvas.copy_from_slice(&prev_canvas);
            }
            _ => {}
        }
    }

    if frames.is_empty() {
        return None;
    }

    Some(DecodedEmoji { frames, total_ms })
}

