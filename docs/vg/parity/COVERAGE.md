# Parity coverage

_Last regenerated **2026-05-26** by `Tools/_VG/parity_charts.py`. Do not edit by hand; the post-merge CI job rewrites this file._

## Overall

**Overall coverage:** 50.0% across 11 tracked rows — 4 complete, 3 partial, 4 missing, 1 won't-port.

```mermaid
xychart-beta
    title "Coverage % by atom class"
    x-axis ["area", "obj", "mob", "systems"]
    y-axis "Coverage %" 0 --> 100
    bar [50, 50]
```


```
obj      ████████████░░░░░░░░░░░░   50.0%  (3/8)
systems  ████████████░░░░░░░░░░░░   50.0%  (1/3)
```


## Status breakdown

| Class | Coverage | Complete | Partial | Missing | Won't port |
|-------|---------:|---------:|--------:|--------:|-----------:|
| obj | 50% | 3 | 2 | 3 | 1 |
| systems | 50% | 1 | 1 | 1 | 0 |


## Recency

Last `/parity` batch: **2026-05-25** (1 day(s) ago, 🟢 fresh). Areas are fresh ≤30d, aging ≤90d, stale beyond. A stale ledger is the signal to run `/parity` again.


## Top gaps

Entities with the most missing or partial behaviors — useful as PR-sized starting points.

| Class | vg13 path | Missing behaviors |
|-------|-----------|------------------:|
| obj | `/obj/machinery/sleeper` | 4 |
| mob | `/mob/living` | 4 |
| mob | `/mob/living/carbon/human` | 4 |
| obj | `/obj/item/weapon/reagent_containers/blood` | 3 |
| obj | `/obj/machinery/chem_dispenser` | 3 |
| obj | `/obj/machinery/iv_drip` | 3 |
| obj | `/obj/machinery/biogenerator` | 3 |
| area | `/area` | 2 |
