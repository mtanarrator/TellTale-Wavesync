fn main() {
    #[cfg(target_os = "windows")]
    {
        let mut res = winres::WindowsResource::new();
        res.set("CompanyName", "TellTale FX");
        res.set("ProductName", "TellTale WaveSync");
        res.set("FileDescription", "WaveSync native sync engine");
        res.set("OriginalFilename", "telltale_sync_core.dll");
        res.set("InternalName", "telltale_sync_core");
        res.set("LegalCopyright", "Copyright (c) 2026 TellTale FX (Apache-2.0)");
        if let Err(err) = res.compile() {
            panic!("Failed to compile Windows VERSIONINFO resource: {err}");
        }
    }
}
