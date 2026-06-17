using System.Linq;
using Content.Shared._vg.MassMedia;
using Robust.Server.GameObjects;

namespace Content.Server._vg.MassMedia;

/// <summary>Serves the read-only newspaper BUI from the printed snapshot. No writes. vg13 /obj/item/weapon/newspaper (newscaster.dm).</summary>
public sealed partial class NewspaperSystem : EntitySystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        Subs.BuiEvents<NewspaperComponent>(NewspaperUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnUiOpened);
        });
    }

    private void OnUiOpened(Entity<NewspaperComponent> ent, ref BoundUIOpenedEvent args)
    {
        _ui.SetUiState(ent.Owner, NewspaperUiKey.Key,
            new NewspaperBoundUserInterfaceState(ent.Comp.Channels.ToArray(), ent.Comp.Wanted));
    }
}
