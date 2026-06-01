# vgstation14 — Agent & Contributor Guide

vgstation14 is a fork of [Space Station 14](https://github.com/space-wizards/space-station-14)
(C# / RobustToolbox), maintained by the /vg/station13 community.

Read this before making any change. The full rules are in `docs/vg/`.

## Golden rule

**Additive work goes in `_vg/`. Never edit upstream files unless there is no
additive alternative.**

- New features → new files under `_vg/` folders (`Content.Shared/_vg/`,
  `Resources/Prototypes/_vg/`, etc.). C# namespaces: `Content.Shared._vg.*`.
- Editing or deleting an existing upstream file is allowed but discouraged.
  Label such a PR `tier:upstream-edit` so the conflict surface stays visible.
- If your edit to an upstream file should always win against upstream on
  conflict (fork branding, deleted workflows), add the path to
  `Tools/_vg/sync-resolutions.txt` in the same PR.
- See `docs/vg/divergence-policy.md` for the full contract and
  `docs/vg/design-pillars.md` for why.

### Don't duplicate, attach

To add behavior to an existing upstream entity, attach components to the
upstream prototype directly. Do not create a parent-pointing variant
(`*Vg : parent FooBase`) whose only purpose is to add components. Upstream
rebase conflicts on a modified prototype are acceptable; entity duplication
that drifts from upstream is not.

This is a judgment call, not hook-enforced. The Spec agent must justify any
proposed new entity; the Reviewer agent flags duplication patterns.

### Naming: no `VG`/`Vg` in identifiers

Entity IDs, component/system class names, prefab IDs, and YAML ids SHOULD
NOT carry a vg-style prefix or suffix at all — the `_vg/` folder and
`Content.*._vg.*` namespace are the sole markers of vg-divergent content. If
a disambiguating prefix is genuinely unavoidable (e.g., to distinguish from
an upstream sibling type with the same conceptual name), use lowercase `vg`.
Uppercase `VG` or `Vg` in any identifier is forbidden under all
circumstances.

**The fork marker is always lowercase `vg`, never capitalized.** This holds
everywhere fork-authored content uses it: the folder is `_vg/` (never `_VG/`),
the namespace is `Content.*._vg.*` (never `._VG.`), divergence comment markers
are `// vg:` / `# vg:` (never `// VG:`), and CI job names read `vg: …`. There
is no exception for the marker itself — `_VG`, `VG`, and `Vg` must not appear
in any file we author.

This applies only to *our* markers. Pre-existing upstream tokens that happen
to contain the letters `VG` — e.g. `VGRoid` (procedural asteroid), the `'VG'`
station-name map prefix, or `/VG/`-community sprite attributions — are not
fork markers; leave them exactly as upstream has them.

Enforced by `Tools/_vg/hooks/no_vg_identifiers.py` (PreToolUse on
Write/Edit under `_vg/` subtrees for `.cs`/`.yml`/`.yaml`): it rejects any new
identifier containing `VG`/`Vg`, including a reintroduced uppercase `_VG`
marker. Bypass with a same-line `# allow-vg: <reason>` or
`// allow-vg: <reason>` comment.

## Porting from vgstation13

vgstation14 brings content over from [vgstation13](https://github.com/vgstation-coders/vgstation13),
the /vg/station13 community's original BYOND/SS13 codebase. When porting a
feature:

- Use the [vgstation13 wiki](https://ss13.moe/wiki/index.php/Main_Page) as the
  style and content guide — it documents how features look, behave, and are
  balanced.
- vgstation13 is BYOND/DM; SS14 is C#/ECS. Port the *concept and design* and
  re-implement it as new files in a `_vg/` zone — never translate code
  line-for-line.
- Cite the relevant wiki page (or repo source) in the issue's "vg13 reference"
  field.
- Two earlier /vg/ SS14 attempts are dormant but useful as prior art:
  [vgstation-coders/vgstation14](https://github.com/vgstation-coders/vgstation14)
  (WizDen-based, oldest) and
  [vgstation-coders/vgstation13.5](https://github.com/vgstation-coders/vgstation13.5)
  (Einstein Engines-based). When their issues or PRs cover the same feature,
  cite them in a "prior art" body section.

### Port the whole feature, invent nothing

Faithful parity is the project's purpose, and it fails in two opposite
directions — both of which the merged PRs hit repeatedly:

- **Under-porting** — reproducing the headline behaviour and silently dropping
  the rest of the atom (a sleeper's whole upgrade-tier system, an IV drip's
  species gate and dismantle, most of a maintenance pill's reagent table).
- **Over-porting** — adding UI, mechanics, values, or flavour vg13 never had,
  sometimes narrated as parity with a fabricated citation (a non-existent
  `/powered/pump` subtype, a hole-punch attributed to an `afterattack` that
  does the opposite).

The rules that hold the line:

- **Source precedence.** vg13 `.dm` is the sole authority for behaviour and
  values. The ss13.moe wiki and the dormant /vg/ SS14 forks (WizDen, 13.5)
  inform visual style and prior-art approach only; when they disagree with the
  `.dm`, the `.dm` wins. A behaviour you cannot find in `.dm` is not parity.
- **Cite every parity claim.** Every behaviour, value, and UI element a PR
  presents as parity carries the `path.dm:line` it came from; uncited behaviour
  is treated as invention and must be dropped or relabelled an intentional
  divergence.
- **Convert units.** vg13 numbers are in BYOND units (Celsius temperatures, a
  2-second machine tick, decisecond delays); copying a raw number without
  converting silently changes behaviour, and a gate must land on the *same*
  reaction/proc vg13 gates (the live Alkysine/Alkycosine inversion is exactly
  this).
- **Reachability over admin-spawn.** A port a player cannot obtain in a normal
  round (no recipe/lathe/map spawn where vg13 had one) is a descope, not done.
- **The vg13 Parity Checklist** — one row per ledger behaviour, each
  `ported` / `deferred (#issue)` / `wont-port (reason)` — is a required PR-body
  artifact. The `require_parity_checklist` hook enforces its presence on
  `gh pr create`, and `Tools/_vg/check_reaction_temps.py` checks
  reaction-temperature conversions in CI.
- **Confirm scope; file issues for the rest.** What a PR will and won't port is
  confirmed with the maintainer before the PR opens, not assumed. Every
  out-of-scope item — a `deferred` ledger behaviour, an adjacent bug the work
  surfaced — gets its own tracking issue, cited in the checklist as
  `deferred (#123)`. A deferral with no issue is a silent gap; the hook rejects
  a checklist whose `deferred` row cites no issue.

The full mechanics live in `docs/vg/agents/work-item.md` (§ Porting fidelity,
§ Required PR-body artifacts), `docs/vg/agents/spec.md` (§ Source precedence),
`docs/vg/agents/parity.md` (walk depth + the `complete` bar), and
`docs/vg/agents/reviewer.md` (review checklist).

### Parity issues require vg13 source citations

Every issue filed under the `parity` or `needs-spec` label must include a
`## vg13 Source` heading citing at least one `path.dm:<line>` location
pulled from MCP tools (`find_proc`, `find_var`, `get_type`). This prevents
agents from hallucinating features that don't exist in vg13.

Standard block format:

```
## vg13 Source
- vg13_sha: <from snapshot_info>
- procs:
  - code/modules/chemistry/foo.dm:142 (proc/chem_react)
- types:
  - /obj/item/weapon/chempatch (code/modules/.../patch.dm:23)
```

Checked by `Tools/_vg/hooks/require_vg13_source.py` (PreToolUse on
`gh issue create`). This is a guardrail against accidental hallucinated
issues, not a hard security boundary — labels added after creation via
`gh api .../labels` are not intercepted. Bypass for genuinely
human-curated issues: add `--label human-curated`.

The hook only guards issue *creation*. The same grounding applies all the way
down: any concrete vg13-derived value a Spec or PR depends on (thresholds,
timings, role lists, message strings) must carry the `path.dm:line` it came
from, pulled live from the ss13 MCP — never recalled from memory or inferred.
Invented constants (e.g. role account-age thresholds) are exactly the class of
bug this prevents.

## No dev-process meta-comments in code

Comments must describe the code, not the workflow that produced it. A comment
that only makes sense to someone reading the PR that introduced it becomes
noise the moment that PR is merged and forgotten. Strip the workflow reference
and keep the behavioural description.

Forbidden in `.cs`/`.yml`/`.yaml`/`.xaml` source — issue/PR numbers, phases,
Claude/AI-session notes, and PR-review feedback:

```csharp
// BAD — dev-process meta, delete the reference
/// Regression guard for issue #110 — jobs gate by account age.
// See issue #105 and WizDen vgstation14 PR #3.
// TODO: finish in #142
// phase 2 of the power rollout
// Generated by Claude; addressed reviewer feedback in this PR.
```

```csharp
// GOOD — describes the code itself
/// Regression guard: jobs gate by account age.
// movement — retuned from upstream (2.5 / 4.5) to /vg/station13 baseline.
```

Provenance is explicitly allowed and encouraged — it documents the code's
design source (see "Porting from vgstation13" above), not the workflow:

```csharp
// OK — vg13 provenance / divergence markers, keep these
/// Mirrors vg13 <c>/obj/item/weapon/reagent_containers/blood/proc/process</c>.
/// vg13 parity: code/game/machinery/Sleeper.dm.
// vg: per-packet capacity cap (vg13 chem_master caps at 5u/packet).
```

Plain engineering TODOs (`// TODO: cache total moles`) are fine; only a TODO
that *also* carries a dev-process reference is blocked. Issue/PR links belong in
the PR description (`Closes #143`) and the commit message — never the source.

Enforced by `Tools/_vg/hooks/no_dev_meta_comments.py` (PreToolUse on
Write/Edit/MultiEdit for `.cs`/`.yml`/`.yaml`/`.xaml`). Bypass with a same-line
`// allow-meta: <reason>` or `# allow-meta: <reason>` comment.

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

Iterating on a failing test is the main time sink — keep the loop cheap:

- Build once, then re-run only the affected test without rebuilding:
  `dotnet test <project>.csproj --no-build --filter FullyQualifiedName~<Test>`.
  Run the full suite once, right before you finalize.
- Integration tests boot the whole game and are slow; never loop the entire
  suite to check a one-line change.
- On a long or hard change, commit WIP to your branch after each green step so
  a session that runs out of context can resume from where it left off.

## Pull requests

- Branch from `master`; never open a PR from your `master` branch.
- Open PRs against `vg14-developers/vgstation14` **only** — never against the
  upstream `space-wizards/space-station-14`. Always pass `--repo
  vg14-developers/vgstation14` to `gh pr create`; without it the GitHub CLI
  defaults to the upstream parent repo.
- All other `gh` calls have the same trap: from a fork checkout `gh issue
  list`, `gh pr list`, `gh release ...`, `gh api repos/...`, etc. resolve to
  the upstream parent unless you pass `--repo vg14-developers/vgstation14`
  (or embed the fork in the API path). Never run a `gh` command without it.
- Never `git push upstream` or `git pull upstream`. The `upstream` remote
  points at space-wizards; read-only `git fetch upstream` is fine.
- One PR = one issue-sized change.
- Label the PR `tier:additive` or `tier:upstream-edit`.
- Edit PRs and issues with the REST API (`gh api`) — `gh pr edit` and
  `gh issue edit` fail against this repo because `gh` calls the deprecated
  Projects-classic GraphQL API.
- Read PRs and issues with `--json` too: bare `gh issue view` / `gh pr view`
  hit the same deprecated `projectCards` field and print a `GraphQL: Projects
  (classic) is being deprecated` error. Pass explicit fields instead, e.g.
  `gh issue view <n> --repo vg14-developers/vgstation14 --json
  number,title,body,labels,state`. (`gh pr checks` is unaffected.) This is a
  GitHub-side sunset artifact, not a repo setting you can switch off.
- CI (`Build & Test Debug`) must pass.
- `PreToolUse` hooks in `.claude/settings.json` enforce the rules above for
  agents: they block any `gh` command (or explicit URL/path) that would
  touch the upstream `space-wizards/space-station-14` repo and any
  `git push` / `git pull` against the `upstream` remote
  (`Tools/_vg/hooks/forbid_upstream_repo.py`); block the broken
  `gh pr edit` / `gh issue edit` commands; block new uppercase `VG`/`Vg`
  identifiers in `_vg/` content; block dev-process meta-comments in
  `.cs`/`.yml`/`.yaml`/`.xaml` source (`no_dev_meta_comments.py`, see
  "No dev-process meta-comments in code" above); check parity/`needs-spec`
  issues for a vg13 source citation at `gh issue create` time
  (`require_vg13_source.py`); and require a `## vg13 Parity Checklist` in a
  feature PR body at `gh pr create` time (`require_parity_checklist.py`; bypass
  a non-feature PR with `--label documentation` — the live repo label — or one
  of `chore` / `docs` / `infra` / `ci` / `meta` / `human-curated` /
  `no-parity-checklist`). A `vg: Reaction temps` CI job runs
  `Tools/_vg/check_reaction_temps.py` to verify that every `minTemp`/`maxTemp`
  in `_vg/` reaction prototypes carries a `# <C> C` annotation whose Kelvin
  value equals `round(C + 273.15)`. Parity-file ownership (above) is
  convention, not hook-gated.

## Parity files ownership

The parity ledger and coverage view are owned end-to-end by `/parity` and
`/pm`. They are not managed by CI, and feature PRs are not expected to
keep them current — touch them only via those agents.

- `docs/vg/parity/ledger.yml` is writable by `/parity` (adds new rows) and
  `/pm` (curates `notes`, `wont_port`, and `sub_issue` fields). Other
  agents must treat it as read-only.
- `docs/vg/parity/COVERAGE.md` is regenerated from the ledger by
  `Tools/_vg/parity_charts.py`. `/parity` and `/pm` run it as part of
  their normal workflow.

These are conventions, not hook-enforced — the slash commands are the
gate, and any incorrect write is caught at PR review.

## Agentic development

vgstation14 uses agentic development. Contributions follow this guide and the
divergence policy regardless of how they were produced.
