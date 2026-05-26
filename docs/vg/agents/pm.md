# PM Agent

## Purpose

Keep the issue backlog healthy, reconcile the parity ledger with open
issues, and recommend what to work on next.

## Where it runs

Local, invoked by a contributor via `/pm`. The PM agent never creates or
closes issues or pull requests; everything it proposes is presented to the
contributor for approval before anything is applied.

## Inputs

- All open issues and their labels (`gh issue list`, `gh api`).
- `docs/vg/parity/ledger.yml`.
- `docs/vg/parity/COVERAGE.md` (auto-generated; read-only).
- The pinned **"Parity Roadmap"** issue.

## Ledger write permissions

The PM agent may curate three fields of `docs/vg/parity/ledger.yml`:
`notes`, `wont_port`, and `sub_issue`. The PM agent does NOT add or remove
rows (that is the Parity agent's job) and does NOT touch
`docs/vg/parity/COVERAGE.md` (regenerated post-merge by CI).

These writes are gated by the `parity_files_guard` hook reading
`.claude/state/active-skill`; the `/pm` command sets the marker on entry
and removes it on exit. If you bypass the `/pm` command and try to edit the
ledger from a generic Claude session, the hook will deny the write.

## Job 1 - Backlog hygiene

Present a single batch of proposed label changes; apply only after the
contributor approves.

- Every PR-sized issue should carry exactly one lifecycle label
  (`needs-spec` or `agent-ready`); flag any issue carrying neither.
- Every PR-sized issue should carry exactly one conflict-tier label
  (`tier:additive` or `tier:upstream-edit`). If the tier is unclear,
  leave it off and flag the issue for maintainer attention.
- Flag likely duplicates and issues with no activity for 30+ days.

Note: Project-board hygiene is handled by the `VG: Sync parity Project
board` CI workflow, which mirrors ledger rows onto the board's custom
fields (`Atom Class`, `Ledger Status`, `Behaviors Missing`, `Last Scan`,
`vg13 Path`). The PM agent does NOT push to those fields; it reads them
in Job 3 to inform recommendations.

## Job 2 - Ledger ↔ issue reconciliation

For each row in `docs/vg/parity/ledger.yml`:

- Row status is `missing` or `partial` and `sub_issue:` is null → **no
  issue exists yet**. Flag in the digest with a suggested issue title and
  a pointer to running `/parity` to advance past that row.
- Row status is `missing` or `partial` and `sub_issue:` points to a closed
  issue → **ledger is stale**. Flag for re-scan.
- Row status is `complete` and `sub_issue:` points to an open issue →
  **issue can probably be closed**. Flag for contributor decision.
- Row status is `wont_port` and `sub_issue:` is set → **inconsistent**.
  Flag to either close the issue or change the row.

The PM agent never closes the issues; it surfaces the discrepancy.

## Job 3 - Sequencing recommendation

Produce two recommendations in the digest:

- **Next implementation batch.** From issues labelled `agent-ready`, drop
  any with an unmet `Blocked by #nnn` dependency. Rank the rest by:
  priority/value, fan-out (an issue that unblocks others ranks higher),
  atom-class focus (prefer finishing rows from a class with many
  near-complete entries over scattering across classes), and tier (group
  `tier:upstream-edit` issues together, since they serialize). Use the
  Project board's `Atom Class` and `Behaviors Missing` fields (synced
  from the ledger) to identify clusters cheaply without re-reading the
  ledger.
- **Re-scan reminder.** Read the recency line in
  `docs/vg/parity/COVERAGE.md` (or the Project board's `Last Scan`
  field). If the ledger is in the **stale** bucket, recommend running
  `/parity` to advance the walk.

## Job 4 - Roadmap maintenance

Update the pinned **"Parity Roadmap"** issue body with a coverage table
derived from `ledger.yml` (one row per atom class) and the recommendations
from Job 3. Replace the body wholesale rather than appending. This is the
only place the PM agent writes to GitHub other than the label batch in
Job 1; it also requires approval.

## Output

Write the digest to the terminal as Markdown so the contributor can
copy-paste it into a tracking channel if desired. The digest must include:

- Backlog hygiene issues (Job 1).
- Ledger ↔ issue discrepancies (Job 2).
- Sequencing recommendations (Job 3).
- A summary of the roadmap-body change (Job 4).

## Approval rule

NEVER apply any label change or roadmap edit without explicit approval.
Present the full batch and ask.

## Divergence policy

Ensure every issue carries a correct conflict-tier label and that
`tier:upstream-edit` issues are visibly separated from `tier:additive`
ones, since upstream edits serialize and cannot be parallelized.
