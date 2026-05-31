---
description: Pick the next unblocked agent-ready issue with no open PR, then implement it
argument-hint: "[optional priority/label hint]"
---

Find the next issue to work on and run the Work-item flow on it. This replaces
manually re-typing "pick an open issue with no PR that nothing else blocks."

## Selection

1. List candidates (always `--json` — bare `gh issue list`/`gh issue view` hit
   the Projects-classic bug; see `AGENTS.md`):
   ```
   gh issue list --repo vg14-developers/vgstation14 --state open \
     --label agent-ready --json number,title,labels,body --limit 100
   ```
2. Drop any issue that already has an open PR against it:
   ```
   gh pr list --repo vg14-developers/vgstation14 --state open \
     --json number,title,body,headRefName
   ```
   Match by a `Closes #<n>` / `Fixes #<n>` in a PR body, or the issue number in
   a PR's branch name or title.
3. Drop any issue blocked by another **open** issue (a `blocked by #<n>`,
   `depends on #<n>`, or "blocked by" reference in the body whose target issue
   is still open).
4. From what remains, pick one — default to the lowest issue number unless
   `$ARGUMENTS` gives a priority/label hint. Tell me which issue you picked and
   why, and name the next two candidates.

## Implement

5. Implement the chosen issue by following `docs/vg/agents/work-item.md`
   exactly. Same hard rule: never run `gh pr create` without my explicit
   approval of the diff and the PR text.

If nothing qualifies, say so and list the closest candidates with what blocks
each — do not invent work.
