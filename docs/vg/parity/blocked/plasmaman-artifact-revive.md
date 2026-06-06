# Blocked prerequisite — Plasmaman artifact-revive exemption (issue #358)

vg13_sha: `8f05182163946c4133aa829e5e4ea96c1abc3d37`

Issue #358 asks to port vg13's `can_artifact_revive = 0` for the Plasmaman
species (the SS14 equivalent of exempting Plasmaman from artifact revival). This
PR ships **no mechanic**: both vg14 prerequisites the feature depends on are
absent on `master`, so there is nothing to exempt the species from yet. Faking a
revive-exemption flag with no system to gate would invent behaviour vg13 does not
have. This note records the grounded trace so the work can resume once the
prerequisites land.

## What vg13 actually does (the real gate, not just the flag name)

`can_artifact_revive()` is a **proc** on `/datum/species` (the issue's
`= 0` is a flag-style shorthand for the proc override):

- Base: `/datum/species/proc/can_artifact_revive()` returns `1`
  (`code/modules/mob/living/carbon/species.dm:309`).
- Plasmaman overrides it to return `0`
  (`code/modules/mob/living/carbon/human/species/plasmaman.dm:55-56`).
- Three other species also override to `0`: `skellington`
  (`code/modules/mob/living/carbon/species.dm:480`), `golem`
  (`species.dm:843`), `manifested` (`species.dm:398`).

The **only** consumer of the proc is a single xenoarchaeology artifact effect,
`/datum/artifact_effect/darkrevive`
(`code/modules/research/xenoarchaeology/artifact/effects/unknown_effect_darkrevive.dm`):

- On touch (`DoEffectTouch`, line 7-8) the **toucher** must have
  `can_artifact_revive()` true, be alive, and not be a shadowling, or the effect
  does nothing.
- Each candidate **revive target** in view is skipped if its species'
  `can_artifact_revive()` is false (line 12-13).
- A valid dead target is revived via `target.limitedrevive()`; the toucher is
  drained — gains `M_NOCLONE` and is turned into a `shadow` mutantrace
  (`darkrevive.dm:38-44`).

So `can_artifact_revive = 0` exempts Plasmaman both as the **activator** of the
darkrevive effect and as a **revive target** of it.

## Why this is blocked in vg14

1. **Plasmaman species is not on `master`.** The playable species is in the
   still-open, unmerged PR #357 (`issue-225-plasmaman-species`).
   `Resources/Prototypes/_vg/Species/` on `master` holds only `frankenstein.yml`,
   `grey.yml`, `insectoid.yml`. There is no species prototype to attach an
   exemption to.

2. **There is no alien-artifact mob-revival system in vg14.** The SS14
   xenoarchaeology artifact-effect (XAE) roster on `master` is: ChargeBattery,
   CreateGas, CreatePuddle, EmpInArea, Foam, Ignite, LightFlicker, Polymorph,
   Portal, Telepathic, Temperature, ThrowThingsAround, TriggerExplosives,
   ApplyComponents, DamageInArea, Knock, RandomTeleportInvoker, RemoveCollision,
   Shuffle. None revives or resurrects a mob. vg13's `darkrevive` effect — the
   sole gate consumer — has no SS14 counterpart, so there is nothing to exempt
   the species from.

## Resume path

When (a) Plasmaman is on `master` and (b) a mob-revival artifact effect exists in
vg14, port the exemption additively in `_vg/`: the darkrevive-equivalent effect
should refuse to run for, and skip as targets, mobs whose species is flagged
non-artifact-revivable (Plasmaman, plus skellington/golem/manifested if those
species exist).
