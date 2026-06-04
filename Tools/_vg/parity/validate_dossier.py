#!/usr/bin/env python
"""Pre-flight validation for vg13->vg14 parity dossiers before they are filed as issues.

The parity catalog lives in GitHub Issues + a Projects v2 board, NOT in committed files.
This validator checks a dossier's markdown *body* (the text that becomes the issue body)
so every filed unit/role issue carries the immutable vg13 evidence the scheme requires.

Mutable status (Presence / Reachability / Fidelity / coverage / tier / domain) lives in
board fields and is intentionally NOT checked here — that split is what keeps the catalog
conflict-free, so a stray status line in the body is ignored rather than validated.

Usage:
    python validate_dossier.py <body.md> [<body.md> ...] [--kind unit|role]

Kind is auto-detected from the path (a "/roles/" segment => role) unless --kind is given.
Exit code is 1 if any file has errors, else 0. Warnings never fail.
"""
import re
import sys

CITATION_RE = re.compile(r"[\w./\\-]+\.dm:\d+")
MAX_CAPABILITIES = 12


def _value(text, label):
    """Return the trimmed value after a `**Label:**` or `Label:` line, else None.

    Handles bold markdown like ``**Anchor path(s):** code/...`` and list items like
    ``- **Anchor path(s):** code/...``.
    """
    m = re.search(
        r"(?im)^(?:[-*\s]+)?[*_]*" + re.escape(label) + r"[*_]*:\s*[*_]*\s*(.+?)\s*$",
        text,
    )
    return m.group(1).strip() if m else None


def _has_heading(text, name):
    # Use (\s|$) instead of \b so names ending in ')' (e.g. "Objective(s)") match.
    return re.search(r"(?im)^#{1,3}\s+" + re.escape(name) + r"(\s|$)", text) is not None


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
    """A unit issue body = immutable vg13 evidence. Status is a board field, not here."""
    errors, warnings = [], []

    if not re.search(r"(?m)^#\s+\S", text):
        errors.append("missing H1 title (# ...)")

    if _value(text, "Anchor path(s)") is None:
        errors.append("missing Anchor path(s) field")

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

    if not _has_heading(text, "vg13 Source"):
        errors.append("missing '## vg13 Source' section")
    if not CITATION_RE.search(text):
        errors.append("no path.dm:line citation found")

    return errors, warnings


def validate_role(text):
    """A Role View body links its unit issues + cites its objective. Status is board-side."""
    errors, warnings = [], []

    if not re.search(r"(?m)^#\s+\S", text):
        errors.append("missing H1 title (# ...)")
    for name in ("References units", "Objective(s)", "Integration check"):
        if not _has_heading(text, name):
            errors.append("missing '%s' section" % name)
    if not CITATION_RE.search(text):
        errors.append("no path.dm:line citation found (objective must be cited)")

    return errors, warnings


def _kind_for(path, override):
    if override:
        return override
    return "role" if re.search(r"[\\/]roles[\\/]", path) else "unit"


def _parse_args(argv):
    """Split argv into (files, kind_override); the token after --kind is consumed."""
    files = []
    override = None
    i = 0
    while i < len(argv):
        a = argv[i]
        if a == "--kind":
            if i + 1 < len(argv):
                override = argv[i + 1]
            i += 2
            continue
        if a.startswith("--"):
            i += 1
            continue
        files.append(a)
        i += 1
    return files, override


def main(argv):
    files, override = _parse_args(argv)
    if not files:
        print("usage: validate_dossier.py <body.md> [...] [--kind unit|role]")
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
