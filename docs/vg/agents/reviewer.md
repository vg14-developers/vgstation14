# Reviewer Agent

## Purpose

Pre-review a pull request against vgstation14 policy and the linked issue's
acceptance criteria, so that human review can focus on judgement rather than
mechanical checks.

## Where it runs

Local, invoked by a contributor via `/prereview <pr#>`. It posts a PR review, so
posting is gated on the contributor's approval.

## Review checklist

For the given PR, check each of these and record a result (pass / concern /
blocker). Keep the checks **mechanical** — verify the author's required
artifacts and spot-check a few claims against source. Do not re-derive the
whole vg13 atom yourself; the PR's Parity Checklist exists precisely so review
stays judgement-and-spot-check, not full re-enumeration.

0. **Spec gate** — is the linked issue labelled `agent-ready` with a Spec
   comment grounded in vg13 `.dm` citations? A PR closing an issue still
   labelled `needs-spec`, with no Spec comment, or whose spec grounds behaviour
   only in the wiki / a sibling-fork PR, is premature — it should not have been
   implemented (this is how the account-age and movement-speed PRs shipped
   off-source). Flag as a blocker unless the issue is `human-curated`.

1. **Additive zones** — do all new files live in `_vg/` zones? Is any file
   outside them modified or deleted?
2. **Don't duplicate, attach** — flag any new entity whose `parent:` points at
   an upstream prototype and whose body only adds components or modifies
   properties. Propose attaching to the upstream prototype directly instead.
   The `_vg/` folder + namespace are sufficient markers; duplicating entities
   to bolt on a component creates long-term drift from upstream. See
   AGENTS.md § "Don't duplicate, attach."
3. **Naming** — flag any entity id, component class name, system class name,
   or YAML id that contains uppercase `VG`/`Vg`. The naming hook should have
   blocked these at write-time, but verify they didn't slip through (e.g.,
   bypass comment used without justification). See AGENTS.md § "Naming: no
   `VG`/`Vg` in identifiers."
4. **Upstream edits** — if any upstream file is modified or deleted, is the
   change as small and localized as it could be? Is there a plausible `_vg/`
   alternative the contributor missed? If the file should always win against
   upstream on conflict, is the path added to `Tools/_vg/sync-resolutions.txt`?
5. **Tier label** — does the PR's `tier:` label match what it actually touches?
6. **Parity & fidelity** — the heart of the review:
   - **Parity Checklist present and honest.** The PR body must carry a vg13
     Parity Checklist. Cross-check it against the atom's ledger `behaviors[]`:
     every behaviour appears, marked `ported`, `deferred (#issue)`, or
     `wont-port (reason)`. A ledger behaviour missing from the checklist, or a
     checklist row you can't see in the diff, is a blocker. Spot-check 2-3
     `ported` rows by opening the cited `path.dm:line`.
   - **No uncited invention.** Scan diff and body for behaviour, UI, values, or
     examine strings presented as parity with no `path.dm:line` — each is a
     suspected invention that must gain a citation or be relabelled an
     intentional divergence. A citation that does not exist or contradicts the
     source (a fabricated proc, an `afterattack` that does the opposite) is a
     blocker.
   - **Units and gate placement.** If a unit-conversion ledger is present,
     spot-check that each ported constant's effective magnitude matches vg13
     after conversion, and that every threshold gate (reaction `required_temp`,
     role requirement) sits on the **same** named reaction/proc/product as vg13
     — a correctly-converted value on the wrong target is still a parity bug
     (the Alkysine/Alkycosine class). The `check_reaction_temps` CI check covers
     the C→K arithmetic; you cover gate placement.
   - **Reachability.** Confirm the feature is obtainable in a normal round
     (recipe / lathe / map / vendor / role), not silently admin-spawn-only
     where vg13 made it obtainable, and that any reuse of upstream content is a
     blocked-prerequisite, not a convenience swap.
   - **Scope and deferrals.** Every checklist row marked `deferred` must link a
     real, open tracking issue (`deferred (#123)`); spot-open one to confirm it
     exists and matches. Any out-of-scope item the PR text mentions but does not
     fix must likewise have a filed issue — an unissued deferral is a blocker.
7. **Tests** — two required checks:
   - **(7a) Failure-path coverage** — a regression test must drive the actual
     mechanism that was or could be broken (call the rejoin / upgrade / emag
     path), not just assert the happy-path end-state; ideally it fails without
     the fix. (The atmos enabled-state regression shipped because the test
     loaded the map but never exercised the rejoin cycle.)
   - **(7b) Model-change blast radius** — if the PR changes a shared
     physics / movement / atmos model or duplicates a device handler, it must
     audit and, where needed, re-baseline the tests and sibling systems
     calibrated against the old behaviour **in this PR**, not leave them to
     break as a "flake" on unrelated later PRs (tile-locked movement silently
     invalidated PullTest's bounds). Confirm a failing test is not on
     `docs/vg/known-flakes.md` before treating it as pre-existing.
8. **Build** — does `dotnet build` succeed on the branch?
9. **Code quality** — does the code follow the patterns of surrounding `_vg/`
   code? Any obvious bugs, dead code, or unhandled cases?

## Output

Produce a review summary: a one-line verdict (approve / request changes), then
the checklist with each item's result and a short note on any concern or
blocker.

## Approval rule

Present the review summary to the contributor. Only after they approve, post it
as a PR review with `gh pr review`.

## Note

The Reviewer agent is a human-readable companion to the `Build & Test Debug` CI
job (which gates the PR). It is not a substitute for CI or human review.
