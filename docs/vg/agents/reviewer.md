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
blocker):

1. **Additive zones** — do all new files live in `_VG/` zones? Is any file
   outside them modified or deleted?
2. **Don't duplicate, attach** — flag any new entity whose `parent:` points at
   an upstream prototype and whose body only adds components or modifies
   properties. Propose attaching to the upstream prototype directly instead.
   The `_VG/` folder + namespace are sufficient markers; duplicating entities
   to bolt on a component creates long-term drift from upstream. See
   AGENTS.md § "Don't duplicate, attach."
3. **Naming** — flag any entity id, component class name, system class name,
   or YAML id that contains uppercase `VG`/`Vg`. The naming hook should have
   blocked these at write-time, but verify they didn't slip through (e.g.,
   bypass comment used without justification). See AGENTS.md § "Naming: no
   `VG`/`Vg` in identifiers."
4. **Upstream edits** — if any upstream file is modified or deleted, is the
   change as small and localized as it could be? Is there a plausible `_VG/`
   alternative the contributor missed? If the file should always win against
   upstream on conflict, is the path added to `Tools/_VG/sync-resolutions.txt`?
5. **Tier label** — does the PR's `tier:` label match what it actually touches?
6. **Acceptance criteria** — is every checkable condition from the linked issue
   (and its Spec comment) satisfied?
7. **Tests** — are there tests for the new behaviour, and do they exercise it
   meaningfully?
8. **Build** — does `dotnet build` succeed on the branch?
9. **Code quality** — does the code follow the patterns of surrounding `_VG/`
   code? Any obvious bugs, dead code, or unhandled cases?

## Output

Produce a review summary: a one-line verdict (approve / request changes), then
the checklist with each item's result and a short note on any concern or
blocker.

## Approval rule

Present the review summary to the contributor. Only after they approve, post it
as a PR review with `gh pr review`.

## Note

The Reviewer agent is a human-readable companion to the `Build & Test` CI job
(which gates the PR) and `VG: Divergence advisory` (which informs but does not
gate). It is not a substitute for either CI or human review.
