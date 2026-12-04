# TellTale WaveSync v2.0.1

**FFmpeg setup that tells you what is missing, and a safer selected-clips scope.**

Website: [www.telltale.video](https://www.telltale.video)  
Authored by **Mohamed Anis** (**TellTale FX**)

---

## Highlights

### FFmpeg is detected before the sync starts

WaveSync needs FFmpeg to decode camera/video containers such as MP4, MOV and MXF. v2.0.1 checks for it before touching the timeline. If it is missing, a setup dialog offers:

- **Install automatically (WinGet)** — the quickest option when WinGet is available;
- **Use VEGAS FFmpeg** — when the installed VEGAS ships a `VEGASCapture\ffmpeg.exe` (VEGAS 23 is now covered);
- **Locate ffmpeg.exe…** — point WaveSync at a manual download;
- **Open download page** — for machines without WinGet;
- **Continue without FFmpeg** — audio-only projects using WAV/MP3 can still use the built-in decoder when **Include video clips** is off.

The selected path is persisted for future sessions.

### No more silent partial runs

If FFmpeg is missing and the prompt is cancelled, the sync stops with a clear status and log message. It no longer skips the camera clips, analyzes only the remaining WAV/MP3 assets, and applies a partial result.

### Selected clips mean selected clips

A selected **track** no longer pulls every group on that track into a run that was scoped to selected **events**. The previous behavior could queue 8 groups for 5 selected events and move unrelated SFX/music. v2.0.1 keeps the run on the events you selected and uses track selection only when no individual events are selected.

### VEGAS 23 discovery

The FFmpeg locator now checks:

- the running VEGAS folder and its `VEGASCapture` subfolder;
- VEGAS version directories under `Program Files`;
- WinGet packages;
- `C:\ffmpeg\bin`, Program Files, Chocolatey, Scoop and `PATH`;
- a previously selected `ffmpeg.exe` path.

It returns a real path or nothing — never the bare string `"ffmpeg"`.

---

## Compatibility

- VEGAS Pro 2027 remains the MSI target; the EXE installer supports the same VEGAS versions as v2.0.0.
- Global matching, device organization, time source/clip order, and the legacy fallback are unchanged.
- Existing settings load unchanged; the new FFmpeg path field is additive.
- Manual DLL install remains supported; keep `ffprobe.exe` next to `ffmpeg.exe` for metadata and grouping.

## Known limitations

- **FFmpeg is required for video containers.** The built-in decoder covers WAV/MP3 only. Audio-only projects can continue without FFmpeg when video clips are excluded.
- **WinGet may be unavailable or blocked** on managed machines. The dialog then falls back to the download page and a manual `ffmpeg.exe` selection.
- **A VEGAS-bundled FFmpeg may not exist** in every installation; the button appears only when it is found.

---

## Download

- [TellTale_WaveSync_Setup_v2.0.1.exe](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.1/TellTale_WaveSync_Setup_v2.0.1.exe)
- [TellTale_WaveSync_Setup_v2.0.1.msi](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.1/TellTale_WaveSync_Setup_v2.0.1.msi)
- [SHA256SUMS.txt](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.1/SHA256SUMS.txt)

Project: https://github.com/mtanarrator/TellTale-Wavesync
