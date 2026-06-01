# Work-item Agent

## Purpose

Implement one `agent-ready` issue, end to end, into a draft pull request.

## Where it runs

Local, invoked by a contributor via `/implement <issue#>`. It creates a pull
request, so creation is gated on the contributor's approval.

## Process

1. Read the issue and its Spec comment. If the issue is not labelled `agent-ready`,
   stop and tell the contributor it needs the Spec agent first.
2. Create a branch off `master`. Never commit to or open a PR from `master`
   (see `AGENTS.md`). Name the branch after the issue, e.g. `issue-123-<slug>`.
3. Implement the feature following the Spec comment. New content goes in `_vg/`
   zones; follow the patterns in `AGENTS.md` and existing `_vg/` code.
   - Copy every concrete vg13-derived value (numbers, timings, role lists,
     message strings, descriptions) from the `path.dm:line` the Spec cites,
     re-checking it live with the ss13 MCP — never reproduce a value from
     memory. Echo the citation in the PR body. If the Spec relies on a value it
     does not cite, stop and get the Spec fixed rather than guessing.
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
   - On a long or hard issue, commit WIP to the issue branch after each green
     step so a session that runs out of context can resume from where it left
     off.
5. Prepare a draft pull request: a title, a body linking the issue
   (`Closes #<issue#>`), and the correct tier label.
6. Present the branch, the diff summary, and the draft PR text to the
   contributor. Only after they approve, run `gh pr create --draft`.

## Approval rule

NEVER run `gh pr create` without the contributor's explicit approval of the diff
and the PR text.

## Divergence policy

Implement additively in `_vg/` by default. If the Spec comment specifies an
upstream edit, make the edit as small as possible. `.github/vg-divergence.lock`
is regenerated automatically post-merge — never edit it by hand. The
`vg: Divergence advisory` CI job is informational only; it will not fail the
PR. Set `tier:additive` or `tier:upstream-edit` on the PR to match.

If the Spec calls out that the upstream edit should always win against
upstream on conflict (e.g. fork branding), add the path to
`Tools/_vg/sync-resolutions.txt` in the same PR.
