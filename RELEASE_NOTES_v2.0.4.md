# TellTale WaveSync v2.0.4

**Publisher metadata on both DLLs and a security policy. No changes to sync behaviour.**

Website: [www.telltale.video](https://www.telltale.video)  
Authored by **Mohamed Anis** (**TellTale FX**)

---

## What changed

- **Publisher details on both DLLs.** `TellTale_Audiosync.dll` now reports **TellTale FX** as the company, **TellTale WaveSync** as the product, with a description and copyright, instead of repeating its own filename. `telltale_sync_core.dll` now carries a proper version resource at all; it previously had none.
- **Security policy.** [`SECURITY.md`](SECURITY.md) explains how to report a vulnerability privately and how to verify a download against `SHA256SUMS.txt`.

## Why this release exists

A user reported SecureAge flagging the v2.0.3 DLL (1 of 68 engines) and asked whether the files could be submitted to vendors and signed. The detection looks like a false positive, but the underlying gap is real: the binaries were unsigned and carried little or no publisher information, which is exactly what heuristics score badly.

This release adds the part I can fix without a certificate: a real publisher identity on both binaries and a policy that tells people how to verify what they downloaded. **Code signing is still in progress and is not claimed here.** When it is ready, that will be a separate release with signed installers.

## Compatibility

- No behaviour change. Same engine ABI, same settings, same sync results.
- 124 Rust tests pass; the C# build has no warnings.
- VEGAS Pro 2027 for the MSI; the EXE installer covers VEGAS Pro 19-22 and 2027.

## Download

- [TellTale_WaveSync_Setup_v2.0.4.exe](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.4/TellTale_WaveSync_Setup_v2.0.4.exe)
- [TellTale_WaveSync_Setup_v2.0.4.msi](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.4/TellTale_WaveSync_Setup_v2.0.4.msi)
- [TellTale_WaveSync_v2.0.4_DLLs_and_Installer.zip](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.4/TellTale_WaveSync_v2.0.4_DLLs_and_Installer.zip)
- [SHA256SUMS.txt](https://github.com/mtanarrator/TellTale-Wavesync/releases/download/v2.0.4/SHA256SUMS.txt)

Project: https://github.com/mtanarrator/TellTale-Wavesync
