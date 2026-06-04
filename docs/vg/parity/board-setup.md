# Parity board — setup & field schema

The parity catalog's mutable status lives on the org-owned Projects v2 board
**"vgstation14 Parity"**:

- Org project **#3** under `vg14-developers` — <https://github.com/orgs/vg14-developers/projects/3>
- Each board **item** is a `parity` issue (one content **Unit**, or a **Role View**).
- The issue **body** holds the immutable vg13 evidence; the board **fields** below
  hold all the mutable status (see [`../parity-scheme.md`](../parity-scheme.md)).

Board writes are confirmed working from a contributor token (read + GraphQL
mutate), and the repo's upstream-guard hook permits `gh project … --owner
vg14-developers`. So `/parity` manages items and fields automatically once the
board carries the schema below — this setup is a **one-time** step.

## Target field schema

| Field | Type | Options |
|---|---|---|
| **Kind** | single-select | `Unit`, `Role View` |
| **Tier** | single-select | `1`, `2`, `3` |
| **Domain** | single-select | `engineering`, `medical`, `science`, `service`, `cargo`, `security`, `command`, `antagonist`, `world-orphan`, `cross-cutting` |
| **Presence** | single-select | `Absent`, `Partial`, `Present` |
| **Reachability** | single-select | `Unreachable`, `Admin-only`, `In-round` |
| **Fidelity** | single-select | `Faithful`, `Divergent`, `Reimagined` |
| **Coverage** | number | 0–100 (named sub-loops done / total) |

The Unit/Role-View discriminator is named **Kind**, not "Type": GitHub reserves `Type`
as a built-in Projects v2 field name, so `field-create --name "Type"` is rejected with
*"Name cannot have a reserved value."* The built-in `Status` (Todo / In Progress / Done)
and the other default fields can stay; the scheme doesn't use them.

## 1. Create the seven fields

```bash
OWNER=vg14-developers; PROJ=3
R="--owner $OWNER"
gh project field-create $PROJ $R --name "Kind"         --data-type SINGLE_SELECT --single-select-options "Unit,Role View"
gh project field-create $PROJ $R --name "Tier"         --data-type SINGLE_SELECT --single-select-options "1,2,3"
gh project field-create $PROJ $R --name "Domain"       --data-type SINGLE_SELECT --single-select-options "engineering,medical,science,service,cargo,security,command,antagonist,world-orphan,cross-cutting"
gh project field-create $PROJ $R --name "Presence"     --data-type SINGLE_SELECT --single-select-options "Absent,Partial,Present"
gh project field-create $PROJ $R --name "Reachability" --data-type SINGLE_SELECT --single-select-options "Unreachable,Admin-only,In-round"
gh project field-create $PROJ $R --name "Fidelity"     --data-type SINGLE_SELECT --single-select-options "Faithful,Divergent,Reimagined"
gh project field-create $PROJ $R --name "Coverage"     --data-type NUMBER
```

## 2. Remove the ledger-era fields (if still present)

The board was first set up for the abandoned per-atom ledger. Delete those vestigial
custom fields — **Atom Class**, **Ledger Status**, **Behaviors Missing**,
**Last Scan**, **/vg/13 path** — so the board matches the scheme. (Built-in fields
can't be deleted; only the custom ones above.) The board currently has no items, so
this loses no data. `field-delete` takes only `--id` (a global node ID, no `--owner`);
the repo's upstream-guard hook permits owner-less `gh project … --id …` because a node
ID names no repo and so can't be defaulted to the upstream parent.

```bash
# Look up the custom field IDs:
gh project field-list 3 --owner vg14-developers --format json
# Then delete each ledger-era field by its id:
gh project field-delete --id <FIELD_ID>
```

## 3. Add the "At parity" saved view (in the web UI)

Projects v2 saved views aren't scriptable, so add this one in the browser: a new
**Table** view filtered to

```
Presence:Present Reachability:"In-round" Fidelity:Faithful
```

That view is the catalog's "done" list. A second view grouped by **Domain** (or
sliced by **Tier**) makes a useful department roadmap.

## After setup

`/parity` takes over: its discover agent files new `parity` issues and adds them as
board items with their initial fields; its reconcile agent keeps Presence /
Reachability / Coverage current and flags Fidelity for human review. Nothing here is
hand-maintained after the one-time setup.
