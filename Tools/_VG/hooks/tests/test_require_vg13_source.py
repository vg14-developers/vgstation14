"""Tests for require_vg13_source.py hook."""
import shlex

SCRIPT = "require_vg13_source.py"

VALID_BODY = """\
This issue ports the foo behavior from vg13.

## vg13 Source
- vg13_sha: abc1234
- procs:
  - code/modules/chemistry/foo.dm:142 (proc/chem_react)
"""

NO_HEADING_BODY = "This issue ports the foo behavior. See code/modules/foo.dm:42."

NO_CITATION_BODY = """\
## vg13 Source
- vg13_sha: abc1234
- procs: TBD
"""


def test_allow_unlabeled_gh_issue_create(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh issue create --title 'Foo' --body 'No labels'",
    })
    assert decision is None  # no parity/needs-spec label - not in scope


def test_allow_human_curated_bypass(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh issue create --title 'Foo' --label parity --label human-curated --body 'no cite'",
    })
    assert decision is None


def test_deny_parity_label_without_citation_block(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh issue create --title 'Foo' --label parity --body {shlex.quote(NO_HEADING_BODY)}",
    })
    assert decision == "deny"


def test_deny_needs_spec_label_without_citation(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh issue create --title 'Foo' --label needs-spec --body {shlex.quote(NO_HEADING_BODY)}",
    })
    assert decision == "deny"


def test_deny_heading_present_but_no_path_line(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh issue create --title 'Foo' --label parity --body {shlex.quote(NO_CITATION_BODY)}",
    })
    assert decision == "deny"


def test_allow_valid_citation(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh issue create --title 'Foo' --label parity --body {shlex.quote(VALID_BODY)}",
    })
    assert decision is None


def test_allow_label_with_equals_syntax(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": f"gh issue create --title 'Foo' --label=parity --body {shlex.quote(VALID_BODY)}",
    })
    assert decision is None


def test_ignores_non_create_subcommands(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh issue view 42 --label parity",
    })
    assert decision is None


def test_ignores_non_gh_commands(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "echo 'gh issue create --label parity'",
    })
    assert decision is None
