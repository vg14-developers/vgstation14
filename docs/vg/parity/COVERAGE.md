# Parity coverage

_Last regenerated **2026-05-26** by `Tools/_VG/parity_charts.py` (run by `/parity` and `/pm`). Do not edit by hand; the next agent run will overwrite it._

## Overall

**Overall coverage:** 66.1% across 31 tracked rows — 14 complete, 13 partial, 4 missing, 0 won't-port.

```mermaid
xychart-beta
    title "Coverage % by atom class"
    x-axis ["area", "obj", "mob", "systems"]
    y-axis "Coverage %" 0 --> 100
    bar [50, 70, 50, 50]
```


```
area     ████████████░░░░░░░░░░░░   50.0%  (0/1)
obj      █████████████████░░░░░░░   70.0%  (13/25)
mob      ████████████░░░░░░░░░░░░   50.0%  (0/2)
systems  ████████████░░░░░░░░░░░░   50.0%  (1/3)
```


## Status breakdown

| Class | Coverage | Complete | Partial | Missing | Won't port |
|-------|---------:|---------:|--------:|--------:|-----------:|
| area | 50% | 0 | 1 | 0 | 0 |
| obj | 70% | 13 | 9 | 3 | 0 |
| mob | 50% | 0 | 2 | 0 | 0 |
| systems | 50% | 1 | 1 | 1 | 0 |


## Recency

Last `/parity` batch: **2026-05-26** (0 day(s) ago, 🟢 fresh). Areas are fresh ≤30d, aging ≤90d, stale beyond. A stale ledger is the signal to run `/parity` again.


## Top gaps

Entities with the most missing or partial behaviors — useful as PR-sized starting points.

| Class | vg13 path | Missing behaviors |
|-------|-----------|------------------:|
| obj | `/obj/machinery/sleeper` | 4 |
| mob | `/mob/living` | 4 |
| mob | `/mob/living/carbon/human` | 4 |
| obj | `/obj/machinery/chem_dispenser` | 3 |
| obj | `/obj/machinery/iv_drip` | 3 |
| obj | `/obj/machinery/biogenerator` | 3 |
| area | `/area` | 2 |
| obj | `/obj/item/weapon/reagent_containers/glass/beaker` | 2 |
