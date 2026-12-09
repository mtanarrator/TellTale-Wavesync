# Security Policy

## Reporting a Vulnerability

If you discover a security issue in TellTale WaveSync, please report it responsibly rather than opening a public issue:

- **GitHub Private Vulnerability Reporting:** [Report a vulnerability](https://github.com/mtanarrator/TellTale-Wavesync/security/advisories/new)
- **Website / Contact:** [www.telltale.video](https://www.telltale.video)

Please include the WaveSync version, VEGAS Pro version, and steps to reproduce. I aim to acknowledge reports within 72 hours.

---

## Antivirus & Windows SmartScreen False Positives

TellTale WaveSync is **100% open-source (Apache 2.0)** and runs completely offline — it does not collect telemetry, upload audio, or phone home.

Because the current Windows installers and DLLs are not yet code-signed, Windows SmartScreen or heuristic antivirus scanners may occasionally display an **"Unknown publisher"** warning or a generic false positive.

### How to verify your download
1. Download only from the official [GitHub Releases](https://github.com/mtanarrator/TellTale-Wavesync/releases) page.
2. Verify the file's SHA-256 hash against [`SHA256SUMS.txt`](SHA256SUMS.txt) included with each release:
   ```powershell
   Get-FileHash .\TellTale_WaveSync_Setup_v2.0.4.exe -Algorithm SHA256
   ```
3. You can also inspect or build both binaries (`telltale_sync_core.dll` and `TellTale_Audiosync.dll`) directly from this repository.

If your antivirus flags a clean release binary, please let me know so I can submit a false-positive dispute to the vendor (for Microsoft Defender, developers and users can submit samples at [Microsoft Security Intelligence](https://www.microsoft.com/en-us/wdsi/filesubmission)).
