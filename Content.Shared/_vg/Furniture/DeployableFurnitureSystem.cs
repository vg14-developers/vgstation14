using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Tools.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;

namespace Content.Shared._vg.Furniture;

/// <summary>
/// The carryable-parts ↔ deployed-structure assembly loop ported from vg13.
///
/// Deploy: using a <see cref="DeployableFurnitureComponent"/> item in hand spawns its structure
/// on the user's tile and deletes the item — vg13 <c>rack_parts/attack_self</c>
/// (code/game/objects/items/weapons/table_rack_parts.dm:226).
///
/// Disassemble: wrenching a <see cref="DisassemblesIntoComponent"/> structure spawns its parts
/// item and deletes the structure — vg13 <c>/obj/structure/rack/attackby</c>
/// (code/game/objects/structures/tables_racks.dm:840). vg13 does this instantly (no do_after).
/// </summary>
public sealed partial class DeployableFurnitureSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private INetManager _net = default!;

    /// <summary>
    /// The tool quality carried by wrenches. vg13 disassembly gates on <c>W.is_wrench(user)</c>.
    /// </summary>
    private const string WrenchQuality = "Anchoring";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DeployableFurnitureComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<DisassemblesIntoComponent, InteractUsingEvent>(OnInteractUsing);
    }

    private void OnUseInHand(Entity<DeployableFurnitureComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        // vg13 spawns the structure on the user's turf. Spawn at the user's tile and delete the item.
        var coords = _transform.GetMoverCoordinates(args.User);

        if (_net.IsServer)
            Spawn(ent.Comp.Structure, coords);

        PredictedQueueDel(ent.Owner);
        args.Handled = true;
    }

    private void OnInteractUsing(Entity<DisassemblesIntoComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (!_tool.HasQuality(args.Used, WrenchQuality))
            return;

        // vg13 wrench-disassembly is instant: destroy(TRUE) drops the parts item.
        _audio.PlayPredicted(new SoundPathSpecifier("/Audio/Items/ratchet.ogg"), ent, args.User);

        var coords = Transform(ent).Coordinates;
        if (_net.IsServer)
        {
            var parts = Spawn(ent.Comp.Parts, coords);
            _hands.TryPickupAnyHand(args.User, parts);
        }

        PredictedQueueDel(ent.Owner);
        args.Handled = true;
    }
}
