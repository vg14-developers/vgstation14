# vgstation14 — Divergence Policy

This is the operational contract that keeps upstream merges cheap. Every
contributor and every agent follows it.

## The golden rule

> **Additive work goes in `_vg/`. Upstream files are not edited unless there
> is no additive alternative.**

## Additive zones

New content — every /vg/station13 feature port — lives in `_vg/`-prefixed
folders, touching zero upstream files:

- `Content.Shared/_vg/`, `Content.Server/_vg/`, `Content.Client/_vg/`
- `Resources/Prototypes/_vg/`, `Resources/Textures/_vg/`, `Resources/Audio/_vg/`
- C# namespaces: `Content.Shared._vg.*`, `Content.Server._vg.*`, etc.

Process docs under `docs/vg/` and `docs/superpowers/` are also additive zones,
as are the fork-only files `AGENTS.md`, `CLAUDE.md`, `.claude/`, and any
`.github/workflows/vg-*.yml`.

## Editing an upstream file

Some changes genuinely cannot be additive — branding files, the character
creation UI filter, GitHub-required workflows in fixed paths. When you have
to edit an upstream file:

1. Make the change as small and localized as possible.
2. Open the PR. The `vg: Divergence advisory` job will print which upstream
   files your PR touches; this is informational, not a gate.
3. When the PR merges, `.github/vg-divergence.lock` is regenerated
   automatically by the `vg: Refresh divergence lockfile` workflow. You do
   not edit the lockfile by hand.

The lockfile is the authoritative list of every upstream file the fork has
modified or deleted. It is the conflict surface the weekly upstream sync
will hit.

## Conflict tiers

Every issue and PR is one of:

- **`tier:additive`** — touches only additive zones. Parallelizes safely.
- **`tier:upstream-edit`** — touches a file already in the lockfile, or adds
  a new one. Serialized, maintainer-reviewed.

## Upstream sync

`upstream` = `space-wizards/space-station-14`. The `vg: Upstream sync`
workflow opens a merge PR weekly. On conflict it:

- Auto-takes 'ours' for paths listed in `Tools/_vg/sync-resolutions.txt`
  (fork branding, deleted-on-purpose workflows).
- For other conflicts: snapshots upstream's version under `.sync-conflicts/`
  and keeps 'ours' so the sync branch builds. The PR body lists each
  snapshotted file so a reviewer can integrate it manually.

If your edit to an upstream file should always win against upstream's
version on conflict, add the path to `Tools/_vg/sync-resolutions.txt` in the
same PR. Otherwise the sync will pause for human review on that file every
time upstream touches it — which is the right default for substantive code.

## Hard fork (trigger: TBD)

vgstation14 will eventually stop tracking upstream and take full creative
control. **The trigger is not yet defined** and will be decided by a vote of
active collaborators. When that happens, the divergence lockfile, the
advisory check, and the upstream-sync workflow are all retired — there is
no upstream to diverge from.
