pub(crate) mod context_menu;
mod controller;
pub mod dialogs;
pub(crate) mod death_overlay;
pub(crate) mod emoji_overlay;
pub(crate) mod join_autocomplete;
mod locale;
mod menu_bar;
mod grimcodex_menu;
mod movie;
mod picker;
mod prompt;
mod theme;
mod widgets;

pub use controller::GuiController;
pub use dialogs::DialogDescriptor;
pub use locale::LocalizableText;
pub use locale::available_languages;
pub use locale::optional_text;
pub use locale::text;
pub use locale::text_with_args;
pub use movie::MovieView;
pub use picker::FilePicker;
use ruffle_frontend_utils::content::ContentDescriptor;
pub use theme::ThemePreference;

use crate::custom_event::RuffleEvent;
use crate::gui::context_menu::ContextMenu;
use crate::gui::death_overlay::DeathOverlay;
use crate::gui::emoji_overlay::EmojiOverlay;
use crate::gui::join_autocomplete::{JoinAutocomplete, KeyAction as JoinAutocompleteKeyAction};
use crate::gui::prompt::{Action, Prompt};
use crate::player::LaunchOptions;
use crate::preferences::GlobalPreferences;
use dialogs::Dialogs;
use egui::*;
use menu_bar::MenuBar;
use rfd::AsyncFileDialog;
use ruffle_core::debug_ui::Message as DebugMessage;
use ruffle_core::{Player, PlayerEvent};
use std::sync::{MutexGuard, Weak};
use std::{fs, mem};
use winit::event_loop::EventLoopProxy;

/// Size of the top menu bar in pixels.
/// This is the offset at which the movie will be shown,
/// and added to the window size if trying to match a movie.
pub const MENU_HEIGHT: u32 = 24;

/// The main controller for the Ruffle GUI.
pub struct RuffleGui {
    event_loop: EventLoopProxy<RuffleEvent>,
    context_menu: Option<ContextMenu>,
    /// AQW build: GrimCodex's questions in the game window (see `prompt`), the first one shown.
    prompts: Vec<Prompt>,
    /// AQW build: floating `/join` map autocomplete above the chatbox.
    join_autocomplete: JoinAutocomplete,
    /// AQW build: animated `:emoji:` overlay (chat log + speech bubbles) & green `:` autocomplete.
    emoji_overlay: EmojiOverlay,
    /// AQW build: minimalist Elden Ring-inspired tarnished gold death & respawn overlay.
    death_overlay: DeathOverlay,
    /// AQW build: Low Resource Mode (Flash GPU rendering suspended while bots & network stay live).
    low_resource: bool,
    dialogs: Dialogs,
    menu_bar: MenuBar,

    was_suspended_before_debug: bool,
    preferences: GlobalPreferences,
}

impl RuffleGui {
    fn new(
        window: Weak<winit::window::Window>,
        event_loop: EventLoopProxy<RuffleEvent>,
        default_content: Option<ContentDescriptor>,
        default_launch_options: LaunchOptions,
        preferences: GlobalPreferences,
    ) -> Self {
        Self {
            was_suspended_before_debug: false,

            context_menu: None,
            prompts: Vec::new(),
            join_autocomplete: JoinAutocomplete::new(),
            emoji_overlay: EmojiOverlay::new(),
            death_overlay: DeathOverlay::new(),
            low_resource: false,
            dialogs: Dialogs::new(
                preferences.clone(),
                default_launch_options.clone(),
                default_content,
                window,
                event_loop.clone(),
            ),
            menu_bar: MenuBar::new(
                event_loop.clone(),
                default_launch_options,
                preferences.clone(),
            ),

            event_loop,
            preferences,
        }
    }

    /// Renders all of the main Ruffle UI, including the main menu and context menus.
    /// Returns `true` if a UI interaction (like clicking `/join` autocomplete) mutated movie state.
    fn update(
        &mut self,
        egui_ctx: &egui::Context,
        egui_ui: &mut egui::Ui,
        show_menu: bool,
        mut player: Option<&mut Player>,
        menu_height_offset: f64,
        movie_to_window: impl Fn(f64, f64) -> (f64, f64),
    ) -> bool {
        let mut movie_mutated = false;
        let locale = self.preferences.language();

        if self.low_resource {
            draw_low_resource_overlay(egui_ctx);
            return false;
        }

        self.menu_bar
            .consume_shortcuts(egui_ctx, &mut self.dialogs, player.as_deref_mut());
        if show_menu {
            self.menu_bar
                .show(&locale, egui_ui, &mut self.dialogs, player.as_deref_mut());
        }

        self.dialogs.show(&locale, egui_ctx, player.as_deref_mut());

        if let Some(player) = player {
            let was_suspended = player.debug_ui().should_suspend_player();
            player.show_debug_ui(egui_ctx, menu_height_offset);
            if was_suspended != player.debug_ui().should_suspend_player() {
                if player.debug_ui().should_suspend_player() {
                    self.was_suspended_before_debug = !player.is_playing();
                    player.set_is_playing(false);
                } else {
                    player.set_is_playing(!self.was_suspended_before_debug);
                }
            }
            for item in player.debug_ui().items_to_save() {
                let dialog = AsyncFileDialog::new().set_file_name(&item.suggested_name);
                let picker = self.dialogs.file_picker();
                let result = picker.show_dialog(dialog, |d| d.save_file());
                if let Some(result) = result {
                    tokio::spawn(async move {
                        let Some(handle) = result.await else {
                            return;
                        };
                        let path = handle.path();
                        if let Err(e) = fs::write(path, item.data) {
                            tracing::error!(
                                "Couldn't save {} to {path:?}: {e}",
                                item.suggested_name,
                            );
                        }
                    });
                }
            }

            if let Some(context_menu) = &mut self.context_menu
                && !context_menu.show(&locale, egui_ctx, &self.event_loop, player.is_fullscreen())
            {
                self.close_context_menu(player);
            }

            if self.context_menu.is_none()
                && self
                    .join_autocomplete
                    .show(egui_ctx, player, &movie_to_window)
            {
                movie_mutated = true;
            }

            let allow_emoji_popup =
                self.context_menu.is_none() && !self.join_autocomplete.is_visible();
            if self.emoji_overlay.show(
                egui_ctx,
                player,
                self.low_resource,
                allow_emoji_popup,
                &movie_to_window,
            ) {
                movie_mutated = true;
            }

            self.death_overlay.show(egui_ctx, self.low_resource);
        };

        if let Some(prompt) = self.prompts.first()
            && let Some(picked) = prompt.show(egui_ctx)
        {
            match self.prompts.remove(0).into_action(picked) {
                Some(Action::RestartWithGraphics(choice)) => {
                    let _ = self.event_loop.send_event(RuffleEvent::GrimCodexSetting(
                        crate::grimcodex::Setting::RestartWithGraphics(choice),
                    ));
                }
                Some(Action::OpenReleasesPage) => crate::grimcodex::open_releases_page(),
                Some(Action::OpenGraphicsSettings) => crate::grimcodex::open_graphics_settings(),
                Some(Action::SkipVersion(version)) => crate::grimcodex::skip_update(&version),
                Some(Action::StopUpdateReminders) => crate::grimcodex::set_update_reminders(false),
                Some(Action::Restart) => {
                    let _ = self
                        .event_loop
                        .send_event(RuffleEvent::GrimCodexSetting(crate::grimcodex::Setting::Restart));
                }
                Some(Action::TurnOnPerformance(level)) => {
                    let _ = self.event_loop.send_event(RuffleEvent::GrimCodexSetting(
                        crate::grimcodex::Setting::Performance(level),
                    ));
                }
                None => {}
            }
        }

        movie_mutated
    }

    /// AQW build: asks in the game window before restarting with `choice`. A Windows message
    /// box opened from winit's event handler was never shown: Windows shows one when its message
    /// queue goes idle, and inside the handler winit answered every repaint with another. The
    /// game looked frozen (its window disabled behind the invisible box) until it was ended in
    /// Task Manager.
    pub fn ask_graphics_restart(&mut self, choice: Option<crate::grimcodex::Graphics>) {
        // A later pick replaces an earlier one still being asked about.
        self.prompts.retain(|prompt| !prompt.is_graphics());
        self.prompts.push(Prompt::graphics(choice));
    }

    /// AQW build: offers the restart that gives frame interpolation its full speed (see
    /// `Prompt::interpolation_restart`), or takes the offer back (`wanted` false:
    /// interpolation was turned off again).
    pub fn offer_interpolation_restart(&mut self, wanted: bool) {
        self.prompts.retain(|prompt| !prompt.is_interpolation_restart());
        if wanted {
            self.prompts.push(Prompt::interpolation_restart());
        }
    }

    /// AQW build: tells the player something in the game window (see `grimcodex::Notice`).
    pub fn show_notice(&mut self, notice: crate::grimcodex::Notice) {
        self.prompts.push(Prompt::notice(notice));
    }

    pub fn show_context_menu(
        &mut self,
        menu: Vec<ruffle_core::ContextMenuItem>,
        settings: Option<crate::grimcodex::MenuSettings>,
        close_event: PlayerEvent,
    ) {
        if !menu.is_empty() || settings.is_some() {
            self.context_menu = Some(ContextMenu::new(menu, settings, close_event));
        }
    }

    pub fn close_context_menu(&mut self, player: &mut Player) {
        if let Some(context_menu) = mem::take(&mut self.context_menu) {
            player.handle_event(context_menu.close_event());
        }
    }

    pub fn is_context_menu_visible(&self) -> bool {
        self.context_menu.is_some()
    }

    pub fn is_join_autocomplete_visible(&self) -> bool {
        self.join_autocomplete.is_visible()
            || self.emoji_overlay.has_visible_content(self.low_resource)
            || self.death_overlay.has_visible_content(self.low_resource)
    }

    pub fn needs_egui_pass(&self, show_menu: bool, player: Option<&mut Player>) -> bool {
        self.low_resource
            || show_menu
            || self.dialogs.has_open_dialogs()
            || self.context_menu.is_some()
            || self.join_autocomplete.is_visible()
            || self.emoji_overlay.needs_egui_pass(self.low_resource)
            || self.death_overlay.needs_egui_pass(self.low_resource)
            || !self.prompts.is_empty()
            || player.is_some_and(|p| p.debug_ui().has_open_windows())
    }

    pub fn sync_join_autocomplete(&mut self, player: &mut Player) {
        self.join_autocomplete.sync_from_player(player);
        self.emoji_overlay.sync_from_player(player);
    }

    pub fn handle_join_autocomplete_key(
        &mut self,
        logical_key: &winit::keyboard::Key,
        player: &mut Player,
    ) -> JoinAutocompleteKeyAction {
        let join_res = self.join_autocomplete.handle_key_pressed(logical_key, player);
        if join_res != JoinAutocompleteKeyAction::NotHandled {
            return join_res;
        }
        self.emoji_overlay.handle_key_pressed(logical_key, player)
    }

    pub fn take_join_autocomplete_consumed_nav_key(&mut self) -> bool {
        self.join_autocomplete.take_consumed_nav_key()
            || self.emoji_overlay.take_consumed_nav_key()
    }

    pub fn set_low_resource(&mut self, enabled: bool) {
        self.low_resource = enabled;
    }

    pub fn is_low_resource(&self) -> bool {
        self.low_resource
    }

    /// Notifies the GUI that the player has been destroyed.
    fn on_player_destroyed(&mut self) {
        self.dialogs.close_dialogs_with_notifiers();
    }

    /// Notifies the GUI that a new player was created.
    fn on_player_created(
        &mut self,
        opt: LaunchOptions,
        content_descriptor: ContentDescriptor,
        mut player: MutexGuard<Player>,
    ) {
        self.menu_bar.currently_opened = Some((content_descriptor.clone(), opt.clone()));

        // Update dialog state to reflect the newly-opened movie's options.
        self.dialogs
            .recreate_open_dialog(opt, Some(content_descriptor), self.event_loop.clone());

        let vol = if crate::grimcodex::muted() {
            0.0
        } else {
            self.dialogs.volume_controls.get_volume()
        };
        player.set_volume(vol);
    }
}

fn draw_low_resource_overlay(egui_ctx: &egui::Context) {
    let screen = egui_ctx.content_rect();
    let painter = egui_ctx.layer_painter(LayerId::new(
        Order::Foreground,
        Id::new("grimcodex_super_lag_killer"),
    ));
    painter.rect_filled(screen, CornerRadius::ZERO, Color32::from_rgb(16, 18, 24));
}
