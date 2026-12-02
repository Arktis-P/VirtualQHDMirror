# VirtualQHDMirror

**Languages:** **English** · [한국어](README.ko.md) · [日本語](README.ja.md)

VirtualQHDMirror makes a lower-resolution physical Windows display behave like an interactive view of a higher-resolution virtual desktop.

## v0.23.0 · [Release notes](RELEASE_NOTES_v0.23.0.md)

**Windows 11 x64** — portable ZIP and SHA-256 checksum via [GitHub Releases](https://github.com/Arktis-P/VirtualQHDMirror/releases). Extract the ZIP, keep all three EXEs together, and launch `VirtualQHDMirror.exe`. The package includes the .NET 8 runtime. The unsigned app may trigger a Windows publisher warning.

The initial v0.23.0 distribution is ZIP-only; the previous [v0.22.0 release](https://github.com/Arktis-P/VirtualQHDMirror/releases/tag/v0.22.0) retains its app-only installer and portable package.

## Quick start

1. Launch the app and check **Virtual Display Setup**.
2. If a virtual QHD display is missing, use **Get driver** to open the third-party [ge9/IddSampleDriver releases](https://github.com/ge9/IddSampleDriver/releases). Review the provider's installation, signing and security instructions.
3. Configure a compatible virtual display at 2560×1440.
4. Click **Recheck**, select the virtual source and physical destination, then **Start Mirror**. Stop mirroring before changing driver settings.

A separate compatible virtual QHD driver is required. VQM does not bundle or silently install drivers, add certificates, disable Secure Boot or enable test signing.

## Features

- QueryDisplayConfig-based physical/virtual display discovery, setup guidance and Recheck.
- D3D11 Desktop Duplication with destination VSync pacing; GDI fallback.
- Portal/native Windows input, logical cursor topology, cursor-clip recovery and drag bridging.
- Automatic capture/presentation recovery after temporary errors and Windows desktop transitions.
- Windows capture-overlay input handoff and automatic Portal restoration.
- Optional **Start with Windows** registration for the current user.

| Shortcut | Action |
| --- | --- |
| Win+Shift+S | Windows screen capture |
| Ctrl+Alt+F10 | Toggle manual capture input handoff (toggle back after use) |
| Ctrl+Alt+F9 | Cycle render mode |
| Ctrl+Alt+F12 | Stop mirroring |

## Build and run from source

Install the .NET 8 SDK on Windows. Run from the repository root:

```powershell
.\build.cmd
.\run.cmd
```

For the self-contained release package:

```powershell
.\build-release.cmd
.\run.cmd release
```

`build.cmd release` is equivalent to `build-release.cmd`. The v0.23.0 release output is `artifacts/release/v0.23.0/win-x64/`, with a ZIP and SHA-256 checksum beside it. Keep `VirtualQHDMirror.exe`, `VirtualQHDMirror.Session.exe`, and `VirtualQHDMirror.ElevatedHelper.exe` together.

`run-legacy.cmd` runs the previous stable package without rebuilding it. If missing, extract the previous release ZIP into `artifacts/release/v0.22/win-x64/`. Close the app and active session before switching versions. Run scripts never build automatically. Version settings are centralized in `scripts/versions.json`; explicitly rebuild when testing updated source. Build outputs in `artifacts/` are intentionally excluded from Git.

## Repository layout

```text
archive/           Frozen prototypes and historical launchers
docs/              Development, QA and driver documentation
driver/            Experimental driver source (not bundled)
scripts/           Shared build/run scripts and versions.json
src/               App, Core, DriverManager, ElevatedHelper, Session
build.cmd          Explicit QA or release build
build-release.cmd  Release build alias
run.cmd            Run an existing QA or release build
run-legacy.cmd     Run the previous stable package
```

## Limitations and documentation

QHD (2560×1440) remains the supported virtual source; one virtual source and one physical destination per session. 4K support is deferred. Some display topology changes or third-party capture overlays may require manual recovery. The VQM-owned IDD is unsigned research source, not a bundled driver. No hosted CI is used without explicit approval.

[Driver strategy](docs/DRIVER_RELEASE_STRATEGY.md) · [Previous release notes](RELEASE_NOTES_v0.22.md) · [Third-party notices](THIRD_PARTY_NOTICES.md)

[English release notes](RELEASE_NOTES_v0.23.0.md) · [한국어 출시노트](RELEASE_NOTES_v0.23.0.ko.md) · [日本語リリースノート](RELEASE_NOTES_v0.23.0.ja.md)
