# TellTale WaveSync v2.0.5

**Sync audio natively instead of using FFmpeg, improved track splitting, and tighter guards for odd clocks and short B-roll.**

Website: [www.telltale.video](https://www.telltale.video)  
Authored by **Mohamed Anis** (**TellTale FX**)

---

## What's new

### Sync Natively
On by default. VEGAS renders each clip's audio to a temporary WAV, and WaveSync matches from those files instead of decoding the media itself. This gives more reliable results. The temporary files are deleted when syncing finishes. Projects over 12 hours of audio use FFmpeg automatically, and you can turn Sync Natively off to use FFmpeg at any time.

### Improved track splitting
In Organize Tracks by Device, a row can now be split by folder, frame rate and resolution (for example 4K 25p and 1080p 60p), or audio format (PCM 2ch and AAC 2ch). The footer no longer wraps or clips.

### Tighter guards for odd clocks and short B-roll
- A device with a missing or unreliable clock no longer pulls unmatched clips into place through fallback timeline gaps.
- Short B-roll with camera timecode now needs a strong audio match before it can override the camera's timecode.
- A new project starts with Ignore camera clocks and Selected clips only turned off.

## Download

- [TellTale_WaveSync_Setup_v2.0.5.exe](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.5/TellTale_WaveSync_Setup_v2.0.5.exe)
- [TellTale_WaveSync_Setup_v2.0.5.msi](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.5/TellTale_WaveSync_Setup_v2.0.5.msi)
- [TellTale_WaveSync_v2.0.5_DLLs_and_Installer.zip](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.5/TellTale_WaveSync_v2.0.5_DLLs_and_Installer.zip)
- [SHA256SUMS.txt](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.5/SHA256SUMS.txt)

Project: https://github.com/mtanarrator/TellTale-Wavesync
