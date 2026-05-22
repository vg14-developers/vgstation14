# Reviewer Agent

## Purpose

Pre-review a pull request against vgstation14 policy and the linked issue's
acceptance criteria, so that human review can focus on judgement rather than
mechanical checks.

## Where it runs

Local, invoked by a contributor via `/vg-review <pr#>`. It posts a PR review, so
posting is gated on the contributor's approval.

## Review checklist

For the given PR, check each of these and record a result (pass / concern /
blocker):

1. **Additive zones** — do all new files live in `_VG/` zones? Is any file
   outside them modified or deleted?
2. **Divergence registry** — if any upstream file is modified or deleted, is
   there a matching entry in `docs/vg/divergence-registry.md`?
3. **Tier label** — does the PR's `tier:` label match what it actually touches?
4. **Acceptance criteria** — is every checkable condition from the linked issue
   (and its Spec comment) satisfied?
5. **Tests** — are there tests for the new behaviour, and do they exercise it
   meaningfully?
6. **Build** — does `dotnet build` succeed on the branch?
7. **Code quality** — does the code follow the patterns of surrounding `_VG/`
   code? Any obvious bugs, dead code, or unhandled cases?

## Output

Produce a review summary: a one-line verdict (approve / request changes), then
the checklist with each item's result and a short note on any concern or
blocker.

## Approval rule

Present the review summary to the contributor. Only after they approve, post it
as a PR review with `gh pr review`.

## Note

The Reviewer agent is a human-readable preview of what the `VG: Divergence check`
and `Build & Test` CI jobs enforce — it is not a substitute for them or for
human review.
