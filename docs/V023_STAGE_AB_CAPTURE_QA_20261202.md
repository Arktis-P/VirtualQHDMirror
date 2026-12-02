# v0.23.0 — A/B source checkpoint and local QA

Date: 2026-12-02. Status: **AB_SOURCE_READY_FOR_WINDOWS_QA**. P0 investigation complete; A and B source changes staged; C 4K and D release remain. No compile/build/publish, remote CI or installer run.

## B — capture input ownership
- Poll normal foreground window at 50ms max; additionally enumerate specific overlay classes at 200ms max. Recognize ScreenClippingHost, SnippingTool/ScreenSketch with known overlay class signatures. Visible, non-cloaked windows only; no broad editor/process-running match. These are heuristics, not a stable official detection contract.
- On detection, suspend Portal entry/update, backing guard, external drag bridge and continuous pointer presentation. Release only VQM-owned clip; if the actual pointer is on source, map to physical destination once with SetCursorPos. Do not move a pointer already on another physical screen. Do not inject clicks. A failed clip release retries at 250ms; capture remains yielded.
- Keep mirroring active; suppress VQM cursor composition in D3D11/GDI. A source image that already contains a cursor cannot be removed by this change.
- Restore normal Portal entry after overlay disappearance plus 350ms grace and button release. No forced return to virtual source; normal pointer movement re-enters. Protected desktop still follows A, not B.
- Manual fallback: Ctrl+Alt+F10 toggles Portal yield for unsupported capture tools; press again after capture. Automatic detection still takes priority while an overlay is active. Ctrl+Alt+F9/F12 unchanged.
- Existing A recovery remains in branch. UI development label updated to v0.23.0. No driver, QHD settings or published release changes.

## Explicit user-operated build/run
Close the old VQM setup and mirror session, then update the checkout:
```powershell
git fetch origin
git switch gpt/workspace
git pull --ff-only origin gpt/workspace
```
When integrated QA is authorized, double-click `build-v023.cmd` (or call it from a terminal); it uses a quick Debug solution build without ZIP/installer. After it succeeds, double-click `run-v023.cmd`. Run never initiates a build. If source has changed since the last build, explicitly rebuild before claiming runtime verification. Do not use old v0.22 binaries to validate v0.23.

For final packaging only: `build-v023.cmd release` reuses `scripts/build-release.ps1 -Version 0.23.0`; `run-v023.cmd release` starts that package. No installer or GitHub release is created by these wrappers.

## Integrated QA (defer until user-approved build)
1. A: reproduce original Windows alert; lock/unlock and UAC cancel; mirror stays active or resumes automatically. Verify native clicks, drag, cursor and exits.
2. B: from within the mirrored monitor press Win+Shift+S, drag a rectangle, complete, repeat and cancel with Esc. Try Print Screen if bound, and Snipping Tool New. No laptop-screen detour. Repeat 10 times; include adjacent physical display and crossing a boundary. Editor alone should not yield.
3. If auto detection misses, test Ctrl+Alt+F10 before opening the overlay; repeat to restore. Report which tool and how it was opened. Automatic detection remains the acceptance target, not manual-only.
4. Repeat A/B with VQM_RENDER_BACKEND=gdi, then clear that environment variable. Check cursor duplication, click/wheel/drag, Ctrl+Alt+F12 and input clip cleanup.
5. Save %LOCALAPPDATA%\VirtualQHDMirror\logs\native-session.log before restarting; search CaptureRecovery, CaptureInput, CursorDiag.

## Verification and holds
Source anchor/static contract review only; no C# compiler, Windows runtime, hardware QA, or launcher execution. Actual Windows capture window class/host, detection reliability, cursor position after SetCursorPos, overlay z-order and return timing remain unverified. Some third-party tools or newer Windows builds may not match the signatures; manual yield is only a fallback. No broad capture hooks or new third-party dependencies. Existing A limitations (display topology change, retained last frame on suspension) remain. Next: C source work for 4K then user-authorized consolidated build/QA, unless user requests an A/B QA checkpoint first.

API references: https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-snipping-tool ; https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getforegroundwindow ; https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getwindowthreadprocessid . Process/class signatures require local verification.

## Follow-up QA feedback
Owner reports Win+L and Ctrl+Alt+Del → Task Manager return worked; UAC prompt not yet tested. Direct capture from mirrored display still failed on initial B build. See `docs/V023_CAPTURE_AND_LAUNCHER_FOLLOWUP_20261202.md`; previous version-specific commands above are historical, use generic wrappers.
