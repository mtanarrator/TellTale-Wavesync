# TellTale WaveSync v2.0.6

**Improved UI, a built-in Feature Guide, a custom temp folder for Sync Natively, and cleaner handling of unaligned clips.**

Website: [www.telltale.video](https://www.telltale.video)  
Authored by **Mohamed Anis** (**TellTale FX**)

---

## What's new

### Improved UI
Engine & Clocks, Sync Options, Quick Presets and Advanced are now collapsible sections, each with a live summary pill such as **Global · Auto** or **Native · Video**. Sync Options starts expanded so the everyday controls stay one glance away. The header has been refreshed with the new **?** Feature Guide and **⚙** Settings buttons.

### Feature Guide
A new **?** button opens the WaveSync Feature Guide, a quick reference for every tool and toggle, including the recommended Organize then Sync workflow.

### Settings and custom temp folder
The new **⚙** button opens Settings. Choose where Sync Natively writes temporary WAV files (for example a fast scratch SSD), or leave it blank to use Windows `%TEMP%`. The same dialog lets you turn the disk-space warning back on. The chosen folder is shown in the Sync Natively confirmation prompt.

### Overlap protection is always on
Overlapping synced clips always go to extra Sync Lanes instead of crossfading. Unaligned clips that would collide with a synced take move to dedicated **Unaligned (Video)** and **Unaligned (Audio)** tracks, with linked A/V groups kept together.

The matching engine is unchanged from v2.0.5.

## Download

- [TellTale_WaveSync_Setup_v2.0.6.exe](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.6/TellTale_WaveSync_Setup_v2.0.6.exe)
- [TellTale_WaveSync_Setup_v2.0.6.msi](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.6/TellTale_WaveSync_Setup_v2.0.6.msi)
- [TellTale_WaveSync_v2.0.6_DLLs_and_Installer.zip](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.6/TellTale_WaveSync_v2.0.6_DLLs_and_Installer.zip)
- [SHA256SUMS.txt](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.6/SHA256SUMS.txt)

The v2.0.6 installers are not yet code-signed. Windows SmartScreen may show **Unknown publisher**.

## Optional: check your download

You do not need to do this to use WaveSync. It is here if you want to be sure the file you downloaded is the one I published.

Every file has a unique fingerprint (called SHA-256). If the fingerprint of your download matches the fingerprint in `SHA256SUMS.txt`, the file is intact and has not been changed.

1. Open the folder where you saved the installer, usually **Downloads**.
2. Right-click the folder and choose **Open in Terminal** (Windows 11) or **Open PowerShell window here** (Windows 10).
3. Paste this line and press Enter, replacing the file name if you downloaded the MSI instead:

```powershell
Get-FileHash .\TellTale_WaveSync_Setup_v2.0.6.exe -Algorithm SHA256
```

4. Compare the long code it prints with the matching line in `SHA256SUMS.txt`. It has to match exactly.
5. If it does not match, delete the file and download it again.

Project: https://github.com/mtanarrator/TellTale-Wavesync
