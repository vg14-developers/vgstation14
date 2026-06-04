import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(__file__))
import validate_dossier as vd  # noqa: E402

# Issue body = immutable vg13 evidence only. Tier/Domain/Presence/Reachability/Fidelity
# live on the Projects v2 board, so they are deliberately absent here.
VALID_UNIT = """# Spacepods

**Anchor path(s):** code/modules/spacepods/

## Core loop

Fabricate, assemble, and pilot a personal spacecraft.

## Capabilities

- [ ] Fabricate pod parts at the pod fabricator
- [ ] Assemble a pod frame
- [ ] Install equipment (weapons, cargo, tanks)
- [ ] Pilot and fly the pod

## Dependencies

- R&D fabrication

## vg13 Source

- vg13_sha: deadbeef
- code/modules/spacepods/pod_fabricator.dm:42 — fabrication
"""

VALID_ROLE = """# Cultist — Role View

## References units

- Blood Cult ritual (unit issue) — ritual system

## Objective(s)

- code/datums/gamemode/objectives/summon_narsie.dm:10 — summon Nar-Sie

## Loadout / uplink

Converted crew, no uplink.

## Integration check

Can a cult grow and summon end-to-end?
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

    def test_missing_anchor_is_error(self):
        text = VALID_UNIT.replace("**Anchor path(s):** code/modules/spacepods/", "")
        errors, _ = vd.validate_unit(text)
        self.assertTrue(any("Anchor" in e for e in errors))

    def test_missing_core_loop_is_error(self):
        text = VALID_UNIT.replace("## Core loop", "## Summary")
        errors, _ = vd.validate_unit(text)
        self.assertTrue(any("Core loop" in e for e in errors))

    def test_status_lines_in_body_are_not_validated(self):
        # Status moved to board fields; a stray status line must NOT cause an error.
        text = VALID_UNIT + "\n**Presence:** Maybe\n**Tier:** high\n"
        errors, _ = vd.validate_unit(text)
        self.assertEqual(errors, [])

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


class TestArgs(unittest.TestCase):
    def test_kind_flag_value_not_treated_as_file(self):
        files, override = vd._parse_args(["units/x.md", "--kind", "role"])
        self.assertEqual(files, ["units/x.md"])
        self.assertEqual(override, "role")

    def test_no_kind_flag_defaults_to_none(self):
        files, override = vd._parse_args(["a.md", "b.md"])
        self.assertEqual(files, ["a.md", "b.md"])
        self.assertIsNone(override)


if __name__ == "__main__":
    unittest.main()
