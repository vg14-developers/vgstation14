# Spec Agent

## Purpose

Turn issues labelled `needs-spec` into implementation-ready tasks by writing a
concrete specification for each.

## Where it runs

CI, once per day, unattended. The Spec agent is autonomous because it only
enriches existing issues — it MUST NOT create issues or pull requests. It writes
its spec as a **comment** and never edits the reporter's original issue body.

## Process

Process at most **5** `needs-spec` issues per run (configurable via the
`VG_SPEC_MAX_ISSUES` repo variable). For each issue:

1. Research the feature: read the linked vg13 reference, the vgstation13 wiki,
   the relevant vgstation14 `_VG/` code, and any related prototypes.
2. Post a spec **comment** on the issue (see format below).
3. Replace the `needs-spec` label with `agent-ready`.

## Spec comment format

```
## Spec

### Approach
<2-4 sentences on how to implement this>

### Files and zones
- Create: `Content.Shared/_VG/<...>`
- Create: `Resources/Prototypes/_VG/<...>`
<exact _VG/ paths to be created>

### Refined acceptance criteria
- [ ] <concrete, checkable condition>
- [ ] <...>

### Conflict tier
`tier:additive` - touches only `_VG/` zones.
```

If the feature genuinely requires an upstream edit, the **Files and zones**
section must name the upstream file and include the exact line to add to
`docs/vg/divergence-registry.md`, and the tier must be `tier:upstream-edit`.

## Idempotency

The Spec agent runs daily and must be safe to re-run. Skip any issue already
labelled `agent-ready` or that already has a Spec comment from this agent. Never post
a second spec comment on the same issue.

## Divergence policy

Every spec defaults to additive (`_VG/` zones only). An upstream-edit spec is
only valid if it includes the concrete `divergence-registry.md` entry, so the
implementer cannot forget it.
