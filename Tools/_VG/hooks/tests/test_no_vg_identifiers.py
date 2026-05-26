"""Tests for no_vg_identifiers.py hook."""


SCRIPT = "no_vg_identifiers.py"


def test_allow_write_outside_vg_subtree(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": "Content.Shared/Foo.cs",
        "content": "public class FooVGBar {}",
    })
    assert rc == 0
    assert decision is None  # allow (not under _VG/)


def test_allow_write_with_only_whitelisted_substrings(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": "Content.Shared/_VG/Foo.cs",
        "content": "namespace Content.Shared._VG.Foo;\npublic class FooSystem {} // vg13 reference",
    })
    assert rc == 0
    assert decision is None


def test_deny_write_with_uppercase_vg_class_name(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": "Content.Shared/_VG/Foo.cs",
        "content": "namespace Content.Shared._VG.Foo;\npublic class FooVG {}",
    })
    assert rc == 0
    assert decision == "deny"


def test_deny_write_with_capitalized_vg_class_name(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": "Content.Shared/_VG/Foo.cs",
        "content": "namespace Content.Shared._VG.Foo;\npublic class FooVgComponent {}",
    })
    assert rc == 0
    assert decision == "deny"


def test_deny_yaml_with_uppercase_vg_entity_id(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": "Resources/Prototypes/_VG/Catalog/Beakers.yml",
        "content": "- type: entity\n  id: BeakerVG\n  parent: Beaker\n",
    })
    assert rc == 0
    assert decision == "deny"


def test_allow_lowercase_vg_prefix(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": "Resources/Prototypes/_VG/Catalog/Beakers.yml",
        "content": "- type: entity\n  id: vg_beaker_special\n  parent: Beaker\n",
    })
    assert rc == 0
    assert decision is None


def test_bypass_via_allow_vg_comment(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": "Content.Shared/_VG/Foo.cs",
        "content": "namespace Content.Shared._VG.Foo;\npublic class FooVG {} // allow-vg: required for upstream interop",
    })
    assert rc == 0
    assert decision is None


def test_edit_only_flags_new_string_not_old(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Edit", {
        "file_path": "Content.Shared/_VG/Foo.cs",
        "old_string": "public class FooVG {}",
        "new_string": "public class Foo {}",
        "replace_all": False,
    })
    assert rc == 0
    assert decision is None  # removing VG is fine


def test_edit_introducing_new_vg_blocked(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Edit", {
        "file_path": "Content.Shared/_VG/Foo.cs",
        "old_string": "public class Foo {}",
        "new_string": "public class FooVG {}",
        "replace_all": False,
    })
    assert rc == 0
    assert decision == "deny"


def test_ignores_non_target_extensions(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": "Content.Shared/_VG/README.md",
        "content": "This module is called FooVG in legacy docs.",
    })
    assert rc == 0
    assert decision is None  # .md not in scope


def test_deny_leading_vg_class_name(run_hook):
    """Regression: identifiers starting with VG (e.g., VGChemDispenser) must be caught."""
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": "Content.Shared/_VG/Chemistry/VGChemDispenserEnergyComponent.cs",
        "content": "namespace Content.Shared._VG.Chemistry;\npublic sealed class VGChemDispenserEnergyComponent {}",
    })
    assert rc == 0
    assert decision == "deny"


def test_deny_leading_vg_lowercase_g(run_hook):
    """Regression: identifiers starting with Vg (capitalized) must be caught."""
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": "Content.Shared/_VG/Foo.cs",
        "content": "namespace Content.Shared._VG.Foo;\npublic class VgSystem {}",
    })
    assert rc == 0
    assert decision == "deny"


def test_deny_yaml_leading_vg_entity_id(run_hook):
    """Regression: YAML entity id like VGBeaker (uppercase-start) must be caught."""
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": "Resources/Prototypes/_VG/Catalog/Things.yml",
        "content": "- type: entity\n  id: VGBeaker\n  parent: Beaker\n",
    })
    assert rc == 0
    assert decision == "deny"
