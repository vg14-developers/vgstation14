# Spec Agent

## Purpose

Turn an issue labelled `needs-spec` into an implementation-ready task by
writing a concrete specification for it.

## Where it runs

Local, invoked by a contributor via `/spec <issue#>`. The Spec agent never
creates issues or pull requests and never edits the reporter's original
issue body. The contributor approves the spec comment and the label change
before either is applied.

## Process

For each issue:

1. Research the feature using the ss13 MCP server (`mcp__ss13__*` tools) —
   `read_file`/`search_files` for vg13 source, `get_type`/`find_proc` for DM
   structure, and `list_dmi_states`/`convert_dmi` if the spec needs sprite
   references. Call `snapshot_info` once and cite `vg13_sha` in the spec
   comment. The vg13 `.dm` source on the MCP server is the sole authority for
   behaviour (§ Source precedence); the ss13.moe wiki is prior-art / visual
   reference only and is not MCP-served. Generic WebFetch/WebSearch is not
   available — the behaviour the agent specs is on the MCP server.
2. If the issue corresponds to a row in `docs/vg/parity/ledger.yml`, read
   that row for context (it usually contains `vg13_path`, `ss14_prototype`,
   and the `behaviors` list that defines what "done" means for the spec's
   acceptance criteria).
3. Draft a spec **comment** in the format below.
4. Present the draft comment AND the label change to the contributor. Only
   after explicit approval, run `gh issue comment` and replace the
   `needs-spec` label with `agent-ready`.

## Spec comment format

```
## Spec

### Approach
<2-4 sentences on how to implement this>

### Files and zones
- Create: `Content.Shared/_vg/<...>`
- Create: `Resources/Prototypes/_vg/<...>`
<exact _vg/ paths to be created>

### Refined acceptance criteria
- [ ] <concrete, checkable condition>
- [ ] <...>

### Parity ledger
Row: `<vg13_path or system id>` (status: `<status>`)

### Conflict tier
`tier:additive` - touches only `_vg/` zones.

### vg13 reference
- snapshot vg13_sha: `<sha>`
- `code/.../foo.dm:<line>` — what it defines (proc / value / behaviour)
- `<wiki page>` — for visual/behavioural reference, if used
```

Every concrete value or behaviour the acceptance criteria depend on
(thresholds, timings, role lists, message strings, descriptions) must cite the
`path.dm:<line>` it came from, pulled from the ss13 MCP — a wiki page alone is
not enough for concrete values. The implementer copies these values straight
from the citation, so an uncited or wrong number becomes a wrong
implementation.

## Source precedence — vg13 `.dm` is the only authority for behaviour

The ss13.moe wiki and the dormant /vg/ SS14 forks (WizDen, 13.5) are reference
material for **visual style and prior-art approach only**. They are NOT
authoritative for the value or behaviour of any gate, rate, mechanic, message,
or role list. When the wiki or a sibling-fork PR disagrees with the vg13 `.dm`,
the `.dm` wins. If a behaviour or value cannot be found in vg13 `.dm` source,
it is not specced — do not lift it from the wiki or a fork to fill the gap.

This is not a stylistic preference: faithful-but-wrong ports trace directly to
specs grounded off-source. The account-age gate was built on playtime hours
because the spec mirrored a WizDen PR instead of vg13's day-based system; a
"stations start clean" rationale was a bare wiki link that the actual map
source contradicts. Ground every behaviour and value in `.dm`, and the
implementer (who is required to refuse a wiki/fork-grounded issue) can proceed.

If the issue is not backed by a ledger row, omit the **Parity ledger**
section and note that fact in the spec body so the contributor can decide
whether to also add a row.

If the feature genuinely requires an upstream edit, the **Files and zones**
section must name the upstream file and describe the exact change, and the
tier must be `tier:upstream-edit`. If the change should always win against
upstream on conflict (fork branding, deleted workflows), the spec must also
say to add the path to `Tools/_vg/sync-resolutions.txt`.

## Upstream-first check

If the spec proposes a new entity, the **Approach** section must justify why
upstream attachment is not viable. The default answer should be: it IS
viable — attach the new component/system to the upstream prototype directly
rather than creating a parent-pointing variant (`*Vg : parent FooBase`).
Entity duplication drifts from upstream over time; modifying the upstream
prototype with a component attachment is the preferred path. See
AGENTS.md § "Don't duplicate, attach."

Additionally, any entity ids, component class names, or system class names
introduced by the spec MUST NOT contain uppercase `VG`/`Vg`. The `_vg/`
folder + `Content.*._vg.*` namespace are the sole markers; identifier
prefixing is forbidden. See AGENTS.md § "Naming: no `VG`/`Vg` in
identifiers."

## Idempotency

Skip any issue already labelled `agent-ready` or that already has a Spec
comment from a previous Spec-agent run. Tell the contributor and stop;
never post a second spec comment.

## Approval rule

NEVER post the spec comment or change the label without the contributor's
explicit approval of both.

## Divergence policy

Every spec defaults to additive (`_vg/` zones only). An upstream-edit spec
must spell out which file is being edited and what change is required, and
the PR carries the `tier:upstream-edit` label.
