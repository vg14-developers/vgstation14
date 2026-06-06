using Content.Server.Body.Systems;
using Content.Server.Storage.EntitySystems;
using Content.Shared._vg.Species.Plasmaman;
using Content.Shared.Inventory;
using Content.Shared.Roles;
using Content.Shared.Storage;
using Robust.Shared.Map;

namespace Content.Server._vg.Species.Plasmaman;

/// <summary>
/// Guarantees that a freshly-spawned plasmaman starts SEALED with a plasma tank
/// so it does not instantly ignite in the station's oxygen atmosphere. Mirrors
/// vg13 <c>/datum/species/plasmaman/final_equip</c>
/// (code/modules/mob/living/carbon/human/species/plasmaman.dm:47-53), which
/// unconditionally hands a roundstart plasmaman a plasma tank in suit storage,
/// switches it to plasma internals, and (via survival_gear, plasmaman.dm:40) a
/// plasmaman survival box. SS14 loadouts are optional, so this runs on every
/// plasmaman at <see cref="StartingGearEquippedEvent"/>. The two sealing slots
/// (outer suit + helmet) are guaranteed to hold containment clothing: any
/// incompatible garment a role or antag loadout placed there is swapped out,
/// because a plasmaman bursts into flame the instant it is left unsealed (this
/// also keeps randomly-assigned plasmaman antags — e.g. nukies — from igniting).
/// The plasma tank and survival box only fill slots a loadout left empty.
/// </summary>
public sealed partial class PlasmamanSpawnGearSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private StorageSystem _storage = default!;

    private const string SuitProto = "ClothingOuterSuitPlasmaman";
    private const string HelmetProto = "ClothingHeadHelmetPlasmaman";
    private const string TankProto = "PlasmaTankFilled";
    private const string SurvivalBoxProto = "BoxSurvivalPlasmaman";

    public override void Initialize()
    {
        base.Initialize();

        // Run before InternalsSystem so the plasma tank is seated in suit
        // storage by the time internals try to auto-connect a breathable tank.
        SubscribeLocalEvent<PlasmamanComponent, StartingGearEquippedEvent>(
            OnStartingGear,
            before: new[] { typeof(InternalsSystem) });
    }

    private void OnStartingGear(EntityUid uid, PlasmamanComponent component, ref StartingGearEquippedEvent args)
    {
        var coords = Transform(uid).Coordinates;

        // Seal the plasmaman: a containment suit + helmet are the only thing
        // standing between it and bursting into flame (handle_environment,
        // plasmaman.dm:61). These slots MUST end up sealed, so a non-containment
        // garment (a role/antag loadout's suit or helmet) is replaced — a
        // plasmaman cannot survive wearing ordinary clothing here.
        EnsureContainmentSlot(uid, "outerClothing", SuitProto, coords);
        EnsureContainmentSlot(uid, "head", HelmetProto, coords);

        // A plasma tank in suit storage is the breathing supply; InternalsSystem
        // auto-switches the mob to it after this handler (plasmaman.dm:52).
        EnsureSlot(uid, "suitstorage", TankProto, coords);

        // The plasmaman survival box (vg13 survival_gear, plasmaman.dm:40):
        // tuck a backup emergency plasma kit into the backpack if one is worn.
        EnsureSurvivalBox(uid, coords);
    }

    private void EnsureSlot(EntityUid uid, string slot, string proto, EntityCoordinates coords)
    {
        if (!_inventory.HasSlot(uid, slot))
            return;

        if (_inventory.TryGetSlotEntity(uid, slot, out _))
            return; // Player loadout already filled this slot; respect it.

        var item = Spawn(proto, coords);
        if (!_inventory.TryEquip(uid, item, slot, silent: true, force: true))
            QueueDel(item);
    }

    /// <summary>
    /// Guarantees a sealing containment garment in one of the two ignition-
    /// critical slots. Unlike <see cref="EnsureSlot"/>, this does not defer to a
    /// loadout: a plasmaman cannot wear ordinary clothing in its suit/head slots
    /// without bursting into flame, so any non-containment item placed there is
    /// removed and replaced with the containment piece. A containment garment the
    /// player already chose (it carries <see cref="PlasmamanContainmentComponent"/>)
    /// is left untouched.
    /// </summary>
    private void EnsureContainmentSlot(EntityUid uid, string slot, string proto, EntityCoordinates coords)
    {
        if (!_inventory.HasSlot(uid, slot))
            return;

        if (_inventory.TryGetSlotEntity(uid, slot, out var existing))
        {
            if (HasComp<PlasmamanContainmentComponent>(existing.Value))
                return; // Already sealed by a containment garment; keep it.

            // Drop the incompatible garment at the plasmaman's feet; it cannot
            // safely wear it. Bail if it somehow can't be removed.
            if (!_inventory.TryUnequip(uid, slot, silent: true, force: true))
                return;
        }

        var item = Spawn(proto, coords);
        if (!_inventory.TryEquip(uid, item, slot, silent: true, force: true))
            QueueDel(item);
    }

    private void EnsureSurvivalBox(EntityUid uid, EntityCoordinates coords)
    {
        if (!_inventory.TryGetSlotEntity(uid, "back", out var backEnt))
            return;

        if (!TryComp<StorageComponent>(backEnt, out var storage))
            return;

        var box = Spawn(SurvivalBoxProto, coords);
        if (!_storage.Insert(backEnt.Value, box, out _, storageComp: storage, playSound: false))
            QueueDel(box);
    }
}
