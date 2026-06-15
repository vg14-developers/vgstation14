using Content.Shared._vg.Chemistry.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Popups;
using Content.Shared.Verbs;

namespace Content.Server._vg.Chemistry;

/// <summary>
/// Exposes an alt-click "Draw" verb on reagent vessels marked with
/// <see cref="DrawableReagentVesselComponent"/>, draining the vessel into a held
/// refillable container. See the component for the vg13 parity rationale.
/// </summary>
public sealed partial class DrawableReagentVesselSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SolutionTransferSystem _transfer = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DrawableReagentVesselComponent, GetVerbsEvent<AlternativeVerb>>(OnGetAltVerbs);
    }

    private void OnGetAltVerbs(Entity<DrawableReagentVesselComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Using is not { } used)
            return;

        // The vessel must actually be drainable, and the held item must be a refillable
        // container that opts into transfers and can currently receive.
        if (!HasComp<DrainableSolutionComponent>(ent))
            return;

        if (!HasComp<RefillableSolutionComponent>(used)
            || !TryComp<SolutionTransferComponent>(used, out var transfer)
            || !transfer.CanReceive)
            return;

        var user = args.User;
        var vessel = ent.Owner;
        var amount = transfer.TransferAmount;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("comp-drawable-reagent-vessel-verb-draw"),
            // High priority so an alt-click (which runs the top alt-verb) draws out
            // rather than firing some unrelated default verb on the structure.
            Priority = 10,
            Act = () => Draw(vessel, used, user, amount),
        });
    }

    private void Draw(EntityUid vessel, EntityUid container, EntityUid user, FixedPoint2 amount)
    {
        if (!_solution.TryGetDrainableSolution(vessel, out var source, out _))
            return;

        if (!_solution.TryGetRefillableSolution(container, out var target, out _))
            return;

        // Respect the receiving container's per-transfer cap, mirroring SolutionTransferSystem.
        if (TryComp<RefillableSolutionComponent>(container, out var refill) && refill.MaxRefill is { } maxRefill)
            amount = FixedPoint2.Min(amount, maxRefill);

        // Transfer() raises its own failure popups (source empty / target full / cancelled).
        var transferred = _transfer.Transfer(new SolutionTransferData(user, vessel, source.Value, container, target.Value, amount));
        if (transferred <= 0)
            return;

        _popup.PopupEntity(
            Loc.GetString("comp-drawable-reagent-vessel-draw-success", ("amount", transferred), ("vessel", vessel)),
            container,
            user);
    }
}
