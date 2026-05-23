# vgstation14 Agent System

vgstation14 uses a set of repo-committed agent roles that any contributor can
run. This directory holds the canonical, tool-agnostic definition of each role.

## The five roles

| Role | Where it runs | What it does |
|------|---------------|--------------|
| [Parity](parity.md) | Local (`/vg-parity`) | Finds vgstation13 feature gaps, proposes issues |
| [PM](pm.md) | CI, daily | Triages the backlog, tracks parity coverage, recommends sequence |
| [Spec](spec.md) | CI, daily | Turns `needs-spec` issues into implementation-ready specs |
| [Work-item](work-item.md) | Local (`/vg-implement`) | Implements an `agent-ready` issue into a draft PR |
| [Reviewer](reviewer.md) | Local (`/vg-review`) | Pre-reviews a PR against policy before human review |

## The human-approval rule

Every action that **creates** a GitHub issue or pull request is gated: the
contributor running the agent must approve the draft before anything is created.
The local agents (Parity, Work-item, Reviewer) always present their draft and
wait. The CI agents (PM, Spec) never create issues or PRs at all — they only
organize and enrich existing items, which is why they can run unattended.

## Issue lifecycle

PR-sized issues move forward through these states:

```
needs-spec  ->  agent-ready  ->  draft PR  ->  merged
[03_dev_task]   [Spec agent]    [Work-item]   [human review]
```

The lifecycle is monotonic — agents only move issues forward, never back — which
stops them ping-ponging on each other's output.

## Parity areas

Progress toward parity is tracked at a level coarser than a single issue. A
**parity area** is a vgstation13 content domain (chemistry, botany, cargo, ...).
Each area is an **epic issue**; the PR-sized issues for that area are its native
GitHub **sub-issues**. GitHub's sub-issue rollup gives per-area coverage for
free. Epics are containers — they do not pass through the lifecycle above.

A single pinned **"Parity Roadmap"** issue gives the overview; the PM agent
maintains it.

## Divergence policy

Every agent is bound by `AGENTS.md` and `docs/vg/divergence-policy.md`. New
content is additive (`_VG/` zones); upstream edits are a registered exception.
Each role definition states how that role upholds the policy.

## MCP server: vgstation13

All agents that need vg13 content read it through the **vgstation13 MCP
server**, not via generic web access. The server is a separate repo
(`vg14-developers/vgstation13-mcp`) hosted on an Oracle Free Tier VM. It
exposes vg13 source, a baked DM type/symbol index, snapshotted ss13.moe
wiki, and on-demand DMI→RSI conversion — all pinned to a specific vg13
commit SHA per deployment.

- **For local agents** (Parity, Work-item, Reviewer): contributors install
  with `/vg-mcp-install`. First MCP tool call opens a GitHub OAuth prompt
  in the browser; the token caches in the OS keyring.
- **For CI agents** (PM, Spec): authentication via the workflow's
  `GITHUB_TOKEN` is automatic.

Agents MUST call `snapshot_info` once per session and cite the returned
`vg13_sha` in any GitHub issue, spec, or PR they produce. This makes every
agent decision reproducible against an exact vg13 state.

Generic WebFetch/WebSearch is no longer granted to the agent fleet — the
MCP server is the only authorized path to vg13 content.
