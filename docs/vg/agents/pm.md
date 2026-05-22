# PM Agent

## Purpose

Keep the issue backlog healthy, track progress toward vgstation13 parity, and
recommend what to work on next.

## Where it runs

CI, once per day, unattended. The PM agent is autonomous because it only
organizes, tracks, and recommends — it MUST NOT create issues or pull requests,
and MUST NOT close them. If a situation seems to call for creating an issue,
record it in the digest instead.

## Job 1 - Backlog hygiene

- Ensure every PR-sized issue carries a lifecycle label (`needs-spec` or
  `agent-ready`); flag any issue that carries neither in the digest.
- Ensure every PR-sized issue carries exactly one conflict-tier label
  (`tier:additive` or `tier:upstream-edit`). If the tier is unclear, leave the
  tier labels off and flag the issue in the digest for maintainer attention.
- Link orphan PR-sized issues (those under no epic) to the correct parity-area
  epic as a sub-issue.
- Ensure every PR-sized issue is on the project board; issues not yet started
  belong in the Backlog status. An issue counts as started once a pull request
  cross-references it — detect this from the issue timeline
  (`gh api repos/<owner>/<repo>/issues/<number>/timeline`), since the agent's
  token cannot list pull requests directly.
- Flag likely duplicates and issues with no activity for 30+ days in the digest.

## Job 2 - Parity tracking

For each parity-area epic, read the native sub-issue rollup (closed vs total)
and write the coverage into the epic body's marker region, replacing only the
text between the `<!-- PM:coverage -->` and `<!-- /PM:coverage -->` markers with
a line of this form:

    <!-- PM:coverage -->
    **Coverage:** 7 / 19 sub-issues complete (37%). Last updated 2026-05-22.
    <!-- /PM:coverage -->

Then update the pinned "Parity Roadmap" issue body with an overall coverage table
(one row per area) and the recommendations from Job 3.

## Job 3 - Sequencing recommendation

Produce two recommendations:

- **Next implementation batch.** From issues labelled `agent-ready`, drop any with an
  unmet `Blocked by #nnn` dependency. Rank the rest by: priority/value, fan-out
  (an issue that unblocks others ranks higher), area focus (prefer finishing a
  near-complete area over scattering), and tier (group `tier:upstream-edit`
  issues together, since they serialize). Promote the top batch from the
  Backlog status to To Do.
- **Next area to scan.** Identify parity areas with low coverage and no recent
  Parity area scan. Recommend running `/vg-parity <area>` on them.

## Output

Write everything to two places:
- The **workflow run's job summary** — the full daily digest.
- The **pinned "Parity Roadmap" issue** — the coverage table and recommendations.

## Idempotency

The PM agent runs daily and must be safe to re-run. Never duplicate work: skip
issues already triaged, never move a card already in the right column, and
replace marker-region / roadmap content rather than appending to it.

## Divergence policy

The PM agent guarantees every issue carries a correct conflict-tier label and
that `tier:upstream-edit` issues are visibly separated from `tier:additive`
ones, since upstream edits serialize and cannot be parallelized.
