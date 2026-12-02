# Archived development launchers

These folders contain the version-specific development launchers that previously lived in the repository root.

They are preserved for historical comparison and rollback diagnosis only.

| Folder | Former root launcher |
| --- | --- |
| `v0.20/` | `run-v020.*` |
| `v0.21.0/` | `run-v021.*` |
| `v0.21.1/` | `run-v0211.*` |
| `v0.21.2/` | `run-v0212.*` |

The archived PowerShell launchers were written assuming they lived in the repository root. They are intentionally preserved as historical source rather than maintained as the active execution path.

v0.22 and v0.23.0 launch/build wrappers are archived below as historical source. Version-bound v0.22 installer/release scripts are retained under `v0.22/scripts/`; their root-relative assumptions are historical, not runnable from this location. Driver diagnostics/planner scripts remain active. Use generic root `build.cmd`, `run.cmd`, `run-legacy.cmd` and `scripts/versions.json` instead. Existing binaries/artifacts are not deleted.
