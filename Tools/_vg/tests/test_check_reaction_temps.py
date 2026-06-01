"""Tests for check_reaction_temps.py (the `vg: Reaction temps` CI check)."""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import check_reaction_temps as crt  # noqa: E402


def _reaction(temp_line):
    return (
        "- type: reaction\n"
        "  id: Test\n"
        "  reactants:\n"
        "    Water:\n"
        "      amount: 1\n"
        "  products:\n"
        "    Test: 1\n"
        f"  {temp_line}\n"
    )


def _write(tmp_path, name, text):
    # Files must live under the REACTIONS_GLOB the checker scans.
    target = tmp_path / "Resources" / "Prototypes" / "_vg" / "Recipes" / name
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(text, encoding="utf-8")
    return target


def test_good_mintemp(tmp_path):
    _write(tmp_path, "a.yml", _reaction("minTemp: 313 # 40 C"))
    assert crt.main([str(tmp_path)]) == 0


def test_good_maxtemp(tmp_path):
    _write(tmp_path, "a.yml", _reaction("maxTemp: 313 # 40 C"))
    assert crt.main([str(tmp_path)]) == 0


def test_bad_conversion(tmp_path):
    _write(tmp_path, "a.yml", _reaction("minTemp: 300 # 40 C"))
    assert crt.main([str(tmp_path)]) == 1


def test_missing_annotation(tmp_path):
    _write(tmp_path, "a.yml", _reaction("minTemp: 313"))
    assert crt.main([str(tmp_path)]) == 1


def test_prose_annotation_ok(tmp_path):
    _write(tmp_path, "a.yml", _reaction("minTemp: 313 # gate at 40 C for safety"))
    assert crt.main([str(tmp_path)]) == 0


def test_celsius_word_annotation_ok(tmp_path):
    _write(tmp_path, "a.yml", _reaction("minTemp: 313 # 40 Celsius"))
    assert crt.main([str(tmp_path)]) == 0


def test_ambiguous_annotation_rejected(tmp_path):
    _write(tmp_path, "a.yml", _reaction("minTemp: 313 # was 0 C, now 40 C"))
    assert crt.main([str(tmp_path)]) == 1


def test_negative_celsius(tmp_path):
    _write(tmp_path, "a.yml", _reaction("minTemp: 173 # -100 C"))
    assert crt.main([str(tmp_path)]) == 0


def test_float_celsius(tmp_path):
    _write(tmp_path, "a.yml", _reaction("minTemp: 310 # 36.85 C"))
    assert crt.main([str(tmp_path)]) == 0


def test_round_half_up_boundary(tmp_path):
    # 0.5 C -> 273.65 -> round half up -> 274
    _write(tmp_path, "a.yml", _reaction("minTemp: 274 # 0.5 C"))
    assert crt.main([str(tmp_path)]) == 0


def test_whitespace_type_tag_is_scanned(tmp_path):
    # `type:    reaction` (multi-space, valid YAML) must still be recognized,
    # so a bad conversion inside it is caught rather than silently skipped.
    text = "- type:    reaction\n  id: Test\n  minTemp: 999 # 40 C\n"
    _write(tmp_path, "a.yml", text)
    assert crt.main([str(tmp_path)]) == 1


def test_non_reaction_mintemp_ignored(tmp_path):
    # A non-reaction prototype's minTemp is a different unit; must not be flagged.
    text = "- type: someOtherProto\n  id: Foo\n  minTemp: 9999\n"
    _write(tmp_path, "a.yml", text)
    assert crt.main([str(tmp_path)]) == 0
