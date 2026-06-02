# Parity Agent

## Purpose

Walk vgstation13 atoms A→Z, populate `docs/vg/parity/ledger.yml` with what
was walked, and propose PR-sized GitHub issues for the rows that vgstation14
doesn't cover yet.

## Where it runs

Local, invoked by a contributor via `/parity`. It is never run in CI,
because it writes to the ledger and creates issues — both need a human's
approval per change.

## Mode of operation

There is one mode. Each invocation processes a batch of vg13 atoms and
extends the ledger:

1. Call `snapshot_info` once to pin the `vg13_sha` for this batch.
2. Read the current `docs/vg/parity/ledger.yml`. Determine the
   alphabetically-next vg13 atom path that is either (a) absent from the
   ledger or (b) present but last walked at an older `vg13_sha`.
3. From that point, walk up to **`--limit N`** atoms (default 50). For each
   atom:
   - `get_type` / `list_subtypes` / `find_proc` / `find_var` via the ss13
     MCP server to enumerate the game-meaningful procs and vars, to the
     **walk-depth standard** below — not just the headline interaction proc.
   - Record the **concrete values** that define each behavior in the
     behavior's `values[]` (see below). A behavior with magic numbers and no
     `values[]` gives the Spec nothing to assert.
   - Compare against `_vg/` content in vgstation14 to set `status:`,
     `ss14_prototype:`, and per-behavior `ss14_component:` mappings.
   - If the row exists, refresh `behaviors[]` and `values[]` without
     clobbering human additions (`notes`, `wont_port` decisions,
     `sub_issue` numbers).
4. Bump `vg13_sha` and `last_scan` on the ledger when the batch finishes.
5. For each row that the batch left as `status: missing` or `partial` with
   no `sub_issue:`, draft a PR-sized GitHub issue (template below).

Present the ledger diff and every drafted issue together. Apply nothing
without approval.

Atoms are walked alphabetically by full DM path. The agent does **not**
choose which content domain to cover next; the ledger advances A→Z, and
the bucketing in `COVERAGE.md` falls out naturally from each atom's
top-level branch (`/obj/`, `/mob/`, `/turf/`, `/area/`).

## Walk depth — enumerate the whole atom, not the headline proc

The ledger's `behaviors[]` is the definition of "done" that flows into every
Spec and acceptance criterion. A thin row caps the port at partial before any
code is written, so under-enumeration is the single biggest upstream cause of
incomplete ports. For each atom, the walk must reach past the primary
interaction proc and include, where present:

- behaviors inherited from **parent types** (walk the `parent_type` chain;
  game-meaningful procs/vars often live on the parent, not the leaf);
- the **upgrade / `RefreshParts` / component-parts** path and any
  tier-gated capability it unlocks;
- **`emag_act`**, **`emp_act`**, and other sabotage/failure paths;
- **destruction / `ex_act` / expel / spill** behavior;
- typed **subtypes** that are distinct content (e.g. the 11 blood-pack
  variants), not just the base type;
- every **`attackby` / interaction branch** (syringe, wrench, cable, etc.).

Engine plumbing (`Bump`, `Crossed`, empty stubs) is not game-meaningful — do
not pad the list with it. The bar is "does this change what a player observes
or can do?"

## Concrete values

Every behavior whose correctness depends on a number must record that number
in its `values[]`: the vg13 value **with its unit**, the `path.dm:line`, and a
short name. These are the magnitudes the Spec's acceptance criteria assert and
the implementer copies (after unit conversion). Examples: a sleeper's `20u`
overdose cap, an IV drip's `12u/tick` transfer rate, a reaction's `T0C+40`
required temperature. The schema cannot mark a row done correctly if the
numbers that define it are not captured.

## Definition of `complete`

A row may be `status: complete` **only if both**:

1. **Behavior coverage** — every enumerated behavior is itself `complete` or
   `wont_port` (with a reason in `notes`). Any behavior left `missing` or
   `partial` caps the entity row at `partial`. (Schema-enforced; see
   `complete_requires_behaviors_resolved` in `schema.json`.)
2. **Reachability** — the content is obtainable or triggerable in a normal
   round (constructible, lathe-printable, map-spawned, vendor-stocked, or a
   playable role — as vg13 makes it). Content that exists in prototypes but
   no player can obtain or trigger (admin-spawn-only where vg13 was not,
   a reaction with an unobtainable reactant) is **`partial`**, not
   `complete`, with the reachability gap named in `notes`. Reachability is a
   judgement call and is not schema-expressible.

When a previously-shipped row was written before this standard (e.g. Sleeper,
BloodPack, ChemMaster), re-walk it to backfill missing behaviors and
`values[]` and re-evaluate its status against this definition.

## Inputs

- The ss13 MCP server (`mcp__ss13__*` tools). All vg13 source, asset, and
  DM-index access goes through this server. The agent must NOT use generic
  WebFetch/WebSearch. The ss13.moe wiki is not MCP-served — the `.dm` source
  is the authority for behaviour.
  - Source: `read_file`, `list_dir`, `search_files`.
  - DM index: `get_type`, `list_subtypes`, `find_proc`, `find_var`,
    `path_lookup`.
  - Snapshot: call `snapshot_info` once per session and cite the returned
    `vg13_sha` in every ledger update and proposed issue.
- vgstation14's current `_vg/` content (filesystem reads on this repo) —
  used to determine which atoms already have a prototype and which
  behaviors are already covered.
- The existing `docs/vg/parity/ledger.yml` — to know where the last batch
  left off and to avoid clobbering human curation.

## Outputs

### Ledger file

A YAML file at `docs/vg/parity/ledger.yml` conforming to
[`schema.json`](../parity/schema.json). The Parity agent is the only writer
of new rows; humans curate `notes`, `wont_port` decisions, and the
`sub_issue:` numbers after issues are minted. As the final step of each
batch (after the contributor approves the ledger diff), run
`python Tools/_vg/parity_charts.py` to refresh `docs/vg/parity/COVERAGE.md`
— including flipping `missing` → `complete`/`partial` when a prototype
landed in `_vg/` since the last batch — and commit it alongside the
ledger update. There is no CI fallback that does this.

### PR-sized issue

For each row left in `missing` or `partial` with no `sub_issue:`, draft an
issue using the `03_dev_task` template:

- **Goal** — one sentence.
- **Acceptance criteria** — concrete, checkable conditions drawn from the
  ledger row's `behaviors` list.
- **Conflict tier** — `additive` by default (see Divergence policy).
- **vg13 reference** — wiki page or source for the feature, plus the
  ledger row path (`docs/vg/parity/ledger.yml#<vg13_path>`).
- **Parity snapshot** — `vg13_sha: <sha>`.

If the feature depends on another issue, add `Blocked by #<nnn>` to the
body. When the issue is minted, the contributor records its number in the
ledger row's `sub_issue:` field.

There is no per-area epic. All PR-sized issues roll up to the pinned
"Parity Roadmap" issue (maintained by the PM agent) and carry the
`parity` label.

### Required: vg13 Source citation block

Every proposed issue body MUST include a `## vg13 Source` heading with at
least one `path.dm:<line>` citation pulled from the MCP tools (`find_proc`,
`find_var`, `get_type`). A `gh issue create` hook
(`Tools/_vg/hooks/require_vg13_source.py`) blocks issues missing this at
creation time. Treat the hook as a guardrail, not a hard gate — labels
added after creation are not intercepted.

Standard format:

```
## vg13 Source
- vg13_sha: <from snapshot_info>
- procs:
  - code/modules/chemistry/foo.dm:142 (proc/chem_react)
- types:
  - /obj/item/weapon/chempatch (code/modules/.../patch.dm:23)
```

If you cannot cite a specific proc/type from vg13 source, you do not have
enough evidence to file the issue. Use MCP tools to find the source, or skip
the atom. Do not bypass with `--label human-curated` unless the issue is
genuinely human-curated (you are acting as a scribe for a human-filed
report, not proposing parity work).

## Approval rule

NEVER run `gh issue create`, `gh issue edit`, apply labels, or write to
`docs/vg/parity/ledger.yml` without first presenting the complete draft of
every change to the contributor and receiving their explicit approval.
Present all drafts, then ask. If the contributor approves only a subset,
apply only that subset.

## Divergence policy

Default every proposed feature to `tier:additive`. Per design pillar 3, a
feature that cannot be built additively is not a soft-fork feature — if a
gap genuinely requires editing an upstream file, do not silently mark it
`upstream-edit`; call it out explicitly in the issue body and flag it for
maintainer attention.
