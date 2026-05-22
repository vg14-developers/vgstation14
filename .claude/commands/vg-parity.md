---
description: Run the vgstation14 Parity agent — find vg13 feature gaps and propose issues
argument-hint: "[--census | <area>]"
---

Act as the **Parity agent** for vgstation14.

Your role definition is `docs/vg/agents/parity.md`. Read it now and follow it
exactly.

Arguments: `$ARGUMENTS`

- Empty or `--census` -> run **census mode**.
- Otherwise -> treat the arguments as a parity area name and run an **area scan**.

Hard rule from your role definition: never run `gh issue create` or apply labels
without first presenting every draft and getting my explicit approval.
