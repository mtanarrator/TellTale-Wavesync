# TellTale WaveSync v2.0.5

**Sync against the audio VEGAS actually plays, split devices by frame rate or format, and tighter guards for odd clocks and short B-roll.**

Website: [www.telltale.video](https://www.telltale.video)  
Authored by **Mohamed Anis** (**TellTale FX**)

---

## What's new

### Sync Natively
A new **Sync Natively** switch, on by default, sends each clip's audio through VEGAS Pro before matching. WaveSync then works from the same audio VEGAS plays, which gives more reliable sync results in general. It also avoids small offsets on files with unusual encoder delay (some OBS, AV1 and AAC recordings). Before it starts, it shows how much temporary disk space it needs; tick **Don't show this again** to skip that prompt. Temporary WAV files live in the Windows temp folder and are deleted as soon as the sync finishes. Projects with more than 12 hours of total audio switch to FFmpeg on their own, and FFmpeg remains available as an option at any time: turn Sync Natively off if you prefer speed.

### Organize Tracks by Device: split by format
A device row can now be split by **folder**, **FPS / Res** (for example 4K 25p and 1080p 60p), or **audio format** (PCM 2ch and AAC 2ch). Handy when a camera shot in more than one mode or a recorder has mixed channels. The dialog footer no longer wraps or clips.

### Safer clocks and B-roll
- A device with a missing or unreliable clock no longer pulls unmatched clips into place through fallback timeline gaps.
- Short B-roll with camera timecode now needs a strong audio match before it can override the camera's timecode chain.
- Opening a new project switches **Ignore camera clocks** and **Selected clips only** back off, so an old project's setting cannot surprise you.

### Also in this build
- Publisher details on both DLLs and `SECURITY.md`, first shipped in 2.0.4.

## Compatibility

- 125 Rust tests pass; the C# build has 0 warnings and 0 errors.
- VEGAS Pro 2027 for the MSI; the EXE installer covers VEGAS Pro 19-22 and 2027.
- Existing settings load unchanged. Sync Natively starts on.

## Download

- [TellTale_WaveSync_Setup_v2.0.5.exe](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.5/TellTale_WaveSync_Setup_v2.0.5.exe)
- [TellTale_WaveSync_Setup_v2.0.5.msi](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.5/TellTale_WaveSync_Setup_v2.0.5.msi)
- [TellTale_WaveSync_v2.0.5_DLLs_and_Installer.zip](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.5/TellTale_WaveSync_v2.0.5_DLLs_and_Installer.zip)
- [SHA256SUMS.txt](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.5/SHA256SUMS.txt)

Project: https://github.com/mtanarrator/TellTale-Wavesync
