"""Tests for require_parity_checklist.py hook."""
import shlex

SCRIPT = "require_parity_checklist.py"

VALID_BODY = """\
Closes #145.

## vg13 Parity Checklist
ledger row: docs/vg/parity/ledger.yml#/obj/machinery/sleeper

| vg13 behaviour (Sleeper.dm:657)             | status | note |
| ------------------------------------------- | ------ | ---- |
| inject_chemical overdose cap 20u            | ported | cap  |
"""

NO_CHECKLIST_BODY = "Closes #145. Ports the sleeper machine from vg13."

DEFERRED_OK_BODY = """\
Closes #145.

## vg13 Parity Checklist
ledger row: docs/vg/parity/ledger.yml#/obj/machinery/sleeper

| vg13 behaviour            | status          | note |
| ------------------------- | --------------- | ---- |
| inject_chemical cap 20u   | ported          | cap  |
| RefreshParts tier unlock  | deferred (#312) | tbd  |
"""

DEFERRED_BAD_BODY = """\
Closes #145.

## vg13 Parity Checklist
ledger row: docs/vg/parity/ledger.yml#/obj/machinery/sleeper

| vg13 behaviour            | status   | note |
| ------------------------- | -------- | ---- |
| inject_chemical cap 20u   | ported   | cap  |
| RefreshParts tier unlock  | deferred | tbd  |
"""

DEFERRED_PROSE_BODY = """\
Closes #145. We deferred the upgrade system for now.

## vg13 Parity Checklist
ledger row: docs/vg/parity/ledger.yml#/obj/machinery/sleeper

| vg13 behaviour            | status | note |
| ------------------------- | ------ | ---- |
| inject_chemical cap 20u   | ported | cap  |
"""


def test_allow_non_create_subcommand(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh pr view 145 --json title,body",
    })
    assert decision is None


def test_allow_non_gh_command(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "echo 'gh pr create --title x'",
    })
    assert decision is None


def test_deny_create_without_checklist(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh pr create --title 'Foo' --body {shlex.quote(NO_CHECKLIST_BODY)}",
    })
    assert decision == "deny"


def test_deny_create_with_fill_no_body(run_hook):
    # --fill takes the body from commits; no checklist means it must be blocked.
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh pr create --fill --label tier:additive",
    })
    assert decision == "deny"


def test_allow_create_with_checklist(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh pr create --title 'Foo' --body {shlex.quote(VALID_BODY)}",
    })
    assert decision is None


def test_allow_chore_label_bypass(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh pr create --title 'Foo' --label chore --body {shlex.quote(NO_CHECKLIST_BODY)}",
    })
    assert decision is None


def test_allow_documentation_label_bypass(run_hook):
    # `documentation` is a real repo label, so this bypass actually works on
    # `gh pr create` (the abstract chore/meta/... labels do not exist yet).
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh pr create --title 'Foo' --label documentation --body {shlex.quote(NO_CHECKLIST_BODY)}",
    })
    assert decision is None


def test_allow_no_parity_checklist_label_bypass(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh pr create --title 'Foo' --label=no-parity-checklist --body {shlex.quote(NO_CHECKLIST_BODY)}",
    })
    assert decision is None


def test_allow_docs_label_bypass(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh pr create --title 'Foo' --label docs --body {shlex.quote(NO_CHECKLIST_BODY)}",
    })
    assert decision is None


def test_allow_create_with_checklist_via_body_file(run_hook, tmp_path):
    body_file = tmp_path / "body.md"
    body_file.write_text(VALID_BODY, encoding="utf-8")
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh pr create --title 'Foo' --body-file {shlex.quote(str(body_file))}",
    })
    assert decision is None


def test_allow_mention_in_shell_comment(run_hook):
    # `#` starts a shell comment; the mention after it is not a real invocation.
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "ls # gh pr create --body foo",
    })
    assert decision is None


def test_allow_mention_as_echo_arg(run_hook):
    # `gh` is not in command position (it is an argument to echo).
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "echo gh pr create",
    })
    assert decision is None


def test_allow_mention_as_grep_arg(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "git log --grep gh pr create",
    })
    assert decision is None


def test_deny_create_after_operator(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"cd repo && gh pr create --title 'Foo' --body {shlex.quote(NO_CHECKLIST_BODY)}",
    })
    assert decision == "deny"


def test_deny_create_wrapped_in_bash_c(run_hook):
    inner = f"gh pr create --title Foo --body {shlex.quote(NO_CHECKLIST_BODY)}"
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"bash -c {shlex.quote(inner)}",
    })
    assert decision == "deny"


def test_allow_create_wrapped_in_bash_c_with_checklist(run_hook):
    inner = f"gh pr create --title Foo --body {shlex.quote(VALID_BODY)}"
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"bash -c {shlex.quote(inner)}",
    })
    assert decision is None


def test_deny_deferred_row_without_issue(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh pr create --title 'Foo' --body {shlex.quote(DEFERRED_BAD_BODY)}",
    })
    assert decision == "deny"


def test_allow_deferred_row_with_issue(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh pr create --title 'Foo' --body {shlex.quote(DEFERRED_OK_BODY)}",
    })
    assert decision is None


def test_allow_deferred_word_only_in_prose(run_hook):
    # "deferred" in a prose sentence (not a `|` table row) must not trip the check.
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh pr create --title 'Foo' --body {shlex.quote(DEFERRED_PROSE_BODY)}",
    })
    assert decision is None
