//! AQW build: minimalist Elden Ring-inspired tarnished gold death & respawn overlay.
//!
//! Reads the live death state and countdown seconds published by `ruffle_core::aqw_death`
//! (zero allocations, zero caches, zero timers/threads) and renders directly onto the GPU
//! `egui` layer when the player is dead. Completely dormant (0 draw calls, 0 repaints)
//! whenever the player is alive.

use egui::{
    Align2, Color32, CornerRadius, FontFamily, FontId, Id, LayerId, Mesh, Order, Painter, Pos2,
    Rect, Shape, pos2, vec2,
};
use std::time::{Duration, Instant};

const FADE_IN_SECS: f32 = 0.35;
const FADE_OUT_SECS: f32 = 0.25;
const ABSENCE_DEBOUNCE: Duration = Duration::from_millis(120);

pub struct DeathOverlay {
    active: bool,
    last_seconds: u8,
    total_secs: f32,
    started_at: Instant,
    last_progress: f32,
    last_seen_at: Instant,
    last_frame_at: Instant,
    fade_alpha: f32,
}

impl DeathOverlay {
    pub fn new() -> Self {
        let now = Instant::now();
        Self {
            active: false,
            last_seconds: 10,
            total_secs: 10.0,
            started_at: now,
            last_progress: 1.0,
            last_seen_at: now - ABSENCE_DEBOUNCE,
            last_frame_at: now,
            fade_alpha: 0.0,
        }
    }

    pub fn has_visible_content(&self, low_resource: bool) -> bool {
        if low_resource || !ruffle_core::frame_interpolation::enabled() {
            return false;
        }
        ruffle_core::aqw_death::is_active() || self.active || self.fade_alpha > 0.001
    }

    pub fn needs_egui_pass(&self, low_resource: bool) -> bool {
        !low_resource && (ruffle_core::aqw_death::is_active() || self.active || self.fade_alpha > 0.001)
    }

    pub fn show(&mut self, egui_ctx: &egui::Context, low_resource: bool) {
        let now = Instant::now();
        let dt = now
            .duration_since(self.last_frame_at)
            .as_secs_f32()
            .clamp(0.0, 0.1);
        self.last_frame_at = now;

        if low_resource {
            self.active = false;
            self.fade_alpha = 0.0;
            return;
        }

        if let Some(raw_secs) = ruffle_core::aqw_death::snapshot() {
            self.last_seen_at = now;
            if !self.active {
                let init_secs = if raw_secs == 0 { 10 } else { raw_secs };
                self.active = true;
                self.last_seconds = init_secs;
                self.total_secs = (init_secs as f32).max(1.0);
                self.started_at = now;
                self.last_progress = 1.0;
            } else if raw_secs < self.last_seconds {
                let is_plausible_drop = raw_secs > 0 || self.last_seconds <= 2;
                if is_plausible_drop {
                    self.last_seconds = raw_secs;
                }
            }
            self.fade_alpha = (self.fade_alpha + dt / FADE_IN_SECS).min(1.0);
        } else if self.active && now.duration_since(self.last_seen_at) < ABSENCE_DEBOUNCE {
            self.fade_alpha = (self.fade_alpha + dt / FADE_IN_SECS).min(1.0);
        } else {
            self.active = false;
            self.fade_alpha = (self.fade_alpha - dt / FADE_OUT_SECS).max(0.0);
        }

        if self.active {
            // Pure wall-clock constant-velocity linear drain: 100% seamless with zero
            // per-second pause or speed-up jitter.
            let elapsed = now.duration_since(self.started_at).as_secs_f32().max(0.0);
            self.last_progress = (1.0 - elapsed / self.total_secs).clamp(0.0, 1.0);
        }

        if self.fade_alpha <= 0.001 {
            return;
        }

        // When Smooth Motion is ON, request continuous frames for 60Hz+ bar/fade smoothness.
        // When Smooth Motion is OFF, animate cleanly in lockstep with AQW's native 24 FPS cadence.
        if ruffle_core::frame_interpolation::enabled() {
            egui_ctx.request_repaint();
        }

        let eased = ease_out_cubic(self.fade_alpha);
        let screen = egui_ctx.content_rect();
        if screen.width() < 120.0 || screen.height() < 80.0 {
            return;
        }

        let painter = egui_ctx
            .layer_painter(LayerId::new(Order::Middle, Id::new("grimcodex_death_overlay")))
            .with_clip_rect(screen);

        // 1. Signature Elden Ring central dark horizontal band (no full-screen dark filter).
        let band_cy = screen.top() + screen.height() * 0.48;
        let core_h = (screen.height() * 0.24).clamp(108.0, 162.0);
        let feather_h = (screen.height() * 0.085).clamp(24.0, 56.0);
        let core_top = band_cy - core_h * 0.5;
        let core_bottom = band_cy + core_h * 0.5;

        let band_solid = Color32::from_rgba_unmultiplied(7, 6, 9, (128.0 * eased).round() as u8);
        let band_clear = Color32::from_rgba_unmultiplied(7, 6, 9, 0);

        paint_vertical_gradient(
            &painter,
            Rect::from_min_max(
                pos2(screen.left(), core_top - feather_h),
                pos2(screen.right(), core_top),
            ),
            band_clear,
            band_solid,
        );
        painter.rect_filled(
            Rect::from_min_max(
                pos2(screen.left(), core_top),
                pos2(screen.right(), core_bottom),
            ),
            CornerRadius::ZERO,
            band_solid,
        );
        paint_vertical_gradient(
            &painter,
            Rect::from_min_max(
                pos2(screen.left(), core_bottom),
                pos2(screen.right(), core_bottom + feather_h),
            ),
            band_solid,
            band_clear,
        );

        // 2. Tapered tarnished-gold hairline borders along top & bottom of the central band.
        let line_w = (screen.width() * 0.62).clamp(220.0, 680.0);
        let cx = screen.center().x;
        let line_gold =
            Color32::from_rgba_unmultiplied(212, 175, 106, (124.0 * eased).round() as u8);
        let line_clear = Color32::from_rgba_unmultiplied(212, 175, 106, 0);
        paint_tapered_rule(&painter, cx, core_top, line_w, 1.2, line_gold, line_clear);
        paint_tapered_rule(
            &painter,
            cx,
            core_bottom,
            line_w,
            1.2,
            line_gold,
            line_clear,
        );

        // 4. "YOU DIED" in tarnished Elden Ring gold serif with crisp fixed tracking.
        let serif = FontFamily::Name("serif".into());
        let title_size = (screen.height() * 0.080).clamp(28.0, 58.0);
        let title_font = FontId::new(title_size, serif.clone());
        let tracking = (title_size * 0.17).clamp(5.0, 11.0);

        let title_y = band_cy - core_h * 0.16;
        let glow_color =
            Color32::from_rgba_unmultiplied(196, 152, 72, (42.0 * eased).round() as u8);
        let shadow_color =
            Color32::from_rgba_unmultiplied(0, 0, 0, (215.0 * eased).round() as u8);
        let gold_color =
            Color32::from_rgba_unmultiplied(218, 182, 114, (250.0 * eased).round() as u8);

        // Soft warm gold halo + crisp shadow + primary burnished gold glyphs.
        paint_tracked_text(
            &painter,
            pos2(cx, title_y),
            "YOU DIED",
            &title_font,
            tracking,
            glow_color,
            vec2(-1.4, 0.0),
        );
        paint_tracked_text(
            &painter,
            pos2(cx, title_y),
            "YOU DIED",
            &title_font,
            tracking,
            glow_color,
            vec2(1.4, 0.0),
        );
        paint_tracked_text(
            &painter,
            pos2(cx, title_y),
            "YOU DIED",
            &title_font,
            tracking,
            shadow_color,
            vec2(0.0, 2.0),
        );
        paint_tracked_text(
            &painter,
            pos2(cx, title_y),
            "YOU DIED",
            &title_font,
            tracking,
            gold_color,
            vec2(0.0, 0.0),
        );

        // 5. Minimalist respawn progress bar & countdown text.
        let progress = self.last_progress;

        let bar_w = (screen.width() * 0.23).clamp(150.0, 260.0);
        let bar_h = 2.5;
        let bar_y = band_cy + core_h * 0.18;
        let bar_rect = Rect::from_center_size(pos2(cx, bar_y), vec2(bar_w, bar_h));

        let track_color =
            Color32::from_rgba_unmultiplied(218, 182, 114, (36.0 * eased).round() as u8);
        painter.rect_filled(bar_rect, CornerRadius::same(2), track_color);

        let fill_w = bar_w * progress;
        if fill_w > 1.0 {
            let fill_rect = Rect::from_min_size(bar_rect.left_top(), vec2(fill_w, bar_h));
            let fill_left =
                Color32::from_rgba_unmultiplied(178, 140, 74, (220.0 * eased).round() as u8);
            let fill_right =
                Color32::from_rgba_unmultiplied(244, 218, 158, (245.0 * eased).round() as u8);
            paint_horizontal_gradient(&painter, fill_rect, fill_left, fill_right);
        }

        let label_y = bar_y + 15.0;
        let label_size = (screen.height() * 0.021).clamp(11.0, 13.5);
        let label_font = FontId::new(label_size, serif);
        let label_text = if self.last_seconds == 0 {
            "R E S P A W N I N G . . .".to_string()
        } else {
            format!("R E S P A W N   I N   {:02} S", self.last_seconds)
        };
        let label_color =
            Color32::from_rgba_unmultiplied(216, 194, 150, (214.0 * eased).round() as u8);
        painter.text(
            pos2(cx, label_y + 1.0),
            Align2::CENTER_CENTER,
            &label_text,
            label_font.clone(),
            Color32::from_rgba_unmultiplied(0, 0, 0, (185.0 * eased).round() as u8),
        );
        painter.text(
            pos2(cx, label_y),
            Align2::CENTER_CENTER,
            &label_text,
            label_font,
            label_color,
        );
    }
}

#[inline]
fn ease_out_cubic(t: f32) -> f32 {
    let inv = 1.0 - t.clamp(0.0, 1.0);
    1.0 - inv * inv * inv
}

fn paint_vertical_gradient(painter: &Painter, rect: Rect, top: Color32, bottom: Color32) {
    let mut mesh = Mesh::default();
    mesh.colored_vertex(rect.left_top(), top);
    mesh.colored_vertex(rect.right_top(), top);
    mesh.colored_vertex(rect.right_bottom(), bottom);
    mesh.colored_vertex(rect.left_bottom(), bottom);
    mesh.add_triangle(0, 1, 2);
    mesh.add_triangle(0, 2, 3);
    painter.add(Shape::mesh(mesh));
}

fn paint_horizontal_gradient(painter: &Painter, rect: Rect, left: Color32, right: Color32) {
    let mut mesh = Mesh::default();
    mesh.colored_vertex(rect.left_top(), left);
    mesh.colored_vertex(rect.right_top(), right);
    mesh.colored_vertex(rect.right_bottom(), right);
    mesh.colored_vertex(rect.left_bottom(), left);
    mesh.add_triangle(0, 1, 2);
    mesh.add_triangle(0, 2, 3);
    painter.add(Shape::mesh(mesh));
}

fn paint_tapered_rule(
    painter: &Painter,
    cx: f32,
    y: f32,
    width: f32,
    thickness: f32,
    center_color: Color32,
    edge_color: Color32,
) {
    let half_w = width * 0.5;
    let half_t = thickness * 0.5;
    let left_rect = Rect::from_min_max(pos2(cx - half_w, y - half_t), pos2(cx, y + half_t));
    let right_rect = Rect::from_min_max(pos2(cx, y - half_t), pos2(cx + half_w, y + half_t));
    paint_horizontal_gradient(painter, left_rect, edge_color, center_color);
    paint_horizontal_gradient(painter, right_rect, center_color, edge_color);
}

fn paint_tracked_text(
    painter: &Painter,
    center: Pos2,
    text: &str,
    font: &FontId,
    tracking: f32,
    color: Color32,
    offset: egui::Vec2,
) {
    // Measure each glyph once so total width is centered precisely with custom tracking.
    let mut buf = [0u8; 4];
    let mut total_w = 0.0f32;
    let char_count = text.chars().count();
    if char_count == 0 {
        return;
    }

    let mut widths = [0.0f32; 16];
    for (idx, ch) in text.chars().enumerate().take(widths.len()) {
        let w = if ch == ' ' {
            font.size * 0.42
        } else {
            let s = ch.encode_utf8(&mut buf);
            painter
                .layout_no_wrap(s.to_string(), font.clone(), color)
                .size()
                .x
        };
        widths[idx] = w;
        total_w += w;
        if idx + 1 < char_count {
            total_w += tracking;
        }
    }

    let mut cursor_x = center.x - total_w * 0.5 + offset.x;
    let y = center.y + offset.y;
    for (idx, ch) in text.chars().enumerate().take(widths.len()) {
        let w = widths[idx];
        if ch != ' ' {
            let s = ch.encode_utf8(&mut buf);
            painter.text(
                pos2(cursor_x + w * 0.5, y),
                Align2::CENTER_CENTER,
                s,
                font.clone(),
                color,
            );
        }
        cursor_x += w + tracking;
    }
}

