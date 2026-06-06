using Content.Server.Arcade.SpaceVillain;
using Content.Shared.Emp;
using Robust.Shared.Random;

namespace Content.Server._vg.Arcade;

/// <summary>
/// Dispenses arcade prizes when a Space Villain cabinet is hit by an EMP.
/// Parity with vgstation13's <c>/datum/arcade_game/space_villain/emp_act</c>
/// (code/game/machinery/computer/arcade/arcade_game.dm), which calls
/// <c>dispense_prize</c> a random number of times on EMP.
/// </summary>
/// <remarks>
/// Subscribes directly to the upstream <see cref="SpaceVillainArcadeComponent"/> so every
/// existing Space Villain arcade (mapped, vendored, admin-spawned) gains the behaviour without
/// touching any upstream prototype, keeping the port fully additive.
/// vg13's emp_act is severity-tiered (severity 1 dispenses rand(1,4); severity 2 dispenses
/// rand(0,2)). SS14's EMP is a single, untiered pulse, so this collapses to vg13's severity-2
/// (light) range. See the PR's divergence note.
/// </remarks>
public sealed partial class ArcadeEmpPrizeSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;

    /// <summary>
    /// Minimum prizes dispensed on EMP. vg13 severity-2 branch: <c>rand(0,2)</c>.
    /// </summary>
    private const int MinPrizes = 0;

    /// <summary>
    /// Maximum prizes dispensed on EMP. vg13 severity-2 branch: <c>rand(0,2)</c>.
    /// </summary>
    private const int MaxPrizes = 2;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SpaceVillainArcadeComponent, EmpPulseEvent>(OnEmpPulse);
    }

    private void OnEmpPulse(Entity<SpaceVillainArcadeComponent> ent, ref EmpPulseEvent args)
    {
        // No prize pool wired up -> nothing to dispense.
        if (ent.Comp.PossibleRewards.Count == 0)
            return;

        // Mark the cabinet as affected so the EMP visual effect plays on it, matching every other
        // EMP-reactive machine in SS14. We intentionally do NOT set Disabled: vg13's emp_act only
        // dispenses prizes, it does not disable the cabinet.
        args.Affected = true;

        var amount = _random.Next(MinPrizes, MaxPrizes + 1);
        if (amount <= 0)
            return;

        var coords = Transform(ent).Coordinates;
        for (var i = 0; i < amount; i++)
        {
            Spawn(_random.Pick(ent.Comp.PossibleRewards), coords);
        }
    }
}
