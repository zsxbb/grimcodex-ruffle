//! Custom event type for desktop ruffle

use ruffle_core::events::PlayerNotification;
use ruffle_frontend_utils::content::ContentDescriptor;

use crate::gui::DialogDescriptor;
use crate::player::{LaunchOptions, PlayerRunnable};

pub enum OpenType {
    File,
    Directory,
}

/// User-defined events.
pub enum RuffleEvent {
    /// Indicates that a task is ready to be polled.
    TaskPoll(PlayerRunnable),

    /// Indicates that an asynchronous SWF metadata load has been completed.
    OnMetadata(ruffle_core::swf::HeaderExt),

    /// The user requested to pick and then open a file.
    BrowseAndOpen(Box<LaunchOptions>, OpenType),

    /// The user requested to open a movie.
    Open(ContentDescriptor, Box<LaunchOptions>),

    /// The user requested to close the current SWF.
    CloseFile,

    /// The user requested to enter full screen.
    EnterFullScreen,

    /// The user requested to exit full screen.
    ExitFullScreen,

    /// The user requested to exit Ruffle.
    ExitRequested,

    /// The user selected an item in the right-click context menu.
    ContextMenuItemClicked(usize),

    /// AQW build: the user changed one of GrimCodex's settings (right-click menu).
    GrimCodexSetting(crate::grimcodex::Setting),

    /// AQW build: something to tell the player in the game window (a new version, tips).
    GrimCodexNotice(crate::grimcodex::Notice),

    /// The movie wants to open a dialog.
    OpenDialog(DialogDescriptor),

    /// Ruffle core has a notification to handle.
    PlayerNotification(PlayerNotification),

    /// Export Ruffle Bundle from currently playing content and open save dialog.
    ExportBundle,

    /// AQW build: async in-game SWF translations arrived in cache; relayout pending EditTexts.
    TranslationUpdated,

    /// Grim integration: command received over the Named Pipe IPC channel.
    GrimIpc(crate::grim_ipc::GrimIpcCommand),

    /// Pure Rust host: open or focus a native OS pop-out tool window.
    #[cfg(feature = "codex-host")]
    CodexOpenWindow(crate::codex_host::CodexWindowSpec),

    /// Pure Rust host: close a native OS pop-out tool window.
    #[cfg(feature = "codex-host")]
    CodexCloseWindow(String),

    /// Pure Rust host: request redraw on the main game window.
    #[cfg(feature = "codex-host")]
    CodexRedrawMain,

    /// Pure Rust host: request redraw on a pop-out tool window.
    #[cfg(feature = "codex-host")]
    CodexRedrawChild(String),

    /// Pure Rust host: update the main window title.
    #[cfg(feature = "codex-host")]
    CodexSetTitle(String),
}
