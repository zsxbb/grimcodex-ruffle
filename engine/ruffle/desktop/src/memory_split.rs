//! AQW build: Windows heap inspection (for perf diagnostics) and heap compaction /
//! working-set trimming (for "Clean RAM", Super Lag Killer, and Memory Limit).

/// Committed bytes of the process's Windows heaps, and how many heaps there are.
#[cfg(windows)]
fn windows_heaps() -> Option<(u64, usize)> {
    use windows_sys::Win32::System::Memory::{GetProcessHeaps, HEAP_SUMMARY, HeapSummary};
    let mut heaps = [std::ptr::null_mut(); 256];
    // SAFETY: the buffer's length is passed; a summary reads a heap's own totals under the
    // heap's lock.
    unsafe {
        let found = GetProcessHeaps(heaps.len() as u32, heaps.as_mut_ptr()) as usize;
        if found == 0 || found > heaps.len() {
            return None;
        }
        let mut committed = 0u64;
        for &heap in &heaps[..found] {
            let mut summary: HEAP_SUMMARY = std::mem::zeroed();
            summary.cb = std::mem::size_of::<HEAP_SUMMARY>() as u32;
            if HeapSummary(heap, 0, &mut summary) != 0 {
                committed += summary.cbCommitted as u64;
            }
        }
        Some((committed, found))
    }
}

#[cfg(not(windows))]
fn windows_heaps() -> Option<(u64, usize)> {
    None
}

/// The memory line's part about Windows heaps (for diagnostic perf logs).
pub fn report() -> String {
    const MB: u64 = 1 << 20;
    if let Some((committed, heaps)) = windows_heaps() {
        format!("windows heaps: {} MB committed in {heaps}", committed / MB)
    } else {
        "windows heaps: unavailable".to_string()
    }
}

/// Compacts all Windows process heaps so freed pages can be coalesced and returned to the OS.
/// When `trim_working_set` is true (manual Clean RAM, entering Super Lag Killer, or periodic
/// background trim while minimized), also trims the process working set.
/// Returns the number of heaps inspected.
#[cfg(windows)]
pub fn compact_heaps(trim_working_set: bool) -> usize {
    use windows_sys::Win32::System::Memory::{GetProcessHeaps, HeapCompact};

    #[link(name = "kernel32")]
    unsafe extern "system" {
        fn GetCurrentProcess() -> *mut std::ffi::c_void;
        fn SetProcessWorkingSetSize(
            h_process: *mut std::ffi::c_void,
            dw_minimum_working_set_size: usize,
            dw_maximum_working_set_size: usize,
        ) -> i32;
    }

    let mut heaps = [std::ptr::null_mut(); 256];
    let compacted = unsafe {
        let found = GetProcessHeaps(heaps.len() as u32, heaps.as_mut_ptr()) as usize;
        let count = found.min(heaps.len());
        for &heap in &heaps[..count] {
            if !heap.is_null() {
                HeapCompact(heap, 0);
            }
        }
        count
    };

    if trim_working_set {
        // SAFETY: Passing usize::MAX (-1) for both min and max asks Windows to trim
        // unused pages from the current process working set.
        unsafe {
            SetProcessWorkingSetSize(GetCurrentProcess(), usize::MAX, usize::MAX);
        }
    }

    compacted
}

#[cfg(not(windows))]
pub fn compact_heaps(_trim_working_set: bool) -> usize {
    0
}

#[cfg(test)]
mod tests {
    #[test]
    fn report_and_compact_work() {
        let text = super::report();
        assert!(!text.is_empty());
        #[cfg(windows)]
        assert!(super::compact_heaps(false) > 0);
    }
}
