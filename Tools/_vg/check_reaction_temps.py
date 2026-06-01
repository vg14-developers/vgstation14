#!/usr/bin/env python3
"""vgstation14 - CI check: reaction-temperature Celsius->Kelvin conversions.

vg13 reaction `required_temp` values are Celsius; SS14 `minTemp`/`maxTemp` are
Kelvin. A raw Celsius number pasted as Kelvin gates nothing near room
temperature (the PR #189 class of bug, where a 40 C gate shipped as 313 K on
the wrong reaction). This check requires every `minTemp`/`maxTemp` in a `_vg/`
reaction prototype to carry a `# <C> C` annotation recording its source Celsius
value, and verifies `kelvin == round(C + 273.15)`.

Run from the repo root:  python3 Tools/_vg/check_reaction_temps.py [root]
Exit 0 if every annotated conversion is consistent, 1 otherwise.
"""
import math
import re
import sys
from pathlib import Path

REACTIONS_GLOB = "Resources/Prototypes/_vg/**/*.yml"
# A reaction prototype: a `type: reaction` tag, tolerant of YAML whitespace
# (`- type:   reaction`). Case-sensitive on purpose - SS14's serializer is.
REACTION_RE = re.compile(r"(?m)^\s*-?\s*type:\s*reaction\b")
TEMP_RE = re.compile(r"^\s*(minTemp|maxTemp)\s*:\s*(-?\d+(?:\.\d+)?)\s*(.*)$")
# A Celsius source token in the trailing comment: `40 C`, `40 °C`, `40 Celsius`.
# Anchored only by the comment slice below, so prose like `# gate at 40 C` works.
CELSIUS_RE = re.compile(r"(-?\d+(?:\.\d+)?)\s*(?:°\s*)?C(?:elsius)?\b")


def k_from_c(celsius):
    """Celsius -> Kelvin, rounded half-up, matching docs (K = round(C + 273.15))."""
    return int(math.floor(celsius + 273.15 + 0.5))


def check_file(path):
    """Return a list of error strings for one reaction-prototype file."""
    errors = []
    text = path.read_text(encoding="utf-8")
    # Only reaction prototypes use Celsius-sourced temps; skip everything else
    # so a non-reaction `minTemp` (a different unit) is not falsely flagged.
    if not REACTION_RE.search(text):
        return errors
    for lineno, line in enumerate(text.splitlines(), start=1):
        m = TEMP_RE.match(line)
        if not m:
            continue
        key, kelvin_str, rest = m.group(1), m.group(2), m.group(3)
        kelvin = float(kelvin_str)
        hash_idx = rest.find("#")
        comment = rest[hash_idx:] if hash_idx != -1 else ""
        celsius_matches = CELSIUS_RE.findall(comment)
        if not celsius_matches:
            errors.append(
                f"{path}:{lineno}: {key} {kelvin_str} has no '# <C> C' source "
                f"annotation. vg13 required_temp is Celsius - record the source "
                f"value, e.g. `{key}: {kelvin_str} # 40 C`."
            )
            continue
        if len(celsius_matches) > 1:
            errors.append(
                f"{path}:{lineno}: {key} {kelvin_str} has an ambiguous Celsius "
                f"annotation ({len(celsius_matches)} values: "
                f"{', '.join(celsius_matches)}). Leave exactly one '# <C> C'."
            )
            continue
        celsius = float(celsius_matches[0])
        expected = k_from_c(celsius)
        if abs(kelvin - expected) > 0.5:
            errors.append(
                f"{path}:{lineno}: {key} is {kelvin_str} K but {celsius} C "
                f"converts to {expected} K (K = round(C + 273.15)). Fix the "
                f"value or the annotation."
            )
    return errors


def main(argv=None):
    argv = argv if argv is not None else sys.argv[1:]
    root = Path(argv[0]) if argv else Path(".")
    files = sorted(root.glob(REACTIONS_GLOB))
    errors = []
    for path in files:
        errors.extend(check_file(path))
    if errors:
        print("Reaction-temperature check FAILED:\n")
        for e in errors:
            print("  " + e)
        print(
            f"\n{len(errors)} problem(s). See docs/vg/agents/work-item.md "
            "(Unit and tick conversion)."
        )
        return 1
    print(
        f"Reaction-temperature check passed "
        f"({len(files)} _vg reaction prototype file(s) scanned)."
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
