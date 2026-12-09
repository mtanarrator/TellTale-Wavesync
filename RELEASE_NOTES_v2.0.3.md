# TellTale WaveSync v2.0.3

**Hold a track in place, inspect your cameras' clocks, keep logs after closing VEGAS, and get better sync on music-heavy long-form projects.**

Website: [www.telltale.video](https://www.telltale.video)  
Authored by **Mohamed Anis** (**TellTale FX**)

---

## Highlights

### Hold a reference track in place (Global Matching)
The **MASTER ANCHOR** selector now works in Global Matching as well as legacy mode:
- Leave it on **Auto (recommended)** and every track can move.
- Pick a track - for example an external recorder - and its clips stay put while the other tracks move to match it.
- If matching would push a clip before `0:00`, WaveSync leaves it where it is and explains why, instead of moving the locked track.

### Inspect Clocks…
A read-only **Inspect Clocks…** button sits next to **Organize Tracks by Device…**. It lists each camera or recorder with its clip count, where its time came from (recorded date, timecode, file modified, or none), its first and last timestamp, span, and which device started recording first. Copy the summary in one click.

### Logs that survive closing VEGAS
Every sync now saves a log automatically. Click **Open Logs** next to the Activity Log to find it. Logs roll daily, stop at 2 MB per file, and are deleted after a week. They record versions, counts, options and results - never your audio or file contents.

### Better sync on music-heavy long-form projects
- **Repeats are checked, not trusted.** WaveSync now compares the three most likely alignments and prefers the one with the strongest shared audio. When two are too close to call, it leaves the clips alone instead of guessing.
- **Real audio outweighs camera timestamps**, which are only accurate to the second.
- **Recorder filenames** like `260815_0810S34` are no longer mistaken for a clock time.

### Simpler panel
Organize and Inspect at the top, the everyday choices together, and the occasional tools folded into **Advanced**. "Force audio-only placement (DST)" is now **"Ignore camera clocks"**.

### Organize Tracks by Device
Shows total runtime per device, can optionally remove empty original tracks (off by default), can start each device at 0:00, and opens in front of VEGAS instead of behind it.

### Grouped Sync Lanes
When a camera's video and its audio are linked, they now move together into a matching Sync Lane instead of being split.

---

## Compatibility

- VEGAS Pro 2027 remains the MSI target; the EXE installer supports VEGAS Pro 19-22 and 2027.
- Existing settings load unchanged.
- Selected clips only still means exactly the clips you selected (5 selected events → 5 events).

## Download

- [TellTale_WaveSync_Setup_v2.0.3.exe](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.3/TellTale_WaveSync_Setup_v2.0.3.exe)
- [TellTale_WaveSync_Setup_v2.0.3.msi](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.3/TellTale_WaveSync_Setup_v2.0.3.msi)
- [TellTale_WaveSync_v2.0.3_DLLs_and_Installer.zip](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.3/TellTale_WaveSync_v2.0.3_DLLs_and_Installer.zip)
- [SHA256SUMS.txt](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.3/SHA256SUMS.txt)

Project: https://github.com/mtanarrator/TellTale-Wavesync
