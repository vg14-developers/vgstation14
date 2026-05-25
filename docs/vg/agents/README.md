# vgstation14 Agent System

vgstation14 uses a set of repo-committed agent roles that any contributor
can run locally. This directory holds the canonical, tool-agnostic
definition of each role. There is no agent that runs unattended in CI —
every action that creates, edits, comments on, or relabels an issue or PR
is gated on the contributor running the agent.

## The five roles

| Role | Command | What it does |
|------|---------|--------------|
| [Parity](parity.md)       | `/parity`    | Walks vgstation13 atoms A→Z via the ss13 MCP server, populates `docs/vg/parity/ledger.yml`, and proposes PR-sized issues for missing rows. |
| [PM](pm.md)               | `/pm`        | Triages the backlog, reconciles the parity ledger with open issues, recommends what to work on next. |
| [Spec](spec.md)           | `/spec`      | Turns a `needs-spec` issue into an implementation-ready spec comment. |
| [Work-item](work-item.md) | `/implement` | Implements an `agent-ready` issue into a draft pull request. |
| [Reviewer](reviewer.md)   | `/prereview` | Pre-reviews a pull request against policy before human review. |

## The human-approval rule

Every action that creates, comments on, edits, or relabels a GitHub item
is gated: the contributor running the agent must approve the draft before
anything is applied. No agent runs unattended.

## Issue lifecycle

PR-sized issues move forward through these states:

```
needs-spec  ->  agent-ready  ->  draft PR  ->  merged
[03_dev_task]   [/spec]         [/implement]   [human review]
```

The lifecycle is monotonic — agents only move issues forward, never back
— which stops them ping-ponging on each other's output.

## Parity tracking

Progress toward parity is tracked in a single committed ledger at
[`docs/vg/parity/ledger.yml`](../parity/ledger.yml), enumerating every
vgstation13 atom and subsystem the Parity agent has walked, what
vgstation14 prototype or component each maps to, and a per-row `status`
(`missing`/`partial`/`complete`/`wont_port`). The ledger is the source
of truth; GitHub issues are a generated view of the rows with
`status: missing` or `partial`.

[`docs/vg/parity/COVERAGE.md`](../parity/COVERAGE.md) is the human-readable
view of the ledger — coverage % by atom class (obj/mob/turf/area/atom/
other/systems), status breakdown, recency, and the top gaps. It is
regenerated automatically by the `VG: Refresh parity coverage charts` CI
workflow on every push to `master` that touches the ledger. Contributors
never edit it by hand.

A single pinned **"Parity Roadmap"** issue gives the GitHub-facing
overview; the PM agent maintains it from the ledger.

## Divergence policy

Every agent is bound by `AGENTS.md` and `docs/vg/divergence-policy.md`.
New content is additive (`_VG/` zones); upstream edits are a registered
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
`vg13_sha` in any GitHub issue, spec, or ledger row they produce. This
makes every agent decision reproducible against an exact vg13 state.

Generic WebFetch/WebSearch is not granted to the agent fleet — the MCP
server is the only authorized path to vg13 content.
