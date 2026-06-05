# vg13→vg14 Parity Catalog

The parity catalog is tracked in **GitHub Issues + a Projects v2 board**, not in
committed files (see [`../parity-scheme.md`](../parity-scheme.md) → *End product* for why
a file-based catalog was abandoned: status churn and merge conflicts).

This directory holds only the **immutable rails** — they change rarely and never conflict:

- `templates/` — the issue-body skeletons. `unit-dossier.md` (a content system) and
  `role-view.md` (a Role View). Copy these to draft an issue body.
- `../../../Tools/_vg/parity/validate_dossier.py` — a pre-flight validator that checks a
  drafted body before you file it.

## The split that keeps it conflict-free

- **Issue body = immutable vg13 evidence** (core loop, capabilities, `path.dm:line`
  citations). Written once, essentially never edited.
- **Projects v2 board fields = all mutable status** (Kind, Tier, Domain, Presence,
  Reachability, Fidelity, Coverage). Updating status is a field change on the board —
  it touches no file and no issue body, so it can never merge-conflict.

"At parity" is the board view `Presence = Present AND Reachability = In-round AND
Fidelity = Faithful`. A built, in-round unit still awaiting that human fidelity
check carries the **`needs-playtest`** label (added by the `/parity` reconcile
agent, removed by a human after playtest) — it never auto-flips to parity, since
the agent never sets Fidelity.

## Adding a unit (or Role View)

1. Draft the body from the matching template in `templates/`. Ground each capability in
   vg13 source as `path.dm:line`, pulled live from the ss13 MCP (never from memory).
2. Validate the draft:
   `python Tools/_vg/parity/validate_dossier.py <draft.md>`
   (Role Views: add `--kind role`.) It must pass with no errors.
3. File the issue (the `## vg13 Source` block satisfies the `require_vg13_source` hook):
   `gh issue create --repo vg14-developers/vgstation14 --label parity \
       --title "<Unit name>" --body-file <draft.md>`
   then delete the draft — the issue is canonical, not the file.
4. Add the new issue to the **Parity** Projects v2 board and set its fields (Kind, Tier,
   Domain, Presence, Reachability, Fidelity, Coverage).

> **Automation note.** All four steps are automatable: board writes work from a contributor
> token (verified — read + GraphQL mutate) and the repo's upstream-guard hook permits
> `gh project --owner vg14-developers`, so step 4 is `gh project item-create` + `item-edit`.
> See `board-setup.md` for the one-time field setup, and `/parity` to run it end to end.
