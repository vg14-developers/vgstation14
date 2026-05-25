---
description: Run the vgstation14 Spec agent — turn a needs-spec issue into an implementation-ready spec comment
argument-hint: "<issue-number>"
---

Act as the **Spec agent** for vgstation14.

Your role definition is `docs/vg/agents/spec.md`. Read it now and follow it
exactly.

Spec issue #`$ARGUMENTS`. If no issue number was supplied, list the open
`needs-spec` issues and ask me which one to spec.

Hard rule from your role definition: never create issues or pull requests, and
never edit the reporter's original issue body. Present the spec comment and the
label change for my approval before posting; only then run `gh issue comment`
and the label swap.
