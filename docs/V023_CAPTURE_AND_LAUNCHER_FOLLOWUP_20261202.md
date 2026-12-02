# v0.23.0 follow-up: capture and generic launchers

## Owner QA
- Win+L unlock and Ctrl+Alt+Del -> Task Manager: reported working. UAC not yet tested.
- Direct capture on mirror: reported failing. Exact overlay signature/clip failure not yet confirmed.

## Capture changes
- Observe Win+Shift+S and plain PrintScreen without blocking/replaying keys, post a UI-thread message to pre-yield before overlay discovery. No key history or unrelated input recorded. Three-second bounded grace; if known overlay is discovered its visibility controls lifetime instead. Plain PrintScreen may be clipboard-only depending on Windows settings.
- Retain process/class recognition and add a monitor-covering captionless popup/nonactivating surface heuristic restricted to capture processes. Log foreground candidate during shortcut grace. Verify actual cursor moved into physical destination before clearing Portal state; retry at bounded intervals. Manual Ctrl+Alt+F10 remains a diagnostic/fallback.
- A remains unchanged except clearing stale shortcut grace on desktop suspension. No protected desktop capture or keyboard interception. Exact Windows overlay signature and success of actual input handoff remain unverified.

## UAC reproduction
While VQM runs, open a **non-admin** PowerShell (on any physical display), run:
```powershell
Start-Process -FilePath cmd.exe -Verb RunAs
```
On the User Account Control prompt ("Do you want to allow this app to make changes to your device?"), select No; no installation/change is needed. If no prompt appears, use non-admin shell and inspect UAC configuration without disabling protection. Confirm mirror returns and cursor clicks work; repeat on mirrored display. See https://learn.microsoft.com/powershell/module/microsoft.powershell.management/start-process .

## User-operated commands
- `build.cmd`: explicit QA Debug build; no package. `run.cmd`: existing QA build only.
- `build.cmd release`: explicit current version ZIP build; `run.cmd release`: run matching package. `build-release.cmd` remains compatibility alias.
- `run-legacy.cmd`: previous stable package at artifacts/release/v0.22/win-x64; no build and no current Debug sidecar preference. If missing, extract v0.22 ZIP from v0.22.0 release into that folder. Existing artifacts untouched. Close old setup and session before switching.
- `scripts/versions.json`: update developmentVersion, legacyVersion, legacyReleaseTag at a verified release transition; retain previous package. No new per-version launchers. QA build stamp checks version, not whether every source edit is reflected; rebuild explicitly when testing new source.
- Prior version-bound wrappers and v0.22 release/installer scripts are archived, not runnable in archive; existing historical docs may refer to original locations. Driver QA scripts and installer template retained for later work. No package or installer published.

## Retest
After explicitly choosing to build once, run build.cmd then run.cmd. From mirror use Win+Shift+S, drag and cancel/confirm. If fails: Ctrl+Alt+F10 before opening capture, test, toggle back. Report whether manual works, whether cursor visible, whether drag fails, whether selection result is wrong. Preserve native-session.log before restart; CaptureInput shortcut/overlay/yield/verified messages and CursorDiag reveal the stage. Recheck UAC and existing two passed cases. No build or local Windows verification performed remotely. C 4K still pending.

## First closeout (owner QA, 2026-12-02)
- System alert/UAC and direct screenshot: owner confirmed working. Earlier Win+L and Ctrl+Alt+Del results remain PASS. A/B first functional checkpoint accepted by owner.
- Release build initially blocked by PowerShell parser error in build-release.ps1: the version regex anchor was corrupted and the remaining publish script duplicated. Restored the original single publish body and version-config validation; added parse-only guard before explicit release build. No change to accepted C# code.
- Status: V023_AB_OWNER_QA_PASS / RELEASE_BUILD_RETRY_PENDING. C (4K) deferred to a later checkpoint per owner decision; not part of this initial v0.23.0 closeout. No 4K support claim. Keep gpt/workspace until local release build succeeds; no tag, release publish or main merge yet.
- Source verification: one Publish-VqmExecutable function, one Compress-Archive command, original release body identical after newline normalization, complete version regex. PowerShell AST execution and build not run remotely (no PowerShell/Windows toolchain). User can rerun build-release.cmd after pulling.

## Release handoff (2026-12-02)
- Owner reports successful local release build after the parser fix and authorizes main integration and initial v0.23.0 release.
- A/B accepted; 4K deferred. Distribution is portable ZIP plus checksum only; no v0.23.0 installer was built. v0.22.0 remains the previous stable fallback.
- Status: **V023_OWNER_QA_AND_BUILD_REPORTED_PASS / READY_FOR_LOCAL_RELEASE_UPLOAD**. Local release assets are not accessible to the remote agent; independent artifact validation and release publication are pending.
- Docs-only changes after the accepted build: release notes and README in English, Korean and Japanese. No rebuild needed for these source documentation edits.
- After main integration, upload the existing local ZIP and SHA-256 using GitHub Releases or gh CLI. Verify the checksum and target the merged main commit. Do not force-add artifacts or publish an empty release.

## Final A/B closure — 2026-12-02
- **V0230_RELEASE_PUBLISHED / AB_CLOSED**. Owner accepted A (system alert recovery) and B (screen capture input), reported local release build success, and requested closure.
- GitHub release v0.23.0 verified public, non-draft, non-prerelease, and latest: https://github.com/Arktis-P/VirtualQHDMirror/releases/tag/v0.23.0
- Published 2026-12-02 13:36:43 KST; tag points to merged main commit `fdbd738ad88289f9269566aa2728f45af63a58c3` (PR #2).
- Uploaded assets: `VirtualQHDMirror-v0.23.0-win-x64.zip` (162023069 bytes), `VirtualQHDMirror-v0.23.0-win-x64.zip.sha256` (104 bytes). GitHub reports ZIP SHA-256 digest `fa93ed3927b5b25e8834489f12ce797c352d618ebfdf3df60e1c99a4403245ee`. Asset metadata verified; binary contents, checksum-file contents and independent package execution not verified remotely.
- No installer for this version; retain v0.22.0 rollback package. No tag movement, rebuild, or release asset change.
- Next checkpoint: **v0.23.1 / C — 4K mirroring, NOT_STARTED**. Start only on owner instruction, fast-forward existing gpt/workspace from latest main, then change development version to 0.23.1 and legacy package version/tag to 0.23.0/v0.23.0. Preserve QHD baseline; begin with driver mode discovery, 4K 30/60Hz feasibility, scaling/input and performance QA per existing plan. No intermediate builds or hosted CI.
