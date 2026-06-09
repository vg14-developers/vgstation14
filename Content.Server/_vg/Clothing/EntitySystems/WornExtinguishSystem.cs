using Content.Server.Atmos.EntitySystems;
using Content.Shared._vg.Clothing.Components;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Inventory;
using Robust.Shared.Random;

namespace Content.Server._vg.Clothing.EntitySystems;

/// <summary>
/// Gives worn clothing a per-fire-tick chance to extinguish the wearer while
/// they are on fire. Ports vg13's space-blanket <c>extinguishingProb = 70</c>
/// (code/modules/clothing/suits/miscellaneous.dm:899, vg13_sha
/// 8f05182163946c4133aa829e5e4ea96c1abc3d37).
/// </summary>
/// <remarks>
/// Hooks <see cref="GetFireProtectionEvent"/>, which <c>FlammableSystem.Update</c>
/// relays to all worn clothing once per Flammable update tick (1 s) while the
/// wearer is on fire. On each relay we roll <c>Probability</c> and, on success,
/// extinguish the wearer.
/// </remarks>
public sealed partial class WornExtinguishSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private FlammableSystem _flammable = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WornExtinguishComponent, InventoryRelayedEvent<GetFireProtectionEvent>>(OnGetFireProtection);
    }

    private void OnGetFireProtection(Entity<WornExtinguishComponent> ent, ref InventoryRelayedEvent<GetFireProtectionEvent> args)
    {
        var wearer = args.Owner;

        if (!TryComp<FlammableComponent>(wearer, out var flammable) || !flammable.OnFire)
            return;

        if (!_random.Prob(ent.Comp.Probability))
            return;

        _flammable.Extinguish(wearer, flammable);
    }
}
