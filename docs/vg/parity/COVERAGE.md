# Parity coverage

_Last regenerated **2026-06-01** by `Tools/_vg/parity_charts.py` (run by `/parity` and `/pm`). Do not edit by hand; the next agent run will overwrite it._

## Overall

**Overall coverage:** 50.0% across 45 tracked rows — 16 complete, 13 partial, 16 missing, 1 won't-port.

```mermaid
xychart-beta
    title "Coverage % by atom class"
    x-axis ["area", "obj", "mob", "systems"]
    y-axis "Coverage %" 0 --> 100
    bar [50, 50, 50, 50]
```


```
area     ████████████░░░░░░░░░░░░   50.0%  (0/1)
obj      ████████████░░░░░░░░░░░░   50.0%  (15/39)
mob      ████████████░░░░░░░░░░░░   50.0%  (0/2)
systems  ████████████░░░░░░░░░░░░   50.0%  (1/3)
```


## Status breakdown

| Class | Coverage | Complete | Partial | Missing | Won't port |
|-------|---------:|---------:|--------:|--------:|-----------:|
| area | 50% | 0 | 1 | 0 | 0 |
| obj | 50% | 15 | 9 | 15 | 1 |
| mob | 50% | 0 | 2 | 0 | 0 |
| systems | 50% | 1 | 1 | 1 | 0 |


## Recency

Last `/parity` batch: **2026-06-01** (0 day(s) ago, 🟢 fresh). Areas are fresh ≤30d, aging ≤90d, stale beyond. A stale ledger is the signal to run `/parity` again.


## Top gaps

Entities with the most missing or partial behaviors — useful as PR-sized starting points.

| Class | vg13 path | Missing behaviors |
|-------|-----------|------------------:|
| obj | `/obj/structure/reagent_dispensers` | 6 |
| mob | `/mob/living/carbon` | 5 |
| obj | `/obj/machinery/sleeper` | 4 |
| mob | `/mob/living` | 4 |
| mob | `/mob/living/carbon/human` | 4 |
| obj | `/obj/machinery/chem_dispenser` | 3 |
| obj | `/obj/machinery/iv_drip` | 3 |
| obj | `/obj/machinery/biogenerator` | 3 |
| mob | `/mob/living/carbon/alien` | 3 |
| area | `/area` | 2 |
| mob | `/mob/dead/observer` | 2 |
