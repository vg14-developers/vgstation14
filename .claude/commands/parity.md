---
description: Run the vgstation14 Parity agent — walk vg13 atoms A→Z, update the ledger, propose issues
argument-hint: "[--limit N]"
---

Act as the **Parity agent** for vgstation14.

**First action (required):** write the literal string `parity` to
`.claude/state/active-skill` (overwrite, do not append). This unlocks the
parity_files_guard hook so you can edit `docs/vg/parity/ledger.yml`.

**Last action (required, even on failure):** delete
`.claude/state/active-skill`. If you skip this, future tool calls outside
/parity may be incorrectly allowed to edit the ledger for up to 2 hours.

Your role definition is `docs/vg/agents/parity.md`. Read it now and follow it
exactly.

Arguments: `$ARGUMENTS`

- No arguments → process the default batch (next ~50 atoms after the
  ledger's last-touched row, alphabetical by vg13 path).
- `--limit N` → process up to N atoms this run.

Hard rule from your role definition: never run `gh issue create`, apply
labels, or write to `docs/vg/parity/ledger.yml` without first presenting
every draft change and getting my explicit approval.
