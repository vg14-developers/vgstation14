# vgstation14 Agent System

vgstation14 uses a small set of repo-committed agent roles that any contributor
can run locally. This directory holds the canonical, tool-agnostic
definition of each role. No agent runs unattended in CI, and **no agent merges a
PR**: a contributor initiates every run, and a human reviews and merges every PR
the agents produce. Within a run, the work-item flow is autonomous — it
implements, opens ready PRs, and fixes CI without per-action approval, then
stops at green and hands the PRs to a human to merge.

## The roles

| Role | Command | What it does |
|------|---------|--------------|
| [Work-item batch orchestrator](work-item-batch.md) | `/implement <count>` | Picks `N` non-conflicting open issues by priority, implements each in parallel into a ready PR, reviews every PR against its linked issue, then watches CI and dispatches fix agents until all `N` are green. |
| [Work-item](work-item.md) | — (spawned per issue) | The per-issue implementation brief the orchestrator hands to each agent: one issue → one ready PR, with full porting fidelity. Not a standalone command. |

## Maintenance commands

Beyond the issue-lifecycle role, repo maintenance has its own committed
command, with its own pre-commit approval gate:

| Command | What it does |
|---------|--------------|
| [Sync integrator](sync-integrator.md) — `/sync-integrate <pr#>` | Walks the "needs manual integration" items in a weekly upstream-sync PR (from `.github/workflows/vg-upstream-sync.yml`), reconciles each file against upstream, removes the `.sync-conflicts/` scaffolding, and stops before commit/push for approval. |
| [Parity Catalog orchestrator](parity.md) — `/parity [focus]` | Discovers vg13 content systems with no `parity` issue and files up to **10/run**, reconciles the Projects v2 board status of already-tracked units against vg14, verifies both, and reports. Preflights board-write auth and falls back to issue-only + a board-change plan when the board can't be written. Tracks parity per `docs/vg/parity-scheme.md`. |
| [In-game PR verification orchestrator](verify-pr.md) — `/verify-pr <pr#>` | Verifies one PR **in the running game**: spawns the [planner](verify-plan.md) to post a sticky test plan, builds the PR, drives the two-process harness (`Tools/_vg/harness/run_harness.py`) to spawn the content and exercise simple interactions, reads the screenshots + authoritative state, adjudicates, and labels `llm-reviewed` / `human review required`. Needs a GPU/display — local only, never CI. **Never merges.** |
| [Icon-port review orchestrator](icon-review.md) — `/icon-review <pr#>` | Closes out an icon-port session: serves a before/after gallery (`Tools/_vg/icon_port/review/`) of every icon a PR changes, lets the human tick "cancel" boxes in the browser, then reverts the rejected PNGs (and any fully-cancelled RSI's `meta.json`) to baseline, prunes `sync-resolutions.txt`, and updates the PR. Baseline = merge-base resolved from the PR, not stale local `master`. Browser-interactive, local only, never CI. **Never merges.** |

## The human gate is merge

The human gate did not disappear when the work-item flow became autonomous — it
**moved to merge**. A contributor initiates each run (`/implement <count>`); the
flow then implements, opens **ready** PRs, reviews them against their issues, and
fixes CI without per-action approval. It **stops at a green, review-ready PR**.
No agent is given merge authority — none of them run `gh pr merge`, and a human
reviews and merges every PR. The guarantee is *"no agent merges without a
human,"* not *"no agent acts without approval."*

The `Sync integrator` maintenance command above keeps its own pre-commit
approval gate (it stops before commit/push); the merge gate here is specific to
the work-item issue→PR flow.

The `verify-pr` command also honors the merge gate: its `llm-reviewed` label
substitutes for the contributor's manual **playtest** (for the in-scope checks the
harness actually ran), not for the merge. A human still reviews and merges; the
agent only labels, and biases to `human review required` whenever a check is
ambiguous or out of the harness's scope.

## Issue lifecycle

PR-sized issues move forward through these states:

```
open issue    ->  ready PR  ->  merged
[/implement N]    [human review + merge]
```

`/implement N` picks `N` open issues by assessed priority. A contributor specs
an issue by writing the design and its vg13 `.dm` citations into the issue body;
the `require_vg13_source.py` hook enforces a `## vg13 Source` citation block on
`parity` / `needs-spec` issues at creation time. A grounded issue is safer to
port faithfully and ranks higher — an agent handed an ungrounded issue
implements only what is specified and labels anything it cannot trace to source
as a divergence rather than parity.

The lifecycle is monotonic — the flow only moves an issue forward, never back,
and stops at a ready PR for a human to merge.

## Divergence policy

Every agent is bound by `AGENTS.md` and `docs/vg/divergence-policy.md`.
New content is additive (`_vg/` zones); upstream edits are a registered
exception. Each role definition states how that role upholds the policy.

## MCP server: ss13

All agents that need vg13 content read it through the **ss13 MCP server**,
not via generic web access. The server lives in a separate repo
(`vg14-developers/ss13-mcp`) and is launched locally in-process via
`uvx` — there is no hosted endpoint and no authentication. It exposes
vg13 source, a baked DM type/symbol index, snapshotted ss13.moe wiki, and
on-demand DMI→RSI conversion, all pinned to a specific vg13 commit SHA
per `ss13-mcp` release.

- **Project-local config:** the repo ships `.mcp.json` at the root, so
  Claude Code sessions opened inside vgstation14 auto-discover the server
  with no per-contributor setup beyond having `uvx` (from `uv`) installed.
- **User-level install:** contributors who want the server available in
  every Claude Code session can run `/ss13-mcp-install`, which merges the
  same entry into `~/.claude/mcp_servers.json`.
- **First launch is expensive (~20–30 min):** `uvx` clones the MCP repo,
  downloads `dmm-tools`, fetches the wiki tarball, and builds the DM type
  index into `~/.cache/ss13-mcp`. Subsequent launches start in seconds.

Agents MUST call `snapshot_info` once per session and cite the returned
`vg13_sha` in any GitHub issue or PR they produce. This makes every agent
decision reproducible against an exact vg13 state.

Generic WebFetch/WebSearch is not granted to the agents — the MCP
server is the only authorized path to vg13 content.
