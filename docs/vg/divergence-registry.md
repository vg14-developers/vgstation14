# vgstation14 — Divergence Registry

Every upstream file vgstation14 has intentionally **modified** or **deleted**.
This is the fork's conflict surface — when an upstream sync conflicts, it
conflicts here. Keep it accurate: the `VG: Divergence check` CI job requires
this file to be updated in any PR that changes an upstream file.

New fork-specific files (additive — `.claude/*`, `AGENTS.md`, `CLAUDE.md`,
`docs/vg/*`, `Tools/_VG/*`, `.github/workflows/vg-*.yml`,
`.github/ISSUE_TEMPLATE/03_dev_task.yml`) do not create conflict surface and
are not required here.

## Modified files

| File | Change | Reason |
|------|--------|--------|
| `README.md` | Rebranded for vgstation14; adds an AI-generated contributions section | Project identity; fork-specific AI contribution policy |
| `CONTRIBUTING.md` | Rebranded; links to divergence policy | Project identity |
| `SECURITY.md` | Rebranded contact info | Project identity |
| `.github/workflows/no-submodule-update.yml` | Skips `automated/upstream-sync*` branches | Upstream sync PRs must bump the RobustToolbox submodule |
| `.gitignore` | Ignores `/docs/superpowers/` | Agentic-development specs and plans are local design artifacts, not committed |
| `.github/PULL_REQUEST_TEMPLATE.md` | Replaced with the vgstation13 PR template | Project workflow; GitHub fixes this path, no `_VG/` alternative |
| `.github/ISSUE_TEMPLATE/config.yml` | Dropped the "Request a Feature" contact link | Project workflow; GitHub fixes this path, no `_VG/` alternative |
| `.github/workflows/build-test-debug.yml` | Adds `paths-ignore` (`docs/**`, `**.md`) to the `push` and `pull_request` triggers | Skip full CI builds for docs-only changes; GitHub fixes this path, no `_VG/` alternative |
| `.github/workflows/build-map-renderer.yml` | Adds `paths-ignore` (`docs/**`, `**.md`) to the `push` and `pull_request` triggers | Skip full CI builds for docs-only changes; GitHub fixes this path, no `_VG/` alternative |
| `.github/workflows/yaml-linter.yml` | Adds `paths-ignore` (`docs/**`, `**.md`) to the `push` and `pull_request` triggers | Skip full CI builds for docs-only changes; GitHub fixes this path, no `_VG/` alternative |
| `Content.Shared/CCVar/CCVars.Shuttle.cs` | `EmergencyShuttleAutoCallTime` default changed from 90 to 0 | /vg/ does not auto-call the emergency shuttle |
| `Content.Shared/CCVar/CCVars.Vote.cs` | `VoteRestartEnabled` and `VotePresetEnabled` defaults changed from true to false | /vg/ disables player-initiated midround votes |
| `Content.Shared/CCVar/CCVars.Movement.cs` | `MovementCrawling` default changed from true to false | /vg/ soft-crit mobs cannot crawl |
| `Resources/Prototypes/Entities/Mobs/base.yml` | Removed `ActionCritLastWords` from `MobStateActions` Critical block | /vg/ soft-crit mobs cannot send last words |
| `Resources/Prototypes/GameRules/events.yml` | Removed `AnomalySpawn` from `BasicCalmEventsTable`; deleted `AnomalySpawn` prototype entity | /vg/ does not run midround anomalies |
| `Resources/Maps/relic.yml` | Removed roundstart reagent puddles; reduced trash spawner density on station floors | /vg/ stations start clean |
| `Resources/Maps/exo.yml` | Removed roundstart reagent puddles; reduced trash spawner density on station floors | /vg/ stations start clean |
| `Resources/Maps/snowball.yml` | Removed roundstart reagent puddles; reduced trash spawner density on station floors | /vg/ stations start clean |
| `Resources/Maps/serpentcrest.yml` | Removed roundstart reagent puddles; reduced trash spawner density on station floors | /vg/ stations start clean |
| `Resources/Maps/bagel.yml` | Reduced trash spawner density on station floors | /vg/ stations start clean |
| `Resources/Maps/box.yml` | Removed roundstart reagent puddles; reduced trash spawner density on station floors | /vg/ stations start clean |
| `Resources/Maps/fland.yml` | Removed roundstart reagent puddles; reduced trash spawner density on station floors | /vg/ stations start clean |
| `Resources/Maps/marathon.yml` | Reduced trash spawner density on station floors | /vg/ stations start clean |
| `Resources/Maps/elkridge.yml` | Reduced trash spawner density on station floors | /vg/ stations start clean |
| `Resources/Maps/packed.yml` | Reduced trash spawner density on station floors | /vg/ stations start clean |
| `Resources/Maps/saltern.yml` | Reduced trash spawner density on station floors | /vg/ stations start clean |
| `Resources/Maps/oasis.yml` | Reduced trash spawner density on station floors | /vg/ stations start clean |

## Deleted files

| File | Reason |
|------|--------|
| `.github/workflows/publish.yml` | Deploys to Space Wizards infrastructure; unused by the fork |
| `.github/workflows/publish-testing.yml` | Deploys to Space Wizards infrastructure; active daily cron |
| `.github/workflows/build-docfx.yml` | Builds the Space Wizards docs site |
| `.github/workflows/benchmarks.yml` | Runs benchmarks on Space Wizards infrastructure (SSH, their secrets); active daily cron |
| `.github/workflows/labeler-untriaged.yml` | Applies the non-curated `S: Untriaged` label; fails on every PR (read-only token + missing label) |
| `.github/workflows/labeler-needsreview.yml` | Applies the non-curated `S: Needs Review` label; fails on every PR |
| `.github/workflows/labeler-size.yml` | Applies non-curated `size/*` labels; fails on every PR |
| `.github/workflows/labeler-conflict.yml` | Applies the non-curated `S: Merge Conflict` label; fails on any conflicted PR |
| `.github/workflows/labeler-stable.yml` | Labels PRs to a `stable` branch the fork does not use |
| `.github/workflows/labeler-staging.yml` | Labels PRs to a `staging` branch the fork does not use |
| `.github/workflows/labeler-review.yml` | Hard-guarded to `space-wizards/space-station-14`; inert on the fork |
| `CODE_OF_CONDUCT.md` | Needs a full rewrite; TBD completion |
