# vgstation14 Agent System

vgstation14 uses a small set of repo-committed agent roles that any contributor
can run locally. This directory holds the canonical, tool-agnostic
definition of each role. There is no agent that runs unattended in CI —
every action that creates, edits, comments on, or relabels an issue or PR
is gated on the contributor running the agent.

## The roles

| Role | Command | What it does |
|------|---------|--------------|
| [Work-item](work-item.md) | `/implement` | Implements an `agent-ready` issue into a draft pull request. |

## Maintenance commands

Beyond the issue-lifecycle role, repo maintenance has its own committed
command, bound by the same human-approval rule:

| Command | What it does |
|---------|--------------|
| [Sync integrator](sync-integrator.md) — `/sync-integrate <pr#>` | Walks the "needs manual integration" items in a weekly upstream-sync PR (from `.github/workflows/vg-upstream-sync.yml`), reconciles each file against upstream, removes the `.sync-conflicts/` scaffolding, and stops before commit/push for approval. |

## The human-approval rule

Every action that creates, comments on, edits, or relabels a GitHub item
is gated: the contributor running the agent must approve the draft before
anything is applied. No agent runs unattended.

## Issue lifecycle

PR-sized issues move forward through these states:

```
agent-ready  ->  draft PR  ->  merged
[/implement]     [human review]
```

A contributor specs an issue by writing the design and its vg13 `.dm`
citations into the issue body, then labels it `agent-ready`. The
`require_vg13_source.py` hook enforces a `## vg13 Source` citation block on
`parity` / `needs-spec` issues at creation time, so an `agent-ready` issue
carries the citations the Work-item agent needs to implement it faithfully.

The lifecycle is monotonic — the agent only moves an issue forward, never
back.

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
