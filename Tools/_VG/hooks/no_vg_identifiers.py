#!/usr/bin/env python3
"""vgstation14 - PreToolUse guard blocking new uppercase VG/Vg identifiers.

Wired into .claude/settings.json as a Write/Edit PreToolUse hook. Reads the
raw hook payload on stdin and denies Write/Edit operations on .cs/.yml/.yaml
files under any _VG/ subtree if the new content introduces an identifier
containing 'VG' or 'Vg' (uppercase). The folder/namespace marker `_VG` and the
substrings `vg13`, `vg14`, `Tools/_VG` are whitelisted.

Bypass: include `# allow-vg: <reason>` (or `// allow-vg: <reason>` in C#)
on the same line as the offending identifier.
"""
import json
import re
import sys

SCOPED_EXTENSIONS = (".cs", ".yml", ".yaml")
SCOPED_PATH_MARKER = "_VG/"

# Match any identifier token; VG/Vg substring check is done in scan_lines.
IDENT_RE = re.compile(r"\b[A-Za-z_]\w*\b")

# Substrings that are NOT identifiers - strip them before scanning.
WHITELIST_SUBSTRINGS = ("_VG", "vg13", "vg14", "Tools/_VG")

BYPASS_RE = re.compile(r"(?:#|//)\s*allow-vg:")

REASON_TEMPLATE = """\
Blocked: new uppercase VG/Vg identifiers are not allowed in vgstation14.
File: {path}
Offending identifiers: {idents}

Rule (AGENTS.md): Entity IDs, component/system class names, prefab IDs, and
YAML ids should not carry a vg-style prefix at all. The `_VG/` folder and
`Content.*._VG.*` namespace are the sole markers of vg-divergent content. If
a prefix is truly unavoidable, use lowercase `vg`. Uppercase `VG`/`Vg` in
identifiers is forbidden.

Bypass (use only with a real reason): append `# allow-vg: <reason>` (or
`// allow-vg:` in C#) on the same line as the identifier."""


def deny(reason):
    json.dump({"hookSpecificOutput": {
        "hookEventName": "PreToolUse",
        "permissionDecision": "deny",
        "permissionDecisionReason": reason,
    }}, sys.stdout)
    sys.exit(0)


def scan_lines(text):
    """Yield (lineno, identifier) for each non-whitelisted, non-bypassed VG/Vg identifier."""
    for lineno, line in enumerate(text.splitlines(), start=1):
        if BYPASS_RE.search(line):
            continue
        scrubbed = line
        for sub in WHITELIST_SUBSTRINGS:
            scrubbed = scrubbed.replace(sub, "")
        for match in IDENT_RE.finditer(scrubbed):
            ident = match.group(0)
            if "VG" in ident or "Vg" in ident:
                yield lineno, ident


def in_scope(path):
    if not path:
        return False
    p = path.replace("\\", "/")
    if SCOPED_PATH_MARKER not in p:
        return False
    return p.endswith(SCOPED_EXTENSIONS)


def main():
    try:
        payload = json.loads(sys.stdin.read())
    except json.JSONDecodeError:
        sys.exit(0)
    tool_name = payload.get("tool_name", "")
    tool_input = payload.get("tool_input", {}) or {}
    path = tool_input.get("file_path", "")
    if not in_scope(path):
        sys.exit(0)

    if tool_name == "Write":
        text = tool_input.get("content", "") or ""
    elif tool_name == "Edit":
        # Only scan the new_string - removing a VG identifier should never be blocked.
        text = tool_input.get("new_string", "") or ""
    else:
        sys.exit(0)

    offenders = list(scan_lines(text))
    if offenders:
        idents = sorted({ident for _, ident in offenders})
        deny(REASON_TEMPLATE.format(path=path, idents=", ".join(idents)))
    sys.exit(0)


if __name__ == "__main__":
    main()
