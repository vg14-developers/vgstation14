# Parity-Scheme Pilot Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Validate the system-catalog parity scheme (`docs/vg/parity-scheme.md`) by seeding the catalog with three real unit dossiers + one Role View, backed by a schema validator, so the dossier format and triple-status model are proven before scaling.

**Architecture:** A `docs/vg/parity/` catalog tree holds markdown dossiers authored from a fixed template. A small stdlib-Python validator (`Tools/_vg/parity/validate_dossier.py`) machine-checks each dossier against the schema and the pilot success criteria (required sections, decidable triple-status, ≥1 real `path.dm:line` citation, capability count guard). Dossiers are grounded in vg13 source via the ss13 MCP. GitHub-issue creation is a single, human-gated proof step at the end — the executing agent does not auto-file issues.

**Tech Stack:** Markdown (dossiers/templates), Python 3 stdlib (`re`, `unittest`) for the validator, the ss13 MCP server (`snapshot_info`, `find_proc`, `find_var`, `get_type`, `read_file`) for citations, `gh` CLI (gated) for the proof issue.

**Source-of-truth paths (verified on disk, 2026-06-03):**
- Spacepods unit → `code/modules/spacepods/` (`pod_fabricator.dm`, `construction.dm`, `equipment.dm`, `parts.dm`, `spacepods.dm`, `actions.dm`)
- Chemistry unit → `code/modules/reagents/` (`Chemistry-Holder.dm`, `Chemistry-Reagents.dm`, `Chemistry-Recipes.dm`, `Chemistry-Readme.dm`, dispensers/grenades under subfolders)
- Blood Cult unit → `code/datums/gamemode/factions/bloodcult/` (`_README_.dm`, `bloodcult_runes.dm`, `bloodcult_rituals.dm`, `bloodcult_narsie.dm`, `bloodcult_mobs_and_constructs.dm`, `bloodcult_spells.dm`, `bloodcult_items.dm`) + `code/game/objects/items/soulstone.dm`
- Cultist Role View → role datum `code/datums/gamemode/role/cultist.dm`, objective `code/datums/gamemode/objectives/summon_narsie.dm`, references the Blood Cult unit

vg13 source checkout: `C:\Users\tsear\Desktop\Coding\vgstation13`. Run all repo commands from the worktree root `C:\Users\tsear\Desktop\Coding\vgstation14\.claude\worktrees\enchanted-whistling-biscuit`.

---

## File Structure

| File | Responsibility |
|---|---|
| `docs/vg/parity/README.md` | Catalog index + "how to add a unit/role" pointer to the scheme + validator |
| `docs/vg/parity/templates/unit-dossier.md` | Canonical unit dossier skeleton (the schema, as fillable markdown) |
| `docs/vg/parity/templates/role-view.md` | Canonical Role View skeleton |
| `docs/vg/parity/units/spacepods.md` | Filled Spacepods dossier (orphan unit) |
| `docs/vg/parity/units/chemistry.md` | Filled Chemistry dossier (shared multi-role system) |
| `docs/vg/parity/units/blood-cult.md` | Filled Blood Cult dossier (folder-anchored, scattered) |
| `docs/vg/parity/roles/cultist.md` | Filled Cultist Role View |
| `Tools/_vg/parity/validate_dossier.py` | Schema/criteria validator (pure functions + CLI) |
| `Tools/_vg/parity/test_validate_dossier.py` | unittest suite for the validator |
| `docs/vg/parity-scheme.md` | (Modify) link the catalog + close relevant open questions |

---

## Task 1: Scaffold the catalog + MCP preflight

**Files:**
- Create: `docs/vg/parity/README.md`
- Create (dir): `docs/vg/parity/{templates,units,roles}/`, `Tools/_vg/parity/`

- [ ] **Step 1: Confirm the ss13 MCP is available and capture the vg13 SHA**

Call MCP tool `mcp__ss13__snapshot_info`. Expected: returns a snapshot including a `vg13_sha` (a commit hash). Record that SHA — every dossier's `## vg13 Source` block uses it. If the tool errors with "not set up", call `mcp__ss13__setup` first, then retry `snapshot_info`.

- [ ] **Step 2: Confirm the vg13 source checkout is present**

Run: `ls "C:/Users/tsear/Desktop/Coding/vgstation13/code/modules/spacepods/pod_fabricator.dm"`
Expected: the path prints (file exists). If not, stop and report — the source checkout is required.

- [ ] **Step 3: Create the catalog README**

Create `docs/vg/parity/README.md`:

```markdown
# vg13→vg14 Parity Catalog

This directory is the working catalog for the **system-catalog parity scheme**
(see [`../parity-scheme.md`](../parity-scheme.md)).

- `units/` — one dossier per **content system** (the parity unit). Each tracks a
  self-contained interaction loop with a triple status
  (Presence / Reachability / Fidelity).
- `roles/` — **Role Views**: thin overlays that reference unit dossiers and add the
  end-to-end "felt identity" check.
- `templates/` — the canonical skeletons. Copy these when adding a unit or role.

## Adding a unit or role

1. Copy the matching template from `templates/`.
2. Fill every field. Ground each capability in vg13 source as `path.dm:line`,
   pulled live from the ss13 MCP (never from memory).
3. Validate it:
   `python Tools/_vg/parity/validate_dossier.py docs/vg/parity/units/<name>.md`
   (Role Views: add `--kind role`.)
4. A dossier must pass with no errors before it becomes a tracking issue.

This catalog is the pilot seed; the spec's "Open questions" cover whether the
canonical home stays here or moves fully into GitHub issues.
```

- [ ] **Step 4: Commit**

```bash
git add docs/vg/parity/README.md
git commit -m "docs(parity): scaffold parity catalog directory"
```

---

## Task 2: Author the dossier templates

**Files:**
- Create: `docs/vg/parity/templates/unit-dossier.md`
- Create: `docs/vg/parity/templates/role-view.md`

- [ ] **Step 1: Create the unit dossier template**

Create `docs/vg/parity/templates/unit-dossier.md`:

```markdown
# <Unit name>

**Tier:** <1 | 2 | 3>
**Domain tag(s):** <engineering | medical | science | service | cargo | security | command | antagonist | world/orphan | cross-cutting>
**Anchor path(s):** <code/modules/<x>/ ...>
**Touched-by roles:** <0..n role names — metadata only, never the index>

## Core loop

<1–3 sentences: the verb-phrase a player would use ("fly a pod", "synthesise a reagent").>

## Capabilities

<One checklist line per named sub-loop. Keep it behavioural, not per-atom. Aim ≤ ~12.>

- [ ] <capability 1>
- [ ] <capability 2>

## Dependencies

<Other units this needs to function (dependency closure), or "none".>

## Status

- **Presence:** <Absent | Partial (k/n capabilities) | Present>
- **Reachability:** <Unreachable | Admin-only | In-round>
- **Fidelity:** <Faithful | Divergent | Reimagined>

## vg13 Source

- vg13_sha: <from snapshot_info>
- <code/path/file.dm:123> — <which capability this grounds>
```

- [ ] **Step 2: Create the Role View template**

Create `docs/vg/parity/templates/role-view.md`:

```markdown
# <Role name> — Role View

**Archetype:** <one of the Appendix A archetypes>

## References units

- <link to docs/vg/parity/units/<unit>.md> — <why this role draws on it>

## Objective(s)

- <code/datums/gamemode/objectives/<x>.dm:123> — <win condition>

## Loadout / uplink

<access + kit summary>

## Integration check

<Can a normal round of this role be played faithfully end-to-end? What's the gap the
unit statuses alone don't capture?>

## Rolled-up status

<Derived from referenced units + the integration check.>
```

- [ ] **Step 3: Commit**

```bash
git add docs/vg/parity/templates/unit-dossier.md docs/vg/parity/templates/role-view.md
git commit -m "docs(parity): add unit and role-view dossier templates"
```

---

## Task 3: Build the dossier validator (TDD)

**Files:**
- Create: `Tools/_vg/parity/validate_dossier.py`
- Test: `Tools/_vg/parity/test_validate_dossier.py`

- [ ] **Step 1: Write the failing tests**

Create `Tools/_vg/parity/test_validate_dossier.py`:

```python
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(__file__))
import validate_dossier as vd  # noqa: E402

VALID_UNIT = """# Spacepods

**Tier:** 1
**Domain tag(s):** engineering / world/orphan
**Anchor path(s):** code/modules/spacepods/
**Touched-by roles:** anyone

## Core loop

Fabricate, assemble, and pilot a personal spacecraft.

## Capabilities

- [ ] Fabricate pod parts at the pod fabricator
- [ ] Assemble a pod frame
- [ ] Install equipment (weapons, cargo, tanks)
- [ ] Pilot and fly the pod

## Dependencies

- R&D fabrication

## Status

- **Presence:** Absent
- **Reachability:** Unreachable
- **Fidelity:** Reimagined

## vg13 Source

- vg13_sha: deadbeef
- code/modules/spacepods/pod_fabricator.dm:42 — fabrication
"""

VALID_ROLE = """# Cultist — Role View

**Archetype:** Conversion factions

## References units

- docs/vg/parity/units/blood-cult.md — ritual system

## Objective(s)

- code/datums/gamemode/objectives/summon_narsie.dm:10 — summon Nar-Sie

## Loadout / uplink

Converted crew, no uplink.

## Integration check

Can a cult grow and summon end-to-end?

## Rolled-up status

Blocked on Blood Cult unit.
"""


class TestUnit(unittest.TestCase):
    def test_valid_unit_has_no_errors(self):
        errors, _ = vd.validate_unit(VALID_UNIT)
        self.assertEqual(errors, [])

    def test_missing_vg13_source_is_error(self):
        text = VALID_UNIT.replace("## vg13 Source", "## Notes")
        errors, _ = vd.validate_unit(text)
        self.assertTrue(any("vg13 Source" in e for e in errors))

    def test_missing_citation_is_error(self):
        text = VALID_UNIT.replace(
            "code/modules/spacepods/pod_fabricator.dm:42 — fabrication",
            "see the fabricator file",
        )
        errors, _ = vd.validate_unit(text)
        self.assertTrue(any("citation" in e.lower() for e in errors))

    def test_bad_presence_value_is_error(self):
        text = VALID_UNIT.replace("**Presence:** Absent", "**Presence:** Maybe")
        errors, _ = vd.validate_unit(text)
        self.assertTrue(any("Presence" in e for e in errors))

    def test_bad_tier_is_error(self):
        text = VALID_UNIT.replace("**Tier:** 1", "**Tier:** high")
        errors, _ = vd.validate_unit(text)
        self.assertTrue(any("Tier" in e for e in errors))

    def test_too_many_capabilities_warns_not_errors(self):
        extra = "\n".join("- [ ] cap %d" % i for i in range(20))
        text = VALID_UNIT.replace("- [ ] Pilot and fly the pod", extra)
        errors, warnings = vd.validate_unit(text)
        self.assertEqual(errors, [])
        self.assertTrue(any("capabilit" in w.lower() for w in warnings))

    def test_no_capabilities_is_error(self):
        text = VALID_UNIT.replace("- [ ] Fabricate pod parts at the pod fabricator", "") \
            .replace("- [ ] Assemble a pod frame", "") \
            .replace("- [ ] Install equipment (weapons, cargo, tanks)", "") \
            .replace("- [ ] Pilot and fly the pod", "")
        errors, _ = vd.validate_unit(text)
        self.assertTrue(any("capabilit" in e.lower() for e in errors))


class TestRole(unittest.TestCase):
    def test_valid_role_has_no_errors(self):
        errors, _ = vd.validate_role(VALID_ROLE)
        self.assertEqual(errors, [])

    def test_role_missing_integration_check_is_error(self):
        text = VALID_ROLE.replace("## Integration check", "## Misc")
        errors, _ = vd.validate_role(text)
        self.assertTrue(any("Integration check" in e for e in errors))

    def test_role_missing_objective_citation_is_error(self):
        text = VALID_ROLE.replace(
            "code/datums/gamemode/objectives/summon_narsie.dm:10 — summon Nar-Sie",
            "summon Nar-Sie",
        )
        errors, _ = vd.validate_role(text)
        self.assertTrue(any("citation" in e.lower() for e in errors))


if __name__ == "__main__":
    unittest.main()
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `python Tools/_vg/parity/test_validate_dossier.py -v`
Expected: FAIL — `ModuleNotFoundError: No module named 'validate_dossier'` (the module doesn't exist yet).

- [ ] **Step 3: Implement the validator**

Create `Tools/_vg/parity/validate_dossier.py`:

```python
#!/usr/bin/env python
"""Validate vg13->vg14 parity dossiers against the system-catalog schema.

Usage:
    python validate_dossier.py <file.md> [<file.md> ...] [--kind unit|role]

Kind is auto-detected from the path (a "/roles/" segment => role) unless --kind
is given. Exit code is 1 if any file has errors, else 0. Warnings never fail.
"""
import re
import sys

CITATION_RE = re.compile(r"[\w./\\-]+\.dm:\d+")
PRESENCE = {"Absent", "Partial", "Present"}
REACH = {"Unreachable", "Admin-only", "In-round"}
FIDELITY = {"Faithful", "Divergent", "Reimagined"}
MAX_CAPABILITIES = 12


def _value(text, label):
    """Return the trimmed value after a `**Label:**` or `Label:` line, else None."""
    m = re.search(
        r"(?im)^\**" + re.escape(label) + r"\**\s*:\s*(.+?)\s*$", text
    )
    return m.group(1).strip() if m else None

def _first_token(value):
    return value.split()[0].strip("`*_") if value else value

def _has_heading(text, name):
    return re.search(r"(?im)^#{1,3}\s+" + re.escape(name) + r"\b", text) is not None

def _capability_lines(text):
    """List items between the Capabilities heading and the next heading."""
    lines = text.splitlines()
    start = None
    for i, ln in enumerate(lines):
        if re.match(r"(?i)^#{1,3}\s+Capabilities\b", ln):
            start = i + 1
            break
    if start is None:
        return None  # section missing entirely
    caps = []
    for ln in lines[start:]:
        if re.match(r"^#{1,3}\s+\S", ln):
            break
        if re.match(r"^\s*[-*]\s+\S", ln):
            caps.append(ln.strip())
    return caps


def validate_unit(text):
    errors, warnings = [], []

    if not re.search(r"(?m)^#\s+\S", text):
        errors.append("missing H1 title (# ...)")

    tier = _value(text, "Tier")
    if tier is None or _first_token(tier) not in {"1", "2", "3"}:
        errors.append("Tier must be 1, 2, or 3 (got %r)" % tier)

    for label in ("Domain tag(s)", "Anchor path(s)"):
        if _value(text, label) is None:
            errors.append("missing %s field" % label)

    if not _has_heading(text, "Core loop"):
        errors.append("missing Core loop section")

    caps = _capability_lines(text)
    if caps is None:
        errors.append("missing Capabilities section")
    elif len(caps) == 0:
        errors.append("no capabilities listed")
    elif len(caps) > MAX_CAPABILITIES:
        warnings.append(
            "%d capabilities (> %d) — is this still one behavioural unit, or a ledger?"
            % (len(caps), MAX_CAPABILITIES)
        )

    for label, allowed in (("Presence", PRESENCE), ("Reachability", REACH),
                           ("Fidelity", FIDELITY)):
        val = _value(text, label)
        if val is None:
            errors.append("missing %s status" % label)
        elif _first_token(val) not in allowed:
            errors.append(
                "%s must be one of %s (got %r)"
                % (label, " / ".join(sorted(allowed)), val)
            )

    if not _has_heading(text, "vg13 Source"):
        errors.append("missing '## vg13 Source' section")
    if not CITATION_RE.search(text):
        errors.append("no path.dm:line citation found")

    return errors, warnings


def validate_role(text):
    errors, warnings = [], []

    if not re.search(r"(?m)^#\s+\S", text):
        errors.append("missing H1 title (# ...)")
    if _value(text, "Archetype") is None:
        errors.append("missing Archetype field")
    for name in ("References units", "Objective(s)", "Integration check",
                 "Rolled-up status"):
        if not _has_heading(text, name):
            errors.append("missing '%s' section" % name)
    if not CITATION_RE.search(text):
        errors.append("no path.dm:line citation found (objective must be cited)")

    return errors, warnings


def _kind_for(path, override):
    if override:
        return override
    return "role" if re.search(r"[\\/]roles[\\/]", path) else "unit"


def main(argv):
    files = [a for a in argv if not a.startswith("--")]
    override = None
    if "--kind" in argv:
        override = argv[argv.index("--kind") + 1]
    if not files:
        print("usage: validate_dossier.py <file.md> [...] [--kind unit|role]")
        return 2

    failed = False
    for path in files:
        with open(path, encoding="utf-8") as fh:
            text = fh.read()
        kind = _kind_for(path, override)
        errors, warnings = (validate_unit if kind == "unit" else validate_role)(text)
        for w in warnings:
            print("WARN  %s: %s" % (path, w))
        for e in errors:
            print("ERROR %s: %s" % (path, e))
        if errors:
            failed = True
        else:
            print("OK    %s (%s)" % (path, kind))
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `python Tools/_vg/parity/test_validate_dossier.py -v`
Expected: PASS — all 10 tests OK.

- [ ] **Step 5: Commit**

```bash
git add Tools/_vg/parity/validate_dossier.py Tools/_vg/parity/test_validate_dossier.py
git commit -m "feat(parity): add dossier schema validator with tests"
```

---

## Task 4: Author the Spacepods unit dossier (orphan unit)

**Files:**
- Create: `docs/vg/parity/units/spacepods.md`

This unit proves the scheme handles role-less, anyone-can-use content — the gap that killed the role-centric approach.

- [ ] **Step 1: Research capabilities and pull citations via MCP**

Read these vg13 files (on disk or via `mcp__ss13__read_file`) and use `mcp__ss13__get_type` / `mcp__ss13__find_proc` to pin exact lines:
- `code/modules/spacepods/pod_fabricator.dm` — what the fabricator builds (the fabrication loop).
- `code/modules/spacepods/construction.dm` — frame assembly steps.
- `code/modules/spacepods/equipment.dm` + `parts.dm` — installable modules (weapons, cargo, tanks, lights).
- `code/modules/spacepods/spacepods.dm` + `actions.dm` — piloting, entering/exiting, combat actions.

Derive ≤ ~12 behavioural capability lines (e.g. fabricate parts, assemble frame, install equipment, pilot/fly, pod weapons/combat, board/eject, repair/maintain). For each, record one `path.dm:line` from MCP.

- [ ] **Step 2: Write the dossier**

Copy `docs/vg/parity/templates/unit-dossier.md` to `docs/vg/parity/units/spacepods.md` and fill every field:
- **Tier:** 2 (situational but real). **Domain:** `engineering / world/orphan`. **Touched-by roles:** `anyone (ungated)`.
- **Anchor path(s):** `code/modules/spacepods/`.
- **Capabilities:** the researched list, one checkbox each, checked only where vg14 already has it (likely all unchecked).
- **Dependencies:** R&D fabrication (the pod fabricator is a lathe-style machine).
- **Status:** decide each axis from the vg14 side — search the worktree (`Resources/Prototypes`, `Content.*`) for any spacepod/pod content; if none, `Presence: Absent`, `Reachability: Unreachable`, `Fidelity: Reimagined` (SS14 will re-implement, not translate).
- **vg13 Source:** the SHA from Task 1 + every cited `path.dm:line`.

- [ ] **Step 3: Validate**

Run: `python Tools/_vg/parity/validate_dossier.py docs/vg/parity/units/spacepods.md`
Expected: `OK docs/vg/parity/units/spacepods.md (unit)` with no `ERROR` lines. If a `WARN` about capability count appears, trim to the core behavioural loops. Fix any `ERROR` and re-run until clean.

- [ ] **Step 4: Commit**

```bash
git add docs/vg/parity/units/spacepods.md
git commit -m "docs(parity): add Spacepods unit dossier"
```

---

## Task 5: Author the Chemistry unit dossier (shared multi-role system)

**Files:**
- Create: `docs/vg/parity/units/chemistry.md`

This unit proves coverage-as-capabilities on a large system used by many roles — without splitting per-reagent (the over-split trap).

- [ ] **Step 1: Research capabilities and pull citations via MCP**

Read `code/modules/reagents/Chemistry-Readme.dm` first (vg13's own description of the system), then `Chemistry-Holder.dm`, `Chemistry-Reagents.dm`, `Chemistry-Recipes.dm`, and the dispenser/grenade/master files under `code/modules/reagents/`. Pin lines with `mcp__ss13__find_proc` / `find_var` / `get_type`.

Capabilities are the **loop sub-systems**, NOT individual reagents:
chem dispenser, ChemMaster (pills/bottles/packets), reaction engine (mix-to-react), heating/temperature-gated reactions, centrifuge/separation, reagent grenades, smoke/foam delivery, sprays/patches. ≤ ~12 lines. (Track reagent breadth as ONE content-completeness line, e.g. "reagent set coverage: k/n core reagents", never per-reagent.)

- [ ] **Step 2: Write the dossier**

Copy the template to `docs/vg/parity/units/chemistry.md`:
- **Tier:** 1. **Domain:** `medical / science`. **Touched-by roles:** `Chemist, Bartender, Botanist, Doctor, Scientist, anyone with a beaker`.
- **Anchor path(s):** `code/modules/reagents/`.
- **Capabilities:** the sub-systems above + the single reagent-coverage line.
- **Status:** assess against vg14 — SS14 has an upstream chemistry system, so this is likely `Presence: Partial`, `Reachability: In-round`, `Fidelity: Divergent` (upstream, not vg13-faithful). Record the coverage fraction for Presence.
- **vg13 Source:** SHA + cited lines (include `Chemistry-Readme.dm` as the system-marker citation).

- [ ] **Step 3: Validate**

Run: `python Tools/_vg/parity/validate_dossier.py docs/vg/parity/units/chemistry.md`
Expected: `OK ... (unit)`, no `ERROR`. Resolve any error/over-count and re-run.

- [ ] **Step 4: Commit**

```bash
git add docs/vg/parity/units/chemistry.md
git commit -m "docs(parity): add Chemistry unit dossier"
```

---

## Task 6: Author the Blood Cult unit dossier (folder-anchored, scattered)

**Files:**
- Create: `docs/vg/parity/units/blood-cult.md`

This unit proves the granularity rule on a readme-bearing sub-tree whose pieces are scattered, and feeds the Cultist Role View in Task 7.

- [ ] **Step 1: Research capabilities and pull citations via MCP**

Read `code/datums/gamemode/factions/bloodcult/_README_.dm` (the system marker), then `bloodcult_runes.dm`, `bloodcult_rituals.dm`, `bloodcult_runespells.dm`, `bloodcult_narsie.dm`, `bloodcult_mobs_and_constructs.dm`, `bloodcult_spells.dm`, `bloodcult_items.dm`, and `code/game/objects/items/soulstone.dm`. Pin lines via MCP.

Capabilities (the ritual loop, ≤ ~12): scribe runes (blood/chalk), rune spells/invocations, talisman/tome use, convert/sacrifice mechanics, construct shells + soulstone capture, cult buildings/structures, the Nar-Sie summon sequence, cult communication. (The summon *win condition* belongs to the Role View's objective, but the summon *mechanic* is a capability here.)

- [ ] **Step 2: Write the dossier**

Copy the template to `docs/vg/parity/units/blood-cult.md`:
- **Tier:** 1 (headline antag system). **Domain:** `antagonist`. **Touched-by roles:** `Cultist` (link forward to the Role View).
- **Anchor path(s):** `code/datums/gamemode/factions/bloodcult/` + `code/game/objects/items/soulstone.dm`.
- **Capabilities:** the ritual sub-loops above.
- **Dependencies:** Spell system (cult subset). Note in the body that the role datum + objective are tracked by the Cultist Role View, not here.
- **Status:** assess vg14 — search the worktree for any blood-cult content; if none, `Presence: Absent`, `Reachability: Unreachable`, `Fidelity: Reimagined`. (This is a known whole-archetype hole: Conversion factions.)
- **vg13 Source:** SHA + cited lines (include `_README_.dm`).

- [ ] **Step 3: Validate**

Run: `python Tools/_vg/parity/validate_dossier.py docs/vg/parity/units/blood-cult.md`
Expected: `OK ... (unit)`, no `ERROR`.

- [ ] **Step 4: Commit**

```bash
git add docs/vg/parity/units/blood-cult.md
git commit -m "docs(parity): add Blood Cult unit dossier"
```

---

## Task 7: Author the Cultist Role View

**Files:**
- Create: `docs/vg/parity/roles/cultist.md`

Proves the secondary lens earns its place: it must add an integration check the unit statuses alone don't capture.

- [ ] **Step 1: Pull the role datum + objective citations via MCP**

Read `code/datums/gamemode/role/cultist.dm` (greeting, antag flags, conversion entry) and `code/datums/gamemode/objectives/summon_narsie.dm` (win condition). Pin one `path.dm:line` for the objective.

- [ ] **Step 2: Write the Role View**

Copy `docs/vg/parity/templates/role-view.md` to `docs/vg/parity/roles/cultist.md`:
- **Archetype:** `Conversion factions`.
- **References units:** link `../units/blood-cult.md` (and, if/when authored, the cult-subset Spell system unit).
- **Objective(s):** the cited `summon_narsie.dm:line`.
- **Loadout / uplink:** "no uplink; grown by converting crew (cited from `cultist.dm`)".
- **Integration check:** the thing the unit view can't see — e.g. "even at 100% Blood Cult unit parity, is the *conversion→growth→summon* round arc reachable and balanced (convert rate, counterplay by Sec/Chaplain, Nar-Sie win/lose resolution)?" Name the specific end-to-end gap.
- **Rolled-up status:** derived (blocked on Blood Cult unit = Absent).

- [ ] **Step 3: Validate**

Run: `python Tools/_vg/parity/validate_dossier.py docs/vg/parity/roles/cultist.md --kind role`
Expected: `OK ... (role)`, no `ERROR`.

- [ ] **Step 4: Commit**

```bash
git add docs/vg/parity/roles/cultist.md
git commit -m "docs(parity): add Cultist Role View"
```

---

## Task 8: Wire the catalog into the scheme + run the full validator sweep

**Files:**
- Modify: `docs/vg/parity-scheme.md` (Open questions section)

- [ ] **Step 1: Validate the whole catalog at once**

Run: `python Tools/_vg/parity/validate_dossier.py docs/vg/parity/units/spacepods.md docs/vg/parity/units/chemistry.md docs/vg/parity/units/blood-cult.md docs/vg/parity/roles/cultist.md`
Expected: four `OK` lines, zero `ERROR`. (The Role View auto-detects as `role` from its `/roles/` path.)

- [ ] **Step 2: Re-run the validator's own tests (regression)**

Run: `python Tools/_vg/parity/test_validate_dossier.py -v`
Expected: all tests PASS.

- [ ] **Step 3: Update the scheme's Open questions to reflect the pilot outcome**

In `docs/vg/parity-scheme.md`, under `## Open questions / future work`, replace the bullet:

```
- Whether to generate the initial catalog by a one-pass agent sweep over `code/modules/` +
  `code/game/` (folder → candidate unit) with the granularity rule applied, then human triage.
```

with:

```
- Scaling: generate the initial catalog by a one-pass agent sweep over `code/modules/` +
  `code/game/` (folder → candidate unit) with the granularity rule applied, then human
  triage. Pilot validated the dossier format + validator on Spacepods / Chemistry /
  Blood Cult (+ Cultist Role View) — see `docs/vg/parity/`.
```

- [ ] **Step 4: Commit**

```bash
git add docs/vg/parity-scheme.md
git commit -m "docs(parity): record pilot outcome in scheme open questions"
```

---

## Task 9 (HUMAN-GATED): Create one proof tracking issue

**Do not run this task autonomously.** Filing GitHub issues is outward-facing and the
project requires human confirmation of scope before issues/PRs. Stop and get explicit
approval before Step 2.

- [ ] **Step 1: Propose labels + draft the issue from the dossier**

Propose the label set for unit issues: `parity`, `parity:tier-2` (Spacepods), `parity:engineering`. The issue body = the contents of `docs/vg/parity/units/spacepods.md` (it already contains the `## vg13 Source` block the `require_vg13_source.py` hook checks at `gh issue create`). Present the exact `gh` command for approval:

```bash
gh issue create --repo vg14-developers/vgstation14 \
  --title "Parity unit: Spacepod fabrication & flight" \
  --label parity \
  --body-file docs/vg/parity/units/spacepods.md
```

- [ ] **Step 2: After human approval, create the issue**

Run the approved command. Expected: `gh` prints the new issue URL. If `require_vg13_source.py` rejects it, confirm the dossier's `## vg13 Source` block has at least one `path.dm:line` and retry. Do not bypass the hook.

- [ ] **Step 3: Report**

Report the issue URL and confirm the dossier→issue pipeline works. This closes the pilot: the scheme is proven end-to-end (catalog file → validator → tracking issue).

---

## Self-Review

**Spec coverage** (against `docs/vg/parity-scheme.md`):
- Tracking unit + granularity rule → exercised by Tasks 4–6 (orphan / shared / scattered cases).
- Triple status model → every unit dossier fills all three axes; validator enforces allowed values (Task 3).
- Coverage = named sub-loops not atoms → enforced by the capability-count guard (Task 3) + explicit "one content-completeness line" instruction (Task 5).
- Role Views as secondary lens → Task 7 + the integration-check requirement.
- Tiered per-unit issues → tiers assigned per dossier; issue pipeline proven in Task 9.
- Citations / `require_vg13_source` → MCP-pulled `path.dm:line` in every dossier; validated by the citation check and the hook.
- Complementary methods (wiki, dependency-closure, archetype-hole) → dependency-closure captured in dossiers; wiki/archetype-scan are catalog-scaling concerns, correctly deferred (noted in Task 8).
- Pilot success criteria → mapped 1:1 onto validator checks (≤12 caps, real citation, decidable status) + the Role View integration check.

**Placeholder scan:** the `<...>` tokens appear only inside the two *template* files (Task 2), which are intentionally fillable skeletons — not plan placeholders. Dossier citations are filled by MCP lookups (real execution steps, Tasks 4–7), not "TODO".

**Type/name consistency:** validator functions `validate_unit` / `validate_role` are defined in Task 3 Step 3 and called identically in the Task 3 tests and the CLI; `--kind role` is used consistently in Tasks 7–8; file paths match the File Structure table throughout.
