//! AQW build: lightweight live death-screen state shared between `ruffle_core`
//! and the desktop `egui` overlay (`death_overlay.rs`).
//!
//! Zero heap allocations, zero locks, zero caches: just two atomics updated directly
//! from the live stage UI tree once per frame (independent of replay/bitmap caching).

use std::sync::atomic::{AtomicBool, AtomicU8, Ordering};

static ACTIVE: AtomicBool = AtomicBool::new(false);
static SECONDS: AtomicU8 = AtomicU8::new(10);

#[inline]
pub fn set_state(state: Option<u8>) {
    match state {
        Some(secs) => {
            SECONDS.store(secs, Ordering::Relaxed);
            ACTIVE.store(true, Ordering::Release);
        }
        None => {
            ACTIVE.store(false, Ordering::Release);
        }
    }
}

#[inline]
pub fn is_active() -> bool {
    ACTIVE.load(Ordering::Acquire)
}

#[inline]
pub fn last_seconds() -> u8 {
    SECONDS.load(Ordering::Relaxed)
}

#[inline]
pub fn snapshot() -> Option<u8> {
    if ACTIVE.load(Ordering::Acquire) {
        Some(SECONDS.load(Ordering::Relaxed))
    } else {
        None
    }
}
