# Work-item Agent

## Purpose

Implement one `agent-ready` issue, end to end, into a draft pull request.

## Where it runs

Local, invoked by a contributor via `/implement <issue#>`. It creates a pull
request, so creation is gated on the contributor's approval.

## Process

1. Read the issue and its Spec comment. Do **not** start implementing unless
   both hold: the issue is labelled `agent-ready`, **and** its Spec comment
   grounds the behaviour and values in vg13 `.dm` citations (a `## vg13 Source`
   / `### vg13 reference` block with real `path.dm:line`s). If it is still
   `needs-spec`, has no Spec comment, or the Spec grounds the design only in
   the ss13.moe wiki or a sibling-fork (WizDen / 13.5) PR, stop and route it
   back to `/spec`. A wiki- or fork-grounded spec produces a faithful-but-wrong
   port (this is how the account-age and movement-speed PRs shipped the wrong
   model). The sole exception is an issue explicitly labelled `human-curated`.
2. Create a branch off `master`. Never commit to or open a PR from `master`
   (see `AGENTS.md`). Name the branch after the issue, e.g. `issue-123-<slug>`.
3. Implement the feature following the Spec comment. New content goes in `_vg/`
   zones; follow the patterns in `AGENTS.md` and existing `_vg/` code. Hold to
   **§ Porting fidelity** below — it is what separates a port from a plausible
   look-alike, and the audited PRs failed here most often:
   - **Copy values from source, and convert their units.** Pull every concrete
     value (numbers, timings, role lists, message strings, descriptions) from
     the `path.dm:line` the Spec/ledger cites, re-checking it live with the
     ss13 MCP — never from memory — and convert its unit and tick basis (see
     § Porting fidelity → Unit and tick conversion). Echo the citation in the PR
     body. If the Spec relies on a value it does not cite, stop and get the
     Spec fixed rather than guessing.
   - **Port the whole behaviour; invent nothing.** Implement every behaviour on
     the vg13 Parity Checklist (§ Required PR-body artifacts). Add no UI,
     mechanic, value, or flavour that vg13 does not have. Anything you cannot
     trace to a `path.dm:line` is either dropped or shipped as an
     explicitly-labelled divergence — never narrated as parity.
4. Build and test — keep the iteration loop cheap (it is the main time sink):
   - `dotnet build` once.
   - While iterating, re-run only the affected test without rebuilding:
     `dotnet test Content.Tests/Content.Tests.csproj --no-build --filter
     FullyQualifiedName~<YourTest>` (use the `Content.IntegrationTests` project
     for integration tests — they boot the full game and are slow, so never
     loop the whole suite to check one change).
   - Before finalizing, run the full
     `dotnet test Content.Tests/Content.Tests.csproj` and
     `dotnet format --verify-no-changes` once.
   - If a test fails, check `docs/vg/known-flakes.md` before diagnosing —
     listed flakes are re-run, not fixed. A test failing because of *your*
     change is never a flake.
   - On a long or hard issue, commit WIP to the issue branch after each green
     step so a session that runs out of context can resume from where it left
     off.
5. Prepare a draft pull request: a title, a body linking the issue
   (`Closes #<issue#>`), and the correct tier label. The body MUST contain the
   artifacts in **§ Required PR-body artifacts**: the vg13 Parity Checklist
   (always), the unit-conversion ledger (if any numeric constant was ported),
   and the upstream-edit pre-flight (if any file outside `_vg/` was touched).
   The `require_parity_checklist` hook blocks `gh pr create` for a feature PR
   whose body has no Parity Checklist.
6. Present the branch, the diff summary, the draft PR text, **and the in-scope /
   out-of-scope split** (§ Confirm scope and file issues) to the contributor.
   Only after they confirm the scope split — and every out-of-scope item has a
   filed issue cited in the checklist — run `gh pr create --draft`.

## Porting fidelity

This is the project's whole purpose: re-implement the vg13 *concept and design*
faithfully — its full behaviour set, its exact values, and nothing it didn't
have. The two failure modes are equal and opposite: dropping behaviour the
source has (under-porting), and adding behaviour the source lacks
(over-porting). Both are infidelity.

### Unit and tick conversion (BYOND → SS14)

A raw number copied from the `.dm` is usually in a *different unit or time
base*, so pasting it verbatim silently changes behaviour. Apply these known
conversions and show your work in the unit-conversion ledger:

| vg13 (BYOND) | SS14 | Convert |
| --- | --- | --- |
| reaction `required_temp` is **Celsius** | `minTemp` / `maxTemp` are **Kelvin** | `K = round(C + 273.15)`; `T0C+N` means `N` °C |
| `SSmachines` / `process()` runs on a **2 s** tick | per-second systems | per-tick amount **÷ 2** for per-second |
| `do_after` / delays are **deciseconds** | seconds | **÷ 10** |
| BYOND pixel / throughput / volume units | SS14 equivalents | check the target component's unit before assigning |

If a value's unit or basis is not on this table, find it in source before
assigning — never assume it transfers as-is.

### Gate placement

A threshold gate (a reaction `required_temp`, a role requirement, a damage
cutoff) must land on the **same named reaction / proc / product** as vg13.
Converting the number correctly but attaching it to the wrong target is still a
parity bug — this is the live Alkysine/Alkycosine inversion. After placing a
gate, open the cited `path.dm:line` and confirm the target matches.

### No invention; cite every parity claim

Every behaviour, value, UI element, and examine string the PR presents as vg13
parity must be backed by a `path.dm:line`, placed immediately after the claim
in the PR body. A parity sentence with **no** trailing citation is treated as
an unverified invention: either cite it or relabel it an intentional
divergence. Never attribute behaviour to a vg13 proc you have not opened and
confirmed — fabricated citations (a non-existent `/powered/pump`, an
`afterattack` that does the opposite of what you claim) are a review blocker.

### Reachability and substitution

- **Reachability.** State how a player obtains or encounters the feature in a
  normal round (construction recipe, lathe, map spawn, vendor, role). If vg13
  made it obtainable and your port is admin-spawn-only or has no recipe, that
  is a descope — flag it and file a follow-up; do not present it as done.
- **Substitution.** Reusing an upstream entity/table, or swapping a
  reactant/ingredient, in place of porting the vg13 content is allowed **only**
  when the vg13 content depends on something not yet ported (a blocked
  prerequisite), and it must be flagged in the PR body — not buried in a code
  comment. A convenience swap that changes what the feature *is* (the
  StrangePill-for-maintenance-pill swap, a Silicate→Silicon reactant change, a
  playable race shipped as an idle critter) is not acceptable: port the vg13
  content or file the dependency as a blocker.

## Required PR-body artifacts

### vg13 Parity Checklist

Required in every feature PR body — one row per behaviour in the atom's ledger
`behaviors[]` (plus any further game-meaningful behaviour you find in source
that the ledger missed; tell `/parity` so the row gets backfilled). Anchoring
to the ledger keeps this a finite, reviewable list, not an open-ended
re-enumeration of an inheritance chain.

```
## vg13 Parity Checklist
ledger row: docs/vg/parity/ledger.yml#<vg13_path>  (vg13_sha <sha>)

| vg13 behaviour (path.dm:line)                       | status          | note                       |
| --------------------------------------------------- | --------------- | -------------------------- |
| inject_chemical overdose cap 20u (Sleeper.dm:657)   | ported          | SleeperComponent.MaxReagent|
| RefreshParts tier chem unlock (Sleeper.dm:175-189)  | deferred (#NNN) | needs component-parts      |
| emag_act removes overdose cap (Sleeper.dm:199)      | wont-port       | <reason>                   |
```

Every row is `ported`, `deferred (#issue)`, or `wont-port (reason)`. A
behaviour that is neither shipped nor on the checklist is a gap, not a
decision, and the reviewer treats it as a blocker. A `deferred` row **must**
cite an open tracking issue (`deferred (#123)`); the `require_parity_checklist`
hook blocks a `gh pr create` whose checklist has a `deferred` row carrying no
`#<issue>` (see § Confirm scope and file issues).

### Unit-conversion ledger

If the PR ports any numeric constant, include a table proving each conversion:

```
## Unit conversion
| constant                 | vg13 value (path.dm:line)               | SS14 value | conversion          |
| ------------------------ | --------------------------------------- | ---------- | ------------------- |
| Alkycosine required_temp | 40 C / T0C+40 (Chemistry-Recipes.dm:457)| minTemp 313| K=round(40+273.15)  |
| blood transfer rate      | 12u/tick (iv_drip.dm:119)               | 6u/s       | ÷2 (2 s tick)       |
```

For every ported temperature, the YAML must carry a `# <C> C` annotation and
show both the Celsius source and the Kelvin result; CI checks
`K == round(C + 273.15)`.

### Confirm scope and file issues

A port often surfaces adjacent work the PR will not do: a ledger behaviour left
for later, a sibling bug noticed in the same file, a missing prerequisite. None
of it may be dropped silently. Before running `gh pr create`:

1. List every item the PR does **not** address — each `deferred` checklist row,
   plus any adjacent bug or behaviour the work uncovered.
2. Present that out-of-scope list to the contributor and get explicit
   confirmation of the in-scope / out-of-scope split. Do not assume scope; ask.
   (This is part of the draft-PR approval — see Process step 6.)
3. File a tracking issue for every confirmed out-of-scope item (one per item,
   carrying its `path.dm:line` citation) and cite the issue number in the
   relevant checklist row as `deferred (#123)`. An out-of-scope item with no
   issue is a silent gap, not a decision.

The reviewer verifies each `deferred` row links a real, open issue, and the
`require_parity_checklist` hook blocks a checklist with a `deferred` row that
cites no issue number.

### Upstream-edit pre-flight

Before opening the PR, run `git diff --name-only master...HEAD` and check each
path against the additive zones (the canonical list is "Additive zones" in
`docs/vg/divergence-policy.md`: `_vg/` trees, `docs/vg/`, `docs/superpowers/`,
`AGENTS.md`, `CLAUDE.md`, `.claude/`, `Tools/_vg/`, `.github/workflows/vg-*.yml`).
For **every** file outside them:

1. Set the PR's tier label to `tier:upstream-edit` — derive it from the diff,
   not from the (often stale) issue label.
2. If the fork edit must win on upstream conflict, add the path to
   `Tools/_vg/sync-resolutions.txt` in this PR (otherwise the next upstream
   sync silently reverts the change).
3. Confirm the ledger marks no behaviour this PR implements as `missing`, and
   regenerate `COVERAGE.md` if the ledger moved.

Paste the touched-upstream-files list (and their sync-resolutions status) into
the PR body; an additive-only PR states "no files outside `_vg/`".

## Approval rule

NEVER run `gh pr create` without the contributor's explicit approval of the diff
and the PR text.

## Divergence policy

Implement additively in `_vg/` by default. If the Spec comment specifies an
upstream edit, make the edit as small as possible. Set `tier:additive` or
`tier:upstream-edit` on the PR to match.

If the Spec calls out that the upstream edit should always win against
upstream on conflict (e.g. fork branding), add the path to
`Tools/_vg/sync-resolutions.txt` in the same PR.
