using System.Linq;
using Content.Server.Popups;
using Content.Shared._vg.Lathe;
using Content.Shared.Interaction;
using Content.Shared.Materials;
using Content.Shared.Whitelist;

namespace Content.Server._vg.Lathe;

/// <summary>
/// Ports vg13's autolathe recycler (<c>FAB_RECYCLER</c>). Handing a finished item to
/// a machine with both <see cref="LatheRecyclerComponent"/> and a
/// <see cref="MaterialStorageComponent"/> destroys the item and banks its constituent
/// raw material into the machine's bin.
///
/// vg13 reference: <c>/obj/machinery/r_n_d.attackby</c>
/// (code/modules/research/rdmachines.dm:303-336). SS14's
/// <see cref="SharedMaterialStorageSystem.TryInsertMaterialEntity"/> already banks raw
/// material <em>stacks</em> (items with a <see cref="MaterialComponent"/>); this system
/// is the missing half — banking the <see cref="PhysicalCompositionComponent"/> material
/// of items that are <em>not</em> raw stacks, which is what vg13's recycler does.
/// </summary>
public sealed partial class LatheRecyclerSystem : EntitySystem
{
    [Dependency] private SharedMaterialStorageSystem _materialStorage = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private PopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Raw material stacks (which carry a MaterialComponent) are inserted by
        // SharedMaterialStorageSystem; we only pick up the finished items, which we
        // distinguish by the absence of a MaterialComponent in OnInteractUsing, so no
        // explicit ordering against that system is needed.
        SubscribeLocalEvent<LatheRecyclerComponent, InteractUsingEvent>(OnInteractUsing);
    }

    private void OnInteractUsing(Entity<LatheRecyclerComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        var item = args.Used;

        // Raw material stacks are the MaterialStorage system's job, not the recycler's
        // (vg13: the sheet-insertion branch runs before the FAB_RECYCLER branch,
        // rdmachines.dm:233 vs :303).
        if (HasComp<MaterialComponent>(item))
            return;

        // vg13 only recycles objects that have material content (O.materials check,
        // rdmachines.dm:303). No composition -> not recyclable, fall through.
        if (!TryComp<PhysicalCompositionComponent>(item, out var composition) ||
            composition.MaterialComposition.Count == 0)
            return;

        // Per-object recyclable() veto (rdmachines.dm:325).
        if (_whitelist.IsWhitelistPass(ent.Comp.Blacklist, item))
            return;

        if (!TryComp<MaterialStorageComponent>(ent, out var storage))
            return;

        // vg13: if allowed_materials is set, reject anything not made *only* of allowed
        // materials (allowed_materials_volume != O.materials.getVolume(), rdmachines.dm:318).
        // SS14's per-material whitelist is the equivalent gate.
        foreach (var (material, _) in composition.MaterialComposition)
        {
            if (!_materialStorage.IsMaterialWhitelisted((ent.Owner, storage), material))
            {
                _popup.PopupEntity(
                    Loc.GetString("lathe-recycler-rejected", ("machine", ent.Owner), ("item", item)),
                    ent.Owner, args.User);
                args.Handled = true;
                return;
            }
        }

        // vg13: reject if recycling would overflow the bin
        // (O.materials.getVolume() + materials.getVolume() > max_material_storage, rdmachines.dm:305).
        var totalVolume = composition.MaterialComposition.Values.Sum();
        if (!_materialStorage.CanTakeVolume(ent.Owner, totalVolume, storage, localOnly: true))
        {
            _popup.PopupEntity(
                Loc.GetString("lathe-recycler-full", ("machine", ent.Owner), ("item", item)),
                ent.Owner, args.User);
            args.Handled = true;
            return;
        }

        // vg13: materials.removeFrom(O.materials); qdel(O) (rdmachines.dm:334).
        foreach (var (material, amount) in composition.MaterialComposition)
        {
            _materialStorage.TryChangeMaterialAmount(ent.Owner, material, amount, storage);
        }

        _popup.PopupEntity(
            Loc.GetString("lathe-recycler-success", ("machine", ent.Owner), ("item", item)),
            ent.Owner, args.User);

        QueueDel(item);
        args.Handled = true;
    }
}
