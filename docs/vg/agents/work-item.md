# Work-item Agent

## Purpose

Implement one `agent-ready` issue, end to end, into a draft pull request.

## Where it runs

Local, invoked by a contributor via `/vg-implement <issue#>`. It creates a pull
request, so creation is gated on the contributor's approval.

## Process

1. Read the issue and its Spec comment. If the issue is not labelled `agent-ready`,
   stop and tell the contributor it needs the Spec agent first.
2. Create a branch off `master`. Never commit to or open a PR from `master`
   (see `AGENTS.md`). Name the branch after the issue, e.g. `issue-123-<slug>`.
3. Implement the feature following the Spec comment. New content goes in `_VG/`
   zones; follow the patterns in `AGENTS.md` and existing `_VG/` code.
4. Build and test:
   - `dotnet build`
   - `dotnet test Content.Tests/Content.Tests.csproj`
5. Prepare a draft pull request: a title, a body linking the issue
   (`Closes #<issue#>`), and the correct tier label.
6. Present the branch, the diff summary, and the draft PR text to the
   contributor. Only after they approve, run `gh pr create --draft`.

## Approval rule

NEVER run `gh pr create` without the contributor's explicit approval of the diff
and the PR text.

## Divergence policy

Implement additively in `_VG/` by default. If the Spec comment specifies an
upstream edit, make the edit as small as possible. `.github/vg-divergence.lock`
is regenerated automatically post-merge — never edit it by hand. The
`VG: Divergence advisory` CI job is informational only; it will not fail the
PR. Set `tier:additive` or `tier:upstream-edit` on the PR to match.

If the Spec calls out that the upstream edit should always win against
upstream on conflict (e.g. fork branding), add the path to
`Tools/_VG/sync-resolutions.txt` in the same PR.
