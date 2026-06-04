"""Tests for forbid_upstream_repo.py hook."""

SCRIPT = "forbid_upstream_repo.py"


def test_deny_gh_issue_list_without_repo(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh issue list --state open",
    })
    assert decision == "deny"


def test_deny_gh_pr_list_without_repo(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh pr list",
    })
    assert decision == "deny"


def test_allow_gh_issue_list_with_repo_flag(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh issue list --repo vg14-developers/vgstation14",
    })
    assert decision is None


def test_allow_gh_issue_list_with_short_repo_flag(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh issue list -R vg14-developers/vgstation14",
    })
    assert decision is None


def test_deny_gh_pr_create_without_repo(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh pr create --title 'x' --body 'y'",
    })
    assert decision == "deny"


def test_allow_gh_pr_create_with_repo(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh pr create --title 'x' --body 'y' --repo vg14-developers/vgstation14",
    })
    assert decision is None


def test_deny_gh_api_without_fork_in_path(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh api repos/owner/name/issues",
    })
    assert decision == "deny"


def test_allow_gh_api_with_fork_in_path(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh api repos/vg14-developers/vgstation14/issues",
    })
    assert decision is None


def test_deny_gh_project_without_owner(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh project list",
    })
    assert decision == "deny"


def test_allow_gh_project_with_fork_owner(run_hook):
    # `gh project` targets by org name (--owner), which carries no owner/repo
    # slug, so the fork owner alone must be accepted.
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh project list --owner vg14-developers",
    })
    assert decision is None


def test_deny_gh_project_with_upstream_owner(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh project list --owner space-wizards",
    })
    assert decision == "deny"


def test_allow_gh_project_item_edit_with_fork_owner(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh project item-edit --owner vg14-developers --id X --field-id F --project-id P",
    })
    assert decision is None


def test_allow_gh_project_field_delete_by_node_id(run_hook):
    # `gh project field-delete` takes only --id (a global node ID) and no
    # --owner, so the owner can't appear inline; the node-ID form is accepted
    # because a node ID names no repo and can't default to the upstream parent.
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh project field-delete --id PVTSSF_lADOERrlrM4BYxj9zhT06y4",
    })
    assert decision is None


def test_allow_gh_project_item_delete_by_node_id(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh project item-delete --id PVTI_x --project-id PVT_y",
    })
    assert decision is None


def test_deny_gh_project_without_owner_or_node_id(run_hook):
    # The node-ID exception must not over-broaden: a `project` subcommand with
    # neither --owner/fork ref nor an explicit --id is still denied.
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh project field-list 3",
    })
    assert decision == "deny"


def test_deny_explicit_upstream_repo_reference(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh issue view 42 --repo space-wizards/space-station-14",
    })
    assert decision == "deny"


def test_deny_upstream_reference_in_arbitrary_command(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "curl https://github.com/space-wizards/space-station-14/issues/1",
    })
    assert decision == "deny"


def test_allow_safe_gh_subcommand(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh auth status",
    })
    assert decision is None


def test_allow_gh_config(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh config get editor",
    })
    assert decision is None


def test_deny_git_push_upstream(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "git push upstream master",
    })
    assert decision == "deny"


def test_deny_git_pull_upstream(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "git pull upstream master",
    })
    assert decision == "deny"


def test_allow_git_fetch_upstream(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "git fetch upstream",
    })
    assert decision is None


def test_allow_git_push_origin(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "git push origin my-branch",
    })
    assert decision is None


def test_allow_git_local_operations(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "git status",
    })
    assert decision is None


def test_allow_git_rebase_against_upstream_tracking(run_hook):
    # `git rebase upstream/master` is a local op against the tracking ref,
    # not a network op against the upstream remote.
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "git rebase upstream/master",
    })
    assert decision is None


def test_deny_in_pipeline(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "gh issue list | head",
    })
    assert decision == "deny"


def test_deny_in_compound_command(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "echo hi && gh pr list",
    })
    assert decision == "deny"


def test_allow_non_bash_tool(run_hook):
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": "foo.txt",
        "content": "gh issue list",
    })
    assert decision is None


def test_ignores_invalid_json(run_hook):
    # Defensive: a malformed payload should exit 0, not crash.
    import subprocess, sys
    from pathlib import Path
    hooks_dir = Path(__file__).resolve().parents[1]
    proc = subprocess.run(
        [sys.executable, str(hooks_dir / SCRIPT)],
        input="not json",
        capture_output=True,
        text=True,
        timeout=5,
    )
    assert proc.returncode == 0
