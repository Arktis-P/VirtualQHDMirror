# VirtualQHDMirror v0.23.0

**Languages:** **English** · [한국어](RELEASE_NOTES_v0.23.0.ko.md) · [日本語](RELEASE_NOTES_v0.23.0.ja.md)

Windows 11 x64 — improved mirroring recovery after Windows system prompts and screen capture.

## Changes

- **Automatic recovery:** recreates the D3D11 capture/presentation pipeline after transient failures; GDI fallback now retries temporary failures with backoff.
- **System prompts:** pauses Portal input on inactive/secure desktops and resumes on the normal desktop. Protected desktop content is not captured.
- **Screen capture:** temporarily returns cursor and selection input to Windows when using its capture overlay (including Win+Shift+S), then restores normal Portal operation. Ctrl+Alt+F10 provides a manual input handoff toggle for unsupported tools.
- **Development tooling:** reusable build/run scripts, centralized version configuration and a previous-version launcher replace version-specific root launchers.
- Retains v0.22 external virtual display setup, D3D11 + Portal, native drag bridging, GDI fallback and Start with Windows.

## Downloads

- `VirtualQHDMirror-v0.23.0-win-x64.zip`: portable, self-contained .NET 8 application.
- `VirtualQHDMirror-v0.23.0-win-x64.zip.sha256`: SHA-256 checksum.

Extract the ZIP and run `VirtualQHDMirror.exe`. Keep the Session and ElevatedHelper executables in the same folder. This initial v0.23.0 release is ZIP-only; no new Setup.exe installer is provided. The [v0.22.0 release](https://github.com/Arktis-P/VirtualQHDMirror/releases/tag/v0.22.0) remains available.

A compatible external virtual QHD driver is required and is not bundled or automatically installed. The unsigned application may trigger a Windows publisher warning. No Secure Boot, certificate trust or test-signing settings are changed.

## QA and limitations

The owner confirmed recovery after the system alert, lock/unlock and Ctrl+Alt+Del / Task Manager, direct screen capture on the mirrored display, and completion of the local release build. Broader Windows/driver and capture-tool compatibility, repeat/stress tests and release-package smoke testing have not been independently verified.

QHD (2560×1440) remains the supported source mode. 4K support is deferred. Display topology changes and all third-party capture overlays are not guaranteed to recover automatically.

[README](README.md) · [Previous release notes](RELEASE_NOTES_v0.22.md)
