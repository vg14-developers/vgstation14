# vgstation14 — Agent & Contributor Guide

vgstation14 is a fork of [Space Station 14](https://github.com/space-wizards/space-station-14)
(C# / RobustToolbox), maintained by the /vg/station13 community.

Read this before making any change. The full rules are in `docs/vg/`.

## Golden rule

**Additive work goes in `_VG/`. Never edit upstream files unless there is no
additive alternative.**

- New features → new files under `_VG/` folders (`Content.Shared/_VG/`,
  `Resources/Prototypes/_VG/`, etc.). C# namespaces: `Content.Shared._VG.*`.
- Editing or deleting an existing upstream file is allowed but discouraged.
  The `VG: Divergence advisory` CI job prints which upstream files your PR
  touches; it does not gate the PR. `.github/vg-divergence.lock` is
  regenerated automatically post-merge — you never edit it by hand.
- If your edit to an upstream file should always win against upstream on
  conflict (fork branding, deleted workflows), add the path to
  `Tools/_VG/sync-resolutions.txt` in the same PR.
- See `docs/vg/divergence-policy.md` for the full contract and
  `docs/vg/design-pillars.md` for why.

## Porting from vgstation13

vgstation14 brings content over from [vgstation13](https://github.com/vgstation-coders/vgstation13),
the /vg/station13 community's original BYOND/SS13 codebase. When porting a
feature:

- Use the [vgstation13 wiki](https://ss13.moe/wiki/index.php/Main_Page) as the
  style and content guide — it documents how features look, behave, and are
  balanced.
- vgstation13 is BYOND/DM; SS14 is C#/ECS. Port the *concept and design* and
  re-implement it as new files in a `_VG/` zone — never translate code
  line-for-line.
- Cite the relevant wiki page (or repo source) in the issue's "vg13 reference"
  field.
- Two earlier /vg/ SS14 attempts are dormant but useful as prior art:
  [vgstation-coders/vgstation14](https://github.com/vgstation-coders/vgstation14)
  (WizDen-based, oldest) and
  [vgstation-coders/vgstation13.5](https://github.com/vgstation-coders/vgstation13.5)
  (Einstein Engines-based). When their issues or PRs cover the same feature,
  cite them in a "prior art" body section.

## Build & test

Requires the .NET 10 SDK (`10.0.100`).

```bash
python RUN_THIS.py                                   # first-time setup
dotnet build                                         # build (CI: --configuration DebugOpt)
dotnet test Content.Tests/Content.Tests.csproj
dotnet test Content.IntegrationTests/Content.IntegrationTests.csproj
dotnet run --project Content.Server                  # run a local server
dotnet run --project Content.Client                  # run a local client
```

## Pull requests

- Branch from `master`; never open a PR from your `master` branch.
- Open PRs against `vg14-developers/vgstation14` **only** — never against the
  upstream `space-wizards/space-station-14`. Always pass `--repo
  vg14-developers/vgstation14` to `gh pr create`; without it the GitHub CLI
  defaults to the upstream parent repo.
- One PR = one issue-sized change.
- Label the PR `tier:additive` or `tier:upstream-edit`.
- Edit PRs and issues with the REST API (`gh api`) — `gh pr edit` and
  `gh issue edit` fail against this repo because `gh` calls the deprecated
  Projects-classic GraphQL API.
- CI (`Build & Test Debug`) must pass. `VG: Divergence advisory` is
  informational, not a gate.
- `PreToolUse` hooks in `.claude/settings.json` enforce the rules above for
  agents: they block `gh pr create` when it targets the wrong repo, and block
  the broken `gh pr edit` / `gh issue edit` commands.

## Agentic development

vgstation14 uses agentic development. Contributions follow this guide and the
divergence policy regardless of how they were produced.
