# Parity coverage

_Last regenerated **2026-05-25** by `Tools/_VG/parity_charts.py`. Do not edit by hand; the post-merge CI job rewrites this file._

## Overall

**Overall coverage:** 45.0% across 10 tracked rows — 3 complete, 3 partial, 4 missing, 1 won't-port.

```mermaid
xychart-beta
    title "Coverage % by atom class"
    x-axis ["obj", "systems"]
    y-axis "Coverage %" 0 --> 100
    bar [43, 50]
```


```
obj      ██████████░░░░░░░░░░░░░░   42.9%  (2/7)
systems  ████████████░░░░░░░░░░░░   50.0%  (1/3)
```


## Status breakdown

| Class | Coverage | Complete | Partial | Missing | Won't port |
|-------|---------:|---------:|--------:|--------:|-----------:|
| obj | 43% | 2 | 2 | 3 | 1 |
| systems | 50% | 1 | 1 | 1 | 0 |


## Recency

Last `/parity` batch: **2026-05-25** (0 day(s) ago, 🟢 fresh). Areas are fresh ≤30d, aging ≤90d, stale beyond. A stale ledger is the signal to run `/parity` again.


## Top gaps

Entities with the most missing or partial behaviors — useful as PR-sized starting points.

| Class | vg13 path | Missing behaviors |
|-------|-----------|------------------:|
| obj | `/obj/item/weapon/reagent_containers/glass/beaker` | 2 |
| obj | `/obj/machinery/chem_master` | 2 |
| obj | `/obj/item/weapon/reagent_containers/syringe` | 1 |
| obj | `/obj/item/weapon/reagent_containers/dropper` | 1 |
| obj | `/obj/machinery/chem_dispenser` | 1 |
