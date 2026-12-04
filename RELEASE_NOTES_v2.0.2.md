# TellTale WaveSync v2.0.2

**Selected clips stay selected, and grouped camera units stay on their own tracks.**

Website: [www.telltale.video](https://www.telltale.video)  
Authored by **Mohamed Anis** (**TellTale FX**)

---

## Highlights

### Selected clips now mean selected events

A selected **track** no longer marks every event on that track as selected. In v2.0.1, five selected events on a selected track could expand to 22 groups and move camera clips the editor never selected. v2.0.2 uses event selection first; track selection only applies when no individual events are selected.

The whole-master-track fallback was also removed, so a pinned master cannot pull its entire track into a selected-clips run.

### No cross-track grouped moves

Grouped A/V lane relocation is disabled again until the VEGAS host behavior is fully validated. Overlapping grouped camera units stay on their source tracks; crossfade protection reports that it left them in place instead of relocating a video onto another track's lane.

This addresses the report where one camera video ended up on a wrong audio track.

### FFmpeg setup remains

The v2.0.1 FFmpeg preflight is unchanged: WaveSync detects FFmpeg before syncing and offers WinGet installation, VEGAS-bundled FFmpeg, a manual `ffmpeg.exe`, or the download page.

---

## Compatibility

- VEGAS Pro 2027 remains the MSI target; the EXE installer supports the same VEGAS versions as v2.0.1.
- Global matching, device organization, time source/clip order, and the legacy fallback are unchanged.
- Existing settings load unchanged.
- Grouped A/V clips that overlap are **not** split onto new lanes. Use manual lanes or **Preserve timeline order** if you need a different layout.

## Known limitations

- **Grouped A/V lane splitting is off.** It will return only after host validation.
- **Selected-only scope is strict.** Track selection is a fallback only when no events are selected; selecting a track plus unrelated events will run only those events.
- **FFmpeg is required for video containers.** Audio-only projects can continue without it when video clips are excluded.

---

## Download

- [TellTale_WaveSync_Setup_v2.0.2.exe](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.2/TellTale_WaveSync_Setup_v2.0.2.exe)
- [TellTale_WaveSync_Setup_v2.0.2.msi](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.2/TellTale_WaveSync_Setup_v2.0.2.msi)
- [SHA256SUMS.txt](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.2/SHA256SUMS.txt)

Project: https://github.com/mtanarrator/TellTale-Wavesync
