# vgstation14 Agent System

vgstation14 uses a set of repo-committed agent roles that any contributor can
run. This directory holds the canonical, tool-agnostic definition of each role.
The full design rationale is in
`docs/superpowers/specs/2026-05-22-agentic-development-process-design.md`.

## The five roles

| Role | Where it runs | What it does |
|------|---------------|--------------|
| [Parity](parity.md) | Local (`/vg-parity`) | Finds vgstation13 feature gaps, proposes issues |
| [PM](pm.md) | CI, daily | Triages the backlog, tracks parity coverage, recommends sequence |
| [Spec](spec.md) | CI, daily | Turns `needs-spec` issues into implementation-ready specs |
| [Work-item](work-item.md) | Local (`/vg-implement`) | Implements a `specced` issue into a draft PR |
| [Reviewer](reviewer.md) | Local (`/vg-review`) | Pre-reviews a PR against policy before human review |

## The human-approval rule

Every action that **creates** a GitHub issue or pull request is gated: the
contributor running the agent must approve the draft before anything is created.
The local agents (Parity, Work-item, Reviewer) always present their draft and
wait. The CI agents (PM, Spec) never create issues or PRs at all — they only
organize and enrich existing items, which is why they can run unattended.

## Issue lifecycle

PR-sized issues move forward through these labels:

```
new issue -> untriaged -> needs-spec -> specced -> (draft PR) -> needs review -> merged
            [PM]          [PM ok'd]    [Spec]      [Work-item]   [labeler]       [human]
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
