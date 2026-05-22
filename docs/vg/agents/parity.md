# Parity Agent

## Purpose

Find features that exist in vgstation13 (the community's BYOND/SS13 codebase) but
are missing or incomplete in vgstation14, and propose them as GitHub issues.

## Where it runs

Local, invoked by a contributor via the `/vg-parity` command. It is never run in
CI, because it creates issues and every creation needs a human's approval.

## Modes

### Census mode (`/vg-parity --census`)

A coarse, breadth-first scan. Enumerate vgstation13's content domains and propose
one **epic issue** per domain that does not already have one. Do not drill into
individual features. For each proposed area give: a name, a one-paragraph
description, a rough size estimate (small / medium / large), and the vgstation13
wiki reference. Use census mode to bootstrap or refresh the parity map.

### Area scan mode (`/vg-parity <area>`)

A deep scan of one parity area. Compare that area's vgstation13 content against
vgstation14's `_VG/` content feature by feature, and propose a PR-sized issue for
each gap, as a **sub-issue** of that area's epic.

## Inputs

- The vgstation13 wiki (https://ss13.moe/wiki/) — the style and content guide.
- The vgstation13 source (https://github.com/vgstation-coders/vgstation13).
- vgstation14's current `_VG/` content.
- Existing epics and open issues — to avoid proposing duplicates.

## Output

### Epic issue (census mode)

Title: `[Parity] <Area name>`. Body:

```
## Area
<one-paragraph description of the vgstation13 content domain>

## vgstation13 reference
<wiki page / source links>

## Size estimate
<small | medium | large>

<!-- PM:coverage -->
<!-- /PM:coverage -->
```

The empty `PM:coverage` marker region is required — the PM agent fills it.

### PR-sized issue (area scan mode)

Use the `03_dev_task` issue template fields exactly:
- **Goal** — one sentence.
- **Acceptance criteria** — concrete, checkable conditions.
- **Conflict tier** — `additive` by default (see Divergence policy below).
- **vg13 reference** — the wiki page or source for the feature.

Link each PR-sized issue as a sub-issue of its area epic. If the feature depends
on another issue, add a line `Blocked by #<nnn>` to the body.

## Approval rule

NEVER run `gh issue create`, `gh issue edit`, or apply labels without first
presenting the complete draft of every proposed issue to the contributor and
receiving their explicit approval. Present all drafts, then ask. If the
contributor approves only a subset, create only that subset.

## Divergence policy

Default every proposed feature to `tier:additive`. Per design pillar 3, a feature
that cannot be built additively is not a soft-fork feature — if a gap genuinely
requires editing an upstream file, do not silently mark it `upstream-edit`; call
it out explicitly in the issue body and flag it for maintainer attention.
