use crate::gui::join_autocomplete::KeyAction;
use egui::text::{LayoutJob, TextFormat};
use egui::{
    Area, Color32, ColorImage, CornerRadius, FontId, Frame, Id, LayerId, Margin, Order, Rect,
    Sense, Stroke, TextureHandle, TextureOptions, pos2, vec2,
};
use ruffle_core::{FocusedEditTextState, Player};
use std::collections::{HashMap, HashSet};
use std::path::{Path, PathBuf};
use std::sync::mpsc::{self, Receiver, Sender};
use std::time::{Duration, Instant, SystemTime};
use winit::keyboard::{Key, NamedKey};

const RELOAD_CHECK_INTERVAL: Duration = Duration::from_secs(5);
const MAX_VISIBLE_ROWS: usize = 5;
const POPUP_MIN_WIDTH: f32 = 185.0;
const POPUP_MAX_WIDTH: f32 = 250.0;
const ROW_HEIGHT: f32 = 24.0;
const PREVIEW_SIZE: f32 = 20.0;
const MAX_GIF_FRAMES: usize = 120;
const MAX_GIF_DIM: usize = 512;
const MAX_TEXTURE_DIM: usize = 128;
const MAX_CACHED_EMOJIS: usize = 32;
const MAX_CACHED_BYTES: usize = 24 * 1024 * 1024;
const MAX_IN_FLIGHT_DECODES: usize = 12;
const MAX_UPLOADS_PER_FRAME: usize = 2;

// Visual palette matching GrimCodex dark autocomplete style, with green `:` accent.
const COLOR_BG: Color32 = Color32::from_rgba_premultiplied(15, 17, 22, 236);
const COLOR_BORDER: Color32 = Color32::from_rgb(50, 56, 68);
const COLOR_SELECTED_BG: Color32 = Color32::from_rgba_premultiplied(16, 48, 28, 72);
const COLOR_HOVER_BG: Color32 = Color32::from_rgba_premultiplied(20, 20, 20, 20);
const COLOR_COLON_GREEN: Color32 = Color32::from_rgb(74, 222, 128);
const COLOR_CODE_WHITE: Color32 = Color32::from_rgb(245, 247, 250);
const COLOR_PREVIEW_PLACEHOLDER: Color32 = Color32::from_rgba_premultiplied(22, 24, 30, 64);
const COLOR_SCROLL_TRACK: Color32 = Color32::from_rgba_premultiplied(16, 18, 22, 32);
const COLOR_SCROLL_THUMB: Color32 = Color32::from_rgba_premultiplied(50, 150, 90, 170);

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

struct CachedEmoji {
    data: Option<DecodedEmoji>,
    bytes: usize,
    last_used_frame: u64,
}

struct DecodeRequest {
    catalog_gen: u64,
    code: String,
    path: PathBuf,
    egui_ctx: egui::Context,
}

struct RawEmojiFrame {
    image: ColorImage,
    delay_ms: u64,
}

struct DecodedRawEmoji {
    frames: Vec<RawEmojiFrame>,
    total_ms: u64,
    approx_bytes: usize,
}

struct DecodeResponse {
    catalog_gen: u64,
    code: String,
    decoded: Option<DecodedRawEmoji>,
}

pub struct EmojiOverlay {
    entries: Vec<EmojiEntry>,
    code_to_path: HashMap<String, PathBuf>,
    decoded: HashMap<String, CachedEmoji>,
    decoded_bytes: usize,
    frame_seq: u64,
    catalog_gen: u64,
    decode_tx: Option<Sender<DecodeRequest>>,
    decode_rx: Option<Receiver<DecodeResponse>>,
    in_flight: HashSet<String>,
    dir_sig: Vec<FileSig>,
    last_reload_check: Instant,
    anim_epoch: Instant,

    active_state: Option<FocusedEditTextState>,
    active_colon_byte: usize,
    last_text: String,
    dismissed_text: Option<String>,
    matches: Vec<usize>,
    selected: usize,
    scroll_offset: usize,
    last_pointer_pos: Option<egui::Pos2>,
    consumed_nav_key: bool,
}

impl EmojiOverlay {
    pub fn new() -> Self {
        let mut this = Self {
            entries: Vec::new(),
            code_to_path: HashMap::new(),
            decoded: HashMap::new(),
            decoded_bytes: 0,
            frame_seq: 0,
            catalog_gen: 0,
            decode_tx: None,
            decode_rx: None,
            in_flight: HashSet::new(),
            dir_sig: Vec::new(),
            last_reload_check: Instant::now() - RELOAD_CHECK_INTERVAL,
            anim_epoch: Instant::now(),
            active_state: None,
            active_colon_byte: 0,
            last_text: String::new(),
            dismissed_text: None,
            matches: Vec::new(),
            selected: 0,
            scroll_offset: 0,
            last_pointer_pos: None,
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
                self.reset_decoded_cache();
                self.dir_sig.clear();
                self.matches.clear();
                self.selected = 0;
                self.scroll_offset = 0;
                self.last_text.clear();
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
        self.reset_decoded_cache();
        self.dir_sig = sig;
        self.matches.clear();
        self.selected = 0;
        self.scroll_offset = 0;
        self.last_text.clear();
        ruffle_core::aqw_emoji::set_known_codes(codes);
    }

    fn reset_decoded_cache(&mut self) {
        self.decoded.clear();
        self.decoded_bytes = 0;
        self.in_flight.clear();
        self.catalog_gen = self.catalog_gen.wrapping_add(1);
    }

    fn ensure_decode_worker(&mut self) {
        if self.decode_tx.is_some() {
            return;
        }
        let (req_tx, req_rx) = mpsc::channel::<DecodeRequest>();
        let (res_tx, res_rx) = mpsc::channel::<DecodeResponse>();
        let spawned = std::thread::Builder::new()
            .name("emoji-decoder".to_string())
            .spawn(move || {
                while let Ok(req) = req_rx.recv() {
                    let decoded = decode_emoji_file_raw(&req.path);
                    let _ = res_tx.send(DecodeResponse {
                        catalog_gen: req.catalog_gen,
                        code: req.code,
                        decoded,
                    });
                    req.egui_ctx.request_repaint();
                }
            });
        if spawned.is_ok() {
            self.decode_tx = Some(req_tx);
            self.decode_rx = Some(res_rx);
        }
    }

    fn drain_decoded_results(&mut self, egui_ctx: &egui::Context) {
        let Some(rx) = &self.decode_rx else {
            return;
        };
        let mut uploaded = 0usize;
        let mut more_ready = false;

        while let Ok(resp) = rx.try_recv() {
            if resp.catalog_gen != self.catalog_gen {
                continue;
            }
            self.in_flight.remove(&resp.code);

            let (data, bytes) = match resp.decoded {
                Some(raw) => {
                    let mut frames = Vec::with_capacity(raw.frames.len());
                    for (idx, rf) in raw.frames.into_iter().enumerate() {
                        let texture = egui_ctx.load_texture(
                            format!("emoji_{}_{}_{}", self.catalog_gen, resp.code, idx),
                            rf.image,
                            TextureOptions::LINEAR,
                        );
                        frames.push(EmojiFrame {
                            texture,
                            delay_ms: rf.delay_ms,
                        });
                    }
                    (
                        Some(DecodedEmoji {
                            frames,
                            total_ms: raw.total_ms,
                        }),
                        raw.approx_bytes,
                    )
                }
                None => (None, 0),
            };

            if let Some(prev) = self.decoded.insert(
                resp.code,
                CachedEmoji {
                    data,
                    bytes,
                    last_used_frame: self.frame_seq,
                },
            ) {
                self.decoded_bytes = self.decoded_bytes.saturating_sub(prev.bytes);
            }
            self.decoded_bytes = self.decoded_bytes.saturating_add(bytes);

            uploaded += 1;
            if uploaded >= MAX_UPLOADS_PER_FRAME {
                more_ready = true;
                break;
            }
        }

        if more_ready {
            egui_ctx.request_repaint();
        }
    }

    fn evict_lru_if_needed(&mut self) {
        while self.decoded.len() > MAX_CACHED_EMOJIS || self.decoded_bytes > MAX_CACHED_BYTES {
            let victim = self
                .decoded
                .iter()
                .filter(|(_, entry)| entry.last_used_frame < self.frame_seq)
                .min_by_key(|(_, entry)| entry.last_used_frame)
                .map(|(code, _)| code.clone());

            let Some(code) = victim else {
                break;
            };
            if let Some(removed) = self.decoded.remove(&code) {
                self.decoded_bytes = self.decoded_bytes.saturating_sub(removed.bytes);
            }
        }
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
            self.selected = 0;
            self.scroll_offset = 0;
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
            self.scroll_offset = 0;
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
            match_emojis_into(&self.entries, query, &mut self.matches);
            if text_changed {
                self.selected = 0;
                self.scroll_offset = 0;
            } else {
                self.ensure_selected_visible();
            }
            self.last_text = state.text.clone();
        }
        self.active_colon_byte = colon_byte;
        self.active_state = if self.matches.is_empty() {
            None
        } else {
            Some(state)
        };
    }

    pub fn handle_key_pressed(&mut self, logical_key: &Key, player: &mut Player) -> KeyAction {
        if !matches!(
            logical_key,
            Key::Named(
                NamedKey::Tab | NamedKey::ArrowUp | NamedKey::ArrowDown | NamedKey::Escape
            )
        ) {
            return KeyAction::NotHandled;
        }

        self.sync_from_player(player);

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
                self.move_selection(1);
                KeyAction::UiChanged
            }
            Key::Named(NamedKey::ArrowUp) => {
                self.consumed_nav_key = true;
                self.move_selection(-1);
                KeyAction::UiChanged
            }
            Key::Named(NamedKey::Escape) => {
                self.consumed_nav_key = true;
                self.dismissed_text = Some(self.last_text.clone());
                self.active_state = None;
                self.matches.clear();
                self.selected = 0;
                self.scroll_offset = 0;
                self.last_pointer_pos = None;
                KeyAction::UiChanged
            }
            _ => KeyAction::NotHandled,
        }
    }

    fn move_selection(&mut self, delta: isize) {
        let len = self.matches.len();
        if len == 0 {
            self.selected = 0;
            self.scroll_offset = 0;
            return;
        }
        if delta > 0 {
            self.selected = (self.selected + 1) % len;
        } else if delta < 0 {
            self.selected = if self.selected == 0 {
                len - 1
            } else {
                self.selected - 1
            };
        }
        self.ensure_selected_visible();
    }

    fn scroll_window(&mut self, delta_rows: isize) {
        let len = self.matches.len();
        if len <= MAX_VISIBLE_ROWS {
            return;
        }
        let max_offset = len - MAX_VISIBLE_ROWS;
        if delta_rows > 0 {
            self.scroll_offset = (self.scroll_offset + delta_rows as usize).min(max_offset);
        } else if delta_rows < 0 {
            self.scroll_offset = self.scroll_offset.saturating_sub(delta_rows.unsigned_abs());
        }
        let visible_end = self.scroll_offset + MAX_VISIBLE_ROWS - 1;
        if self.selected < self.scroll_offset {
            self.selected = self.scroll_offset;
        } else if self.selected > visible_end {
            self.selected = visible_end;
        }
    }

    fn ensure_selected_visible(&mut self) {
        let len = self.matches.len();
        if len == 0 {
            self.selected = 0;
            self.scroll_offset = 0;
            return;
        }
        if self.selected >= len {
            self.selected = 0;
        }
        let max_offset = len.saturating_sub(MAX_VISIBLE_ROWS);
        if self.scroll_offset > max_offset {
            self.scroll_offset = max_offset;
        }
        if self.selected < self.scroll_offset {
            self.scroll_offset = self.selected;
        } else if self.selected >= self.scroll_offset + MAX_VISIBLE_ROWS {
            self.scroll_offset = self.selected + 1 - MAX_VISIBLE_ROWS;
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
        self.scroll_offset = 0;
        self.last_pointer_pos = None;
        updated
    }

    fn clear_popup(&mut self) {
        self.active_state = None;
        self.matches.clear();
        self.selected = 0;
        self.scroll_offset = 0;
        self.last_pointer_pos = None;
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
        self.frame_seq = self.frame_seq.wrapping_add(1);
        self.drain_decoded_results(egui_ctx);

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
                self.ensure_selected_visible();
                let total = self.matches.len();
                let visible_count = total.min(MAX_VISIBLE_ROWS);
                let has_scrollbar = total > MAX_VISIBLE_ROWS;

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

                let rows_h = visible_count as f32 * ROW_HEIGHT;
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

                let popup_rect =
                    Rect::from_min_size(pos2(popup_x, popup_y), vec2(popup_width, estimated_h));
                let (cur_pointer_pos, scroll_y) = egui_ctx.input(|i| {
                    let mut wheel_y = 0.0f32;
                    for ev in &i.events {
                        if let egui::Event::MouseWheel { delta, .. } = ev {
                            wheel_y += delta.y;
                        }
                    }
                    (i.pointer.hover_pos(), wheel_y)
                });
                let pointer_moved = cur_pointer_pos != self.last_pointer_pos;
                self.last_pointer_pos = cur_pointer_pos;

                if has_scrollbar
                    && scroll_y != 0.0
                    && cur_pointer_pos.is_some_and(|p| popup_rect.contains(p))
                {
                    if scroll_y < 0.0 {
                        self.scroll_window(1);
                    } else {
                        self.scroll_window(-1);
                    }
                }

                let visible_start = self.scroll_offset;
                let visible_end = (visible_start + visible_count).min(total);

                // Pre-resolve preview textures ONLY for the <=5 visible rows (zero Vec/String clones).
                let mut row_textures: [Option<egui::TextureId>; MAX_VISIBLE_ROWS] =
                    [None; MAX_VISIBLE_ROWS];
                for (slot, pos) in (visible_start..visible_end).enumerate() {
                    let entry_idx = self.matches[pos];
                    let tex = self
                        .current_frame_by_entry(egui_ctx, entry_idx)
                        .map(|(tid, delay)| {
                            if let Some(d) = delay {
                                min_anim_delay_ms =
                                    Some(min_anim_delay_ms.map_or(d, |cur| cur.min(d)));
                            }
                            tid
                        });
                    row_textures[slot] = tex;
                }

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

                                let right_pad = if has_scrollbar { 6.0 } else { 0.0 };
                                let mut first_row_rect: Option<Rect> = None;
                                let mut last_row_rect: Option<Rect> = None;

                                for (slot, pos) in (visible_start..visible_end).enumerate() {
                                    let entry_idx = self.matches[pos];
                                    let code = &self.entries[entry_idx].code;
                                    let tex_opt = row_textures[slot];
                                    let is_selected = pos == self.selected;

                                    let (rect, response) = ui.allocate_exact_size(
                                        vec2(ui.available_width(), ROW_HEIGHT),
                                        Sense::click(),
                                    );
                                    if first_row_rect.is_none() {
                                        first_row_rect = Some(rect);
                                    }
                                    last_row_rect = Some(rect);

                                    if pointer_moved && response.hovered() {
                                        self.selected = pos;
                                    }
                                    if response.clicked() {
                                        clicked_pos = Some(pos);
                                    }

                                    let row_rect = if has_scrollbar {
                                        Rect::from_min_max(
                                            rect.min,
                                            pos2(rect.right() - right_pad, rect.bottom()),
                                        )
                                    } else {
                                        rect
                                    };

                                    let painter = ui.painter();
                                    if is_selected {
                                        painter.rect_filled(
                                            row_rect,
                                            CornerRadius::same(3),
                                            COLOR_SELECTED_BG,
                                        );
                                    } else if response.hovered() {
                                        painter.rect_filled(
                                            row_rect,
                                            CornerRadius::same(3),
                                            COLOR_HOVER_BG,
                                        );
                                    }

                                    // Left: animated GIF/PNG preview
                                    let preview_rect = Rect::from_min_size(
                                        pos2(
                                            row_rect.left() + 4.0,
                                            row_rect.center().y - PREVIEW_SIZE * 0.5,
                                        ),
                                        vec2(PREVIEW_SIZE, PREVIEW_SIZE),
                                    );
                                    if let Some(tid) = tex_opt {
                                        painter.image(
                                            tid,
                                            preview_rect,
                                            Rect::from_min_max(pos2(0.0, 0.0), pos2(1.0, 1.0)),
                                            Color32::WHITE,
                                        );
                                    } else {
                                        painter.rect_filled(
                                            preview_rect,
                                            CornerRadius::same(3),
                                            COLOR_PREVIEW_PLACEHOLDER,
                                        );
                                    }

                                    // Right: green `:` + white code + green `:`
                                    let text_max_w =
                                        (row_rect.right() - (preview_rect.right() + 7.0) - 4.0)
                                            .max(40.0);
                                    let mut job = LayoutJob {
                                        wrap: egui::text::TextWrapping {
                                            max_width: text_max_w,
                                            max_rows: 1,
                                            break_anywhere: true,
                                            overflow_character: Some('…'),
                                        },
                                        ..Default::default()
                                    };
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
                                        row_rect.center().y - galley.size().y * 0.5,
                                    );
                                    painter.galley(text_pos, galley, COLOR_CODE_WHITE);
                                }

                                if has_scrollbar
                                    && let (Some(top_rect), Some(bot_rect)) =
                                        (first_row_rect, last_row_rect)
                                {
                                    let track_top = top_rect.top() + 2.0;
                                    let track_bottom = bot_rect.bottom() - 2.0;
                                    let track_h = (track_bottom - track_top).max(1.0);
                                    let track_x = top_rect.right() - 3.5;
                                    let track_rect = Rect::from_min_max(
                                        pos2(track_x, track_top),
                                        pos2(track_x + 2.5, track_bottom),
                                    );
                                    let painter = ui.painter();
                                    painter.rect_filled(
                                        track_rect,
                                        CornerRadius::same(1),
                                        COLOR_SCROLL_TRACK,
                                    );

                                    let thumb_h = ((visible_count as f32 / total as f32) * track_h)
                                        .clamp(14.0, track_h);
                                    let max_offset = (total - visible_count).max(1);
                                    let progress = (self.scroll_offset as f32 / max_offset as f32)
                                        .clamp(0.0, 1.0);
                                    let thumb_y = track_top + progress * (track_h - thumb_h);
                                    let thumb_rect = Rect::from_min_max(
                                        pos2(track_x, thumb_y),
                                        pos2(track_x + 2.5, thumb_y + thumb_h),
                                    );
                                    painter.rect_filled(
                                        thumb_rect,
                                        CornerRadius::same(1),
                                        COLOR_SCROLL_THUMB,
                                    );
                                }
                            });
                    });

                if let Some(pos) = clicked_pos {
                    mutated = self.apply_selection(pos, player);
                }
            }
        }

        self.evict_lru_if_needed();

        // Schedule next animation tick only when Smooth Motion is ON (or while async decodes are
        // still finishing so freshly decoded previews appear without waiting).
        if !self.in_flight.is_empty() {
            egui_ctx.request_repaint_after(Duration::from_millis(20));
        } else if let Some(delay_ms) = min_anim_delay_ms
            && ruffle_core::frame_interpolation::enabled()
        {
            egui_ctx.request_repaint_after(Duration::from_millis(delay_ms.clamp(20, 250)));
        }

        mutated
    }

    fn current_frame_by_entry(
        &mut self,
        egui_ctx: &egui::Context,
        entry_idx: usize,
    ) -> Option<(egui::TextureId, Option<u64>)> {
        if let Some(cached) = self.decoded.get_mut(&self.entries[entry_idx].code) {
            cached.last_used_frame = self.frame_seq;
            return select_anim_frame(cached.data.as_ref()?, self.anim_epoch);
        }

        let code = self.entries[entry_idx].code.clone();
        let path = self.entries[entry_idx].path.clone();
        self.enqueue_decode(egui_ctx, code, path);
        None
    }

    /// Lazily enqueues async decoding for `code` and returns `(TextureId, optional_anim_delay_ms)`
    /// once cached in GPU memory. Never blocks the UI thread on disk I/O or GIF decoding.
    fn current_frame(
        &mut self,
        egui_ctx: &egui::Context,
        code: &str,
    ) -> Option<(egui::TextureId, Option<u64>)> {
        if let Some(cached) = self.decoded.get_mut(code) {
            cached.last_used_frame = self.frame_seq;
            return select_anim_frame(cached.data.as_ref()?, self.anim_epoch);
        }

        if let Some(path) = self.code_to_path.get(code).cloned() {
            self.enqueue_decode(egui_ctx, code.to_string(), path);
        }
        None
    }

    fn enqueue_decode(&mut self, egui_ctx: &egui::Context, code: String, path: PathBuf) {
        if self.in_flight.contains(&code) || self.in_flight.len() >= MAX_IN_FLIGHT_DECODES {
            return;
        }
        self.ensure_decode_worker();
        if let Some(tx) = &self.decode_tx {
            let req = DecodeRequest {
                catalog_gen: self.catalog_gen,
                code: code.clone(),
                path,
                egui_ctx: egui_ctx.clone(),
            };
            if tx.send(req).is_ok() {
                self.in_flight.insert(code);
            }
        }
    }
}

fn select_anim_frame(
    emoji: &DecodedEmoji,
    anim_epoch: Instant,
) -> Option<(egui::TextureId, Option<u64>)> {
    if emoji.frames.is_empty() {
        return None;
    }
    if emoji.frames.len() == 1 || emoji.total_ms == 0 {
        return Some((emoji.frames[0].texture.id(), None));
    }

    let elapsed = (anim_epoch.elapsed().as_millis() as u64) % emoji.total_ms;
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

fn match_emojis_into(entries: &[EmojiEntry], query: &str, out: &mut Vec<usize>) {
    out.clear();
    let q = query.trim().to_ascii_lowercase();
    if q.is_empty() {
        out.extend(0..entries.len());
        return;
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

    ranked.sort_unstable_by(|a, b| {
        a.0.cmp(&b.0)
            .then_with(|| entries[a.1].code.cmp(&entries[b.1].code))
    });
    out.reserve(ranked.len());
    out.extend(ranked.into_iter().map(|(_, idx)| idx));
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

fn decode_emoji_file_raw(path: &Path) -> Option<DecodedRawEmoji> {
    let bytes = std::fs::read(path).ok()?;
    let is_gif = path
        .extension()
        .and_then(|e| e.to_str())
        .is_some_and(|e| e.eq_ignore_ascii_case("gif"));

    if is_gif {
        decode_gif_raw(&bytes)
    } else {
        decode_static_image_raw(&bytes)
    }
}

fn target_texture_dims(w: usize, h: usize, max_dim: usize) -> (usize, usize) {
    if w <= max_dim && h <= max_dim {
        return (w, h);
    }
    if w >= h {
        let dh = ((h as f64 * max_dim as f64) / w as f64)
            .round()
            .max(1.0) as usize;
        (max_dim, dh)
    } else {
        let dw = ((w as f64 * max_dim as f64) / h as f64)
            .round()
            .max(1.0) as usize;
        (dw, max_dim)
    }
}

fn resize_rgba_bilinear(
    src: &[u8],
    src_w: usize,
    src_h: usize,
    dst_w: usize,
    dst_h: usize,
    dst: &mut [u8],
) {
    let scale_x = src_w as f32 / dst_w as f32;
    let scale_y = src_h as f32 / dst_h as f32;
    let max_x = src_w - 1;
    let max_y = src_h - 1;

    for dy in 0..dst_h {
        let sy = ((dy as f32 + 0.5) * scale_y - 0.5).clamp(0.0, max_y as f32);
        let y0 = sy.floor() as usize;
        let y1 = (y0 + 1).min(max_y);
        let fy = sy - y0 as f32;

        for dx in 0..dst_w {
            let sx = ((dx as f32 + 0.5) * scale_x - 0.5).clamp(0.0, max_x as f32);
            let x0 = sx.floor() as usize;
            let x1 = (x0 + 1).min(max_x);
            let fx = sx - x0 as f32;

            let w00 = (1.0 - fx) * (1.0 - fy);
            let w10 = fx * (1.0 - fy);
            let w01 = (1.0 - fx) * fy;
            let w11 = fx * fy;

            let i00 = (y0 * src_w + x0) * 4;
            let i10 = (y0 * src_w + x1) * 4;
            let i01 = (y1 * src_w + x0) * 4;
            let i11 = (y1 * src_w + x1) * 4;

            let a00 = src[i00 + 3] as f32 * w00;
            let a10 = src[i10 + 3] as f32 * w10;
            let a01 = src[i01 + 3] as f32 * w01;
            let a11 = src[i11 + 3] as f32 * w11;
            let sum_a = a00 + a10 + a01 + a11;

            let out = (dy * dst_w + dx) * 4;
            if sum_a <= 0.001 {
                dst[out..out + 4].fill(0);
            } else {
                let inv_a = 1.0 / sum_a;
                let r = (src[i00] as f32 * a00
                    + src[i10] as f32 * a10
                    + src[i01] as f32 * a01
                    + src[i11] as f32 * a11)
                    * inv_a;
                let g = (src[i00 + 1] as f32 * a00
                    + src[i10 + 1] as f32 * a10
                    + src[i01 + 1] as f32 * a01
                    + src[i11 + 1] as f32 * a11)
                    * inv_a;
                let b = (src[i00 + 2] as f32 * a00
                    + src[i10 + 2] as f32 * a10
                    + src[i01 + 2] as f32 * a01
                    + src[i11 + 2] as f32 * a11)
                    * inv_a;
                dst[out] = r.round().clamp(0.0, 255.0) as u8;
                dst[out + 1] = g.round().clamp(0.0, 255.0) as u8;
                dst[out + 2] = b.round().clamp(0.0, 255.0) as u8;
                dst[out + 3] = sum_a.round().clamp(0.0, 255.0) as u8;
            }
        }
    }
}

fn decode_static_image_raw(bytes: &[u8]) -> Option<DecodedRawEmoji> {
    let img = image::load_from_memory(bytes).ok()?.to_rgba8();
    let w = img.width() as usize;
    let h = img.height() as usize;
    if w == 0 || h == 0 || w > 2048 || h > 2048 {
        return None;
    }
    let (dst_w, dst_h) = target_texture_dims(w, h, MAX_TEXTURE_DIM);
    let color_img = if dst_w == w && dst_h == h {
        ColorImage::from_rgba_unmultiplied([w, h], img.as_raw())
    } else {
        let mut scaled = vec![0u8; dst_w * dst_h * 4];
        resize_rgba_bilinear(img.as_raw(), w, h, dst_w, dst_h, &mut scaled);
        ColorImage::from_rgba_unmultiplied([dst_w, dst_h], &scaled)
    };
    let approx_bytes = dst_w * dst_h * 4;
    Some(DecodedRawEmoji {
        frames: vec![RawEmojiFrame {
            image: color_img,
            delay_ms: 0,
        }],
        total_ms: 0,
        approx_bytes,
    })
}

fn decode_gif_raw(bytes: &[u8]) -> Option<DecodedRawEmoji> {
    let mut opts = gif::DecodeOptions::new();
    opts.set_color_output(gif::ColorOutput::RGBA);
    let mut decoder = opts.read_info(std::io::Cursor::new(bytes)).ok()?;

    let canvas_w = decoder.width() as usize;
    let canvas_h = decoder.height() as usize;
    if canvas_w == 0 || canvas_h == 0 || canvas_w > MAX_GIF_DIM || canvas_h > MAX_GIF_DIM {
        return None;
    }

    let (dst_w, dst_h) = target_texture_dims(canvas_w, canvas_h, MAX_TEXTURE_DIM);
    let needs_scale = dst_w != canvas_w || dst_h != canvas_h;

    let mut canvas = vec![0u8; canvas_w * canvas_h * 4];
    let mut prev_canvas = vec![0u8; canvas_w * canvas_h * 4];
    let mut scaled_buf = if needs_scale {
        vec![0u8; dst_w * dst_h * 4]
    } else {
        Vec::new()
    };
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
        let color_img = if needs_scale {
            resize_rgba_bilinear(&canvas, canvas_w, canvas_h, dst_w, dst_h, &mut scaled_buf);
            ColorImage::from_rgba_unmultiplied([dst_w, dst_h], &scaled_buf)
        } else {
            ColorImage::from_rgba_unmultiplied([canvas_w, canvas_h], &canvas)
        };
        frames.push(RawEmojiFrame {
            image: color_img,
            delay_ms,
        });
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

    let approx_bytes = frames.len() * dst_w * dst_h * 4;
    Some(DecodedRawEmoji {
        frames,
        total_ms,
        approx_bytes,
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    fn sample_entries(count: usize) -> Vec<EmojiEntry> {
        (0..count)
            .map(|i| EmojiEntry {
                code: format!("emoji_{i:02}"),
                path: PathBuf::from(format!("emoji_{i:02}.gif")),
            })
            .collect()
    }

    #[test]
    fn matches_all_emojis_not_only_five() {
        let entries = sample_entries(25);
        let mut out = Vec::new();
        match_emojis_into(&entries, "", &mut out);
        assert_eq!(out.len(), 25);

        match_emojis_into(&entries, "emoji_", &mut out);
        assert_eq!(out.len(), 25);

        match_emojis_into(&entries, "emoji_1", &mut out);
        assert_eq!(out.len(), 10); // emoji_10..emoji_19
    }

    #[test]
    fn wraps_selection_and_scrolls_five_row_window() {
        let mut overlay = EmojiOverlay {
            entries: sample_entries(10),
            code_to_path: HashMap::new(),
            decoded: HashMap::new(),
            decoded_bytes: 0,
            frame_seq: 0,
            catalog_gen: 0,
            decode_tx: None,
            decode_rx: None,
            in_flight: HashSet::new(),
            dir_sig: Vec::new(),
            last_reload_check: Instant::now(),
            anim_epoch: Instant::now(),
            active_state: None,
            active_colon_byte: 0,
            last_text: String::new(),
            dismissed_text: None,
            matches: (0..10).collect(),
            selected: 0,
            scroll_offset: 0,
            last_pointer_pos: None,
            consumed_nav_key: false,
        };

        // ArrowUp from 0 wraps to last item (9) and scrolls window to [5..10).
        overlay.move_selection(-1);
        assert_eq!(overlay.selected, 9);
        assert_eq!(overlay.scroll_offset, 5);

        // ArrowDown from 9 wraps back to 0 and window [0..5).
        overlay.move_selection(1);
        assert_eq!(overlay.selected, 0);
        assert_eq!(overlay.scroll_offset, 0);

        // ArrowDown 5 times moves selected to 5 and window to [1..6).
        for _ in 0..5 {
            overlay.move_selection(1);
        }
        assert_eq!(overlay.selected, 5);
        assert_eq!(overlay.scroll_offset, 1);
    }

    #[test]
    fn lru_eviction_caps_count_and_bytes_without_evicting_active_frame() {
        let mut overlay = EmojiOverlay {
            entries: Vec::new(),
            code_to_path: HashMap::new(),
            decoded: HashMap::new(),
            decoded_bytes: 0,
            frame_seq: 100,
            catalog_gen: 0,
            decode_tx: None,
            decode_rx: None,
            in_flight: HashSet::new(),
            dir_sig: Vec::new(),
            last_reload_check: Instant::now(),
            anim_epoch: Instant::now(),
            active_state: None,
            active_colon_byte: 0,
            last_text: String::new(),
            dismissed_text: None,
            matches: Vec::new(),
            selected: 0,
            scroll_offset: 0,
            last_pointer_pos: None,
            consumed_nav_key: false,
        };

        // Insert 40 cached emojis (each 1 MB -> 40 MB > MAX_CACHED_BYTES & 40 > MAX_CACHED_EMOJIS).
        for i in 0..40usize {
            let last_used = if i >= 35 { 100 } else { i as u64 };
            let bytes = 1024 * 1024;
            overlay.decoded.insert(
                format!("e{i:02}"),
                CachedEmoji {
                    data: None,
                    bytes,
                    last_used_frame: last_used,
                },
            );
            overlay.decoded_bytes += bytes;
        }

        overlay.evict_lru_if_needed();

        assert!(overlay.decoded.len() <= MAX_CACHED_EMOJIS);
        assert!(overlay.decoded_bytes <= MAX_CACHED_BYTES);
        // All 5 active-frame emojis (e35..e39) must remain cached.
        for i in 35..40 {
            assert!(overlay.decoded.contains_key(&format!("e{i:02}")));
        }
        // Oldest emojis (e00..e15) must have been evicted.
        assert!(!overlay.decoded.contains_key("e00"));
    }

    #[test]
    fn downscales_oversized_textures_preserving_aspect_ratio() {
        assert_eq!(target_texture_dims(112, 112, MAX_TEXTURE_DIM), (112, 112));
        assert_eq!(target_texture_dims(512, 512, MAX_TEXTURE_DIM), (128, 128));
        assert_eq!(target_texture_dims(360, 406, MAX_TEXTURE_DIM), (113, 128));
    }
}

