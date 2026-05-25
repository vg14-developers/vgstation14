#!/usr/bin/env python3
"""One-way sync from parity ledger files to the vgstation14 Projects v2 board.

For every row in `docs/vg/parity/ledger.yml` whose `sub_issue:` points at
a real GitHub issue, this script ensures the issue is on the parity Project
board and that the board's custom fields reflect the ledger row.

The ledger is the source of truth. Field edits made in the Projects UI are
overwritten on the next sync; the only field this script leaves alone is
anything not in the list below (e.g. a human-managed Status column on the
board itself).

Synced fields (must be pre-created in the Project settings):
    - "Atom Class"       (single-select; option name == atom class: obj/mob/turf/area/atom/other/systems)
    - "Ledger Status"    (single-select; one of missing/partial/complete/wont_port)
    - "Behaviors Missing" (number)
    - "Last Scan"        (date)
    - "vg13 Path"        (text)

Required env vars:
    PARITY_PROJECT_OWNER   org or user login that owns the Project
    PARITY_PROJECT_NUMBER  the Project's number (integer)
    GITHUB_REPOSITORY      "<owner>/<repo>" the issues live in
    GH_TOKEN               PAT or App token with read/write on Projects v2

If PARITY_PROJECT_NUMBER is unset the script exits 0 with a notice, so the
sync workflow can sit dormant until a maintainer wires the Project up.

Usage:
    python Tools/_VG/parity_project_sync.py            # apply
    python Tools/_VG/parity_project_sync.py --dry-run  # plan only
"""
from __future__ import annotations

import argparse
import json
import os
import subprocess
import sys
from dataclasses import dataclass
from typing import Any

from parity_ledger import ATOM_CLASSES, atom_class, load_ledger


# --- Field config ----------------------------------------------------------

FIELD_ATOM_CLASS = "Atom Class"
FIELD_LEDGER_STATUS = "Ledger Status"
FIELD_BEHAVIORS_MISSING = "Behaviors Missing"
FIELD_LAST_SCAN = "Last Scan"
FIELD_VG13_PATH = "vg13 Path"

SINGLE_SELECT_FIELDS = {FIELD_ATOM_CLASS, FIELD_LEDGER_STATUS}
NUMBER_FIELDS = {FIELD_BEHAVIORS_MISSING}
DATE_FIELDS = {FIELD_LAST_SCAN}
TEXT_FIELDS = {FIELD_VG13_PATH}

LEDGER_STATUS_OPTIONS = {"missing", "partial", "complete", "wont_port"}
ATOM_CLASS_OPTIONS = set(ATOM_CLASSES) | {"systems"}


# --- GraphQL plumbing ------------------------------------------------------


def gh_graphql(query: str, **variables: Any) -> dict:
    """Run a GraphQL query via the gh CLI. Raises on transport error."""
    cmd = ["gh", "api", "graphql", "-f", f"query={query}"]
    for k, v in variables.items():
        if isinstance(v, int):
            cmd += ["-F", f"{k}={v}"]
        else:
            cmd += ["-f", f"{k}={v}"]
    result = subprocess.run(cmd, capture_output=True, text=True)
    if result.returncode != 0:
        raise SystemExit(f"gh api graphql failed: {result.stderr.strip()}")
    payload = json.loads(result.stdout)
    if payload.get("errors"):
        msgs = "; ".join(e.get("message", "?") for e in payload["errors"])
        raise SystemExit(f"GraphQL errors: {msgs}")
    return payload["data"]


# --- Project metadata fetch -----------------------------------------------


@dataclass
class FieldMeta:
    id: str
    name: str
    data_type: str
    options: dict[str, str]  # option name -> option id (single-select only)


@dataclass
class ProjectMeta:
    id: str
    fields: dict[str, FieldMeta]  # by name


PROJECT_QUERY = """
query($owner: String!, $number: Int!) {
  organization(login: $owner) {
    projectV2(number: $number) {
      id
      fields(first: 50) {
        nodes {
          ... on ProjectV2FieldCommon { id name dataType }
          ... on ProjectV2SingleSelectField {
            id name dataType
            options { id name }
          }
        }
      }
    }
  }
  user(login: $owner) {
    projectV2(number: $number) {
      id
      fields(first: 50) {
        nodes {
          ... on ProjectV2FieldCommon { id name dataType }
          ... on ProjectV2SingleSelectField {
            id name dataType
            options { id name }
          }
        }
      }
    }
  }
}
"""


def fetch_project(owner: str, number: int) -> ProjectMeta:
    data = gh_graphql(PROJECT_QUERY, owner=owner, number=number)
    proj = (data.get("organization") or {}).get("projectV2") or (
        data.get("user") or {}
    ).get("projectV2")
    if not proj:
        raise SystemExit(
            f"Project {owner}/#{number} not found, or token lacks read access."
        )

    fields: dict[str, FieldMeta] = {}
    for node in proj["fields"]["nodes"]:
        if not node:
            continue
        opts: dict[str, str] = {}
        for opt in node.get("options") or []:
            opts[opt["name"]] = opt["id"]
        fields[node["name"]] = FieldMeta(
            id=node["id"],
            name=node["name"],
            data_type=node["dataType"],
            options=opts,
        )
    return ProjectMeta(id=proj["id"], fields=fields)


def validate_project_schema(project: ProjectMeta) -> None:
    """Fail loudly if the Project is missing fields or single-select options."""
    required = (
        SINGLE_SELECT_FIELDS | NUMBER_FIELDS | DATE_FIELDS | TEXT_FIELDS
    )
    missing = [f for f in required if f not in project.fields]
    if missing:
        raise SystemExit(
            "Project is missing required field(s): "
            + ", ".join(missing)
            + ". Create them in the Project settings; see "
            "docs/vg/parity/README.md for the field list."
        )
    status_opts = project.fields[FIELD_LEDGER_STATUS].options
    missing_opts = LEDGER_STATUS_OPTIONS - status_opts.keys()
    if missing_opts:
        raise SystemExit(
            f"{FIELD_LEDGER_STATUS!r} is missing options: {sorted(missing_opts)}. "
            "Add them in the Project settings."
        )
    class_opts = project.fields[FIELD_ATOM_CLASS].options
    missing_class_opts = ATOM_CLASS_OPTIONS - class_opts.keys()
    if missing_class_opts:
        raise SystemExit(
            f"{FIELD_ATOM_CLASS!r} is missing options: {sorted(missing_class_opts)}. "
            "Add them in the Project settings."
        )


# --- Issue lookup ---------------------------------------------------------


ISSUE_QUERY = """
query($owner: String!, $repo: String!, $number: Int!) {
  repository(owner: $owner, name: $repo) {
    issue(number: $number) {
      id
      state
      projectItems(first: 20) {
        nodes { id project { id } }
      }
    }
  }
}
"""


@dataclass
class IssueInfo:
    node_id: str
    state: str
    existing_item_id: str | None  # id within THIS project, if already added


def fetch_issue(owner: str, repo: str, number: int, project_id: str) -> IssueInfo | None:
    data = gh_graphql(ISSUE_QUERY, owner=owner, repo=repo, number=number)
    issue = (data.get("repository") or {}).get("issue")
    if not issue:
        return None
    existing = None
    for item in issue["projectItems"]["nodes"]:
        if item["project"]["id"] == project_id:
            existing = item["id"]
            break
    return IssueInfo(node_id=issue["id"], state=issue["state"], existing_item_id=existing)


# --- Mutations ------------------------------------------------------------


ADD_ITEM = """
mutation($projectId: ID!, $contentId: ID!) {
  addProjectV2ItemById(input: {projectId: $projectId, contentId: $contentId}) {
    item { id }
  }
}
"""

UPDATE_SINGLE_SELECT = """
mutation($projectId: ID!, $itemId: ID!, $fieldId: ID!, $optionId: String!) {
  updateProjectV2ItemFieldValue(
    input: {projectId: $projectId, itemId: $itemId, fieldId: $fieldId,
            value: {singleSelectOptionId: $optionId}}
  ) { projectV2Item { id } }
}
"""

UPDATE_NUMBER = """
mutation($projectId: ID!, $itemId: ID!, $fieldId: ID!, $value: Float!) {
  updateProjectV2ItemFieldValue(
    input: {projectId: $projectId, itemId: $itemId, fieldId: $fieldId,
            value: {number: $value}}
  ) { projectV2Item { id } }
}
"""

UPDATE_DATE = """
mutation($projectId: ID!, $itemId: ID!, $fieldId: ID!, $value: Date!) {
  updateProjectV2ItemFieldValue(
    input: {projectId: $projectId, itemId: $itemId, fieldId: $fieldId,
            value: {date: $value}}
  ) { projectV2Item { id } }
}
"""

UPDATE_TEXT = """
mutation($projectId: ID!, $itemId: ID!, $fieldId: ID!, $value: String!) {
  updateProjectV2ItemFieldValue(
    input: {projectId: $projectId, itemId: $itemId, fieldId: $fieldId,
            value: {text: $value}}
  ) { projectV2Item { id } }
}
"""


def add_to_project(project_id: str, content_id: str) -> str:
    data = gh_graphql(ADD_ITEM, projectId=project_id, contentId=content_id)
    return data["addProjectV2ItemById"]["item"]["id"]


def set_single_select(project_id: str, item_id: str, field: FieldMeta, option_name: str) -> None:
    option_id = field.options.get(option_name)
    if option_id is None:
        raise SystemExit(
            f"Field {field.name!r} has no option named {option_name!r}; "
            "add it in the Project settings."
        )
    gh_graphql(
        UPDATE_SINGLE_SELECT,
        projectId=project_id, itemId=item_id, fieldId=field.id, optionId=option_id,
    )


def set_number(project_id: str, item_id: str, field: FieldMeta, value: float) -> None:
    cmd = [
        "gh", "api", "graphql",
        "-f", f"query={UPDATE_NUMBER}",
        "-f", f"projectId={project_id}",
        "-f", f"itemId={item_id}",
        "-f", f"fieldId={field.id}",
        "-F", f"value={value}",
    ]
    result = subprocess.run(cmd, capture_output=True, text=True)
    if result.returncode != 0:
        raise SystemExit(f"gh api graphql failed (number field): {result.stderr.strip()}")


def set_date(project_id: str, item_id: str, field: FieldMeta, iso_date: str) -> None:
    gh_graphql(
        UPDATE_DATE,
        projectId=project_id, itemId=item_id, fieldId=field.id, value=iso_date,
    )


def set_text(project_id: str, item_id: str, field: FieldMeta, value: str) -> None:
    gh_graphql(
        UPDATE_TEXT,
        projectId=project_id, itemId=item_id, fieldId=field.id, value=value,
    )


# --- Sync driver ----------------------------------------------------------


@dataclass
class Row:
    atom_class: str  # obj/mob/turf/area/atom/other/systems
    sub_issue: int
    status: str
    behaviors_missing: int
    last_scan: str
    vg13_path: str  # /atom/path for entities; "system:<id>" for systems


def collect_rows(ledger: dict) -> list[Row]:
    rows: list[Row] = []
    last_scan = ledger["last_scan"]

    for ent in ledger.get("entities", []):
        sub = ent.get("sub_issue")
        if sub is None:
            continue
        missing = sum(
            1 for b in (ent.get("behaviors") or [])
            if b["status"] in {"missing", "partial"}
        )
        if ent["status"] == "missing" and missing == 0:
            missing = 1
        rows.append(Row(
            atom_class=atom_class(ent["vg13_path"]),
            sub_issue=sub,
            status=ent["status"],
            behaviors_missing=missing,
            last_scan=last_scan,
            vg13_path=ent["vg13_path"],
        ))

    for sysrow in ledger.get("systems", []):
        sub = sysrow.get("sub_issue")
        if sub is None:
            continue
        rows.append(Row(
            atom_class="systems",
            sub_issue=sub,
            status=sysrow["status"],
            behaviors_missing=0,
            last_scan=last_scan,
            vg13_path=f"system:{sysrow['id']}",
        ))
    return rows


def sync_row(
    row: Row,
    project: ProjectMeta,
    repo_owner: str,
    repo_name: str,
    dry_run: bool,
) -> str:
    """Returns a one-line status string for the summary."""
    info = fetch_issue(repo_owner, repo_name, row.sub_issue, project.id)
    if info is None:
        return f"  skip  #{row.sub_issue}: issue not found"

    action = "would" if dry_run else "did"

    if info.existing_item_id is None:
        if dry_run:
            item_id = "<new>"
        else:
            item_id = add_to_project(project.id, info.node_id)
        added = f"add+update"
    else:
        item_id = info.existing_item_id
        added = "update"

    if not dry_run:
        set_single_select(project.id, item_id, project.fields[FIELD_ATOM_CLASS], row.atom_class)
        set_single_select(project.id, item_id, project.fields[FIELD_LEDGER_STATUS], row.status)
        set_number(project.id, item_id, project.fields[FIELD_BEHAVIORS_MISSING], float(row.behaviors_missing))
        set_date(project.id, item_id, project.fields[FIELD_LAST_SCAN], row.last_scan)
        set_text(project.id, item_id, project.fields[FIELD_VG13_PATH], row.vg13_path)

    return f"  {action} {added}  #{row.sub_issue}  class={row.atom_class}  status={row.status}  path={row.vg13_path}"


# --- Main -----------------------------------------------------------------


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--dry-run", action="store_true", help="Plan only; don't mutate.")
    args = ap.parse_args()

    owner = os.environ.get("PARITY_PROJECT_OWNER", "").strip()
    number_raw = os.environ.get("PARITY_PROJECT_NUMBER", "").strip()
    repo_env = os.environ.get("GITHUB_REPOSITORY", "").strip()

    if not number_raw:
        print("PARITY_PROJECT_NUMBER unset; sync skipped.")
        return 0
    if not owner:
        raise SystemExit("PARITY_PROJECT_OWNER must be set when PARITY_PROJECT_NUMBER is set.")
    if not repo_env or "/" not in repo_env:
        raise SystemExit("GITHUB_REPOSITORY must be set to '<owner>/<repo>'.")
    repo_owner, repo_name = repo_env.split("/", 1)

    try:
        number = int(number_raw)
    except ValueError:
        raise SystemExit(f"PARITY_PROJECT_NUMBER must be an integer; got {number_raw!r}.")

    ledger = load_ledger()
    rows = collect_rows(ledger)

    if not rows:
        print("No ledger rows have sub_issue set yet; nothing to sync.")
        return 0

    project = fetch_project(owner, number)
    validate_project_schema(project)

    print(f"Project: {owner}/#{number} ({project.id})")
    print(f"Rows to sync: {len(rows)} ({'dry-run' if args.dry_run else 'apply'})")
    for row in rows:
        print(sync_row(row, project, repo_owner, repo_name, args.dry_run))

    return 0


if __name__ == "__main__":
    sys.exit(main())
