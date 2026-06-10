# Known flaky tests

A checked-in allowlist of integration tests that fail non-deterministically for
reasons unrelated to the change under test. Before diagnosing a red test, check
it here: if it is listed, **re-run the job** — do not spend a debugging cycle
chasing it, and do not "fix" it by loosening an assertion unless you have
root-caused a real regression.

This list is the shared memory the `/implement` orchestrator's CI watch step and
human reviewers consult so the same flakes are not re-investigated every session.
A listed flake is **re-run**, not handed to a fix agent. Add a row when a flake
is confirmed non-deterministic on an unrelated PR; remove a row when the flake
is genuinely fixed (and say so in the PR that fixes it).

| Test | Symptom | Cause | Action |
| --- | --- | --- | --- |
| `TestAntagGhostRoles`, `TestAllGamemodesCanStart("Dynamic")`, anything triggering `ParadoxCloneSpawn` | antag-spawner "no valid positions" | RNG spawn placement occasionally finds no valid tile | Re-run the job. |
| `SpawnAndDeleteEntityCountTest` on `FoolboxFilled` | spawn/delete entity-count mismatch | the random clown-box loot table can overflow storage on some seeds | Re-run the job. |
| `TestAdminLogsWindow` | search asserts `Expected 1 But was 0` | async admin-log DB write races `RunTicks(5)` | Re-run the job. |
| `OnDirtyDispose` / "Test was dirty-disposed" (hits whatever pair is evicted — e.g. `EvacShuttleTest`, `StationJobsTest`, `ZombieMarkingTests`, plus whatever test ran at eviction time) | integration job fails on the dirty-dispose warning, or an unrelated test fails with an engine race (`Child entity ... was added to the parent's child set prior to being initialized`) or a mis-attributed assertion (a result-scramble across parallel tests) | the pooled `TestPair` runner dirty-disposes pairs it cannot cleanly return under CI memory pressure (`DOTNET_gcServer=1`); `NUnit.MapWarningTo=Failed` (`build-test-debug.yml`) turns that warning into a job failure, and pool corruption can cross-attribute results across unrelated parallel tests | Re-run the job. The integration CI step now auto-reruns the failed set once (and the whole step if no clean FQN was left to re-filter). |

## Not a flake — resolved

- **`Movement/PullingTest`** dipped below its `0.9` delta bound after #175
  made tile-locked movement default-on (discrete slides end with a snap that
  zeroes velocity, so the calibrated window no longer held). This was a real
  consequence of a model change, **not** RNG, and was fixed by widening the
  bound in #214. If it regresses, treat it as a model-change blast-radius issue
  (see `reviewer.md` item 7b), not a flake.

> A test failing for a reason that is genuinely about *your* change is never a
> flake, even if it is listed here under a different scenario. The allowlist
> covers specific known non-determinism, not a blanket "re-run until green."
