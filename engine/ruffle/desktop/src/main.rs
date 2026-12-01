#![windows_subsystem = "windows"]

fn main() -> anyhow::Result<()> {
    grimcodex_engine::run_standalone()
}
