using Content.Shared._vg.Teleportation.Components;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;

namespace Content.Shared._vg.Teleportation.Systems;

/// <summary>
/// Shared behaviour for the teleporter hub pad and tracking beacon: engaging/disengaging the
/// pad and the examine text on both. The actual teleport-on-step is server-only and lives in
/// the server-side subclass, because picking a destination beacon out of PVS isn't predictable.
/// Mirrors vg13's <c>/obj/machinery/teleport/station</c> engage/disengage flow
/// (code/game/machinery/teleporter.dm:419) condensed onto the pad itself.
/// </summary>
public abstract partial class SharedTeleporterHubSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TeleporterHubComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<TeleporterHubComponent, ExaminedEvent>(OnHubExamined);
        SubscribeLocalEvent<TrackingBeaconComponent, ExaminedEvent>(OnBeaconExamined);
    }

    private void OnActivate(Entity<TeleporterHubComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        SetEngaged(ent, !ent.Comp.Engaged);

        var msg = ent.Comp.Engaged ? "teleporter-hub-engaged" : "teleporter-hub-disengaged";
        _popup.PopupClient(Loc.GetString(msg), ent, args.User);
        args.Handled = true;
    }

    /// <summary>
    /// Engages or disengages the hub pad. A disengaged pad never teleports — mirrors vg13's
    /// station controller engage/disengage toggling the hub's <c>engaged</c> flag
    /// (teleporter.dm:419 / :433).
    /// </summary>
    public void SetEngaged(Entity<TeleporterHubComponent> ent, bool engaged)
    {
        if (ent.Comp.Engaged == engaged)
            return;

        ent.Comp.Engaged = engaged;
        Dirty(ent);
        UpdateAppearance(ent);
    }

    private void OnHubExamined(Entity<TeleporterHubComponent> ent, ref ExaminedEvent args)
    {
        using (args.PushGroup(nameof(TeleporterHubComponent)))
        {
            args.PushMarkup(Loc.GetString("teleporter-hub-examine-frequency", ("frequency", ent.Comp.Frequency)));
            var state = ent.Comp.Engaged ? "teleporter-hub-examine-engaged" : "teleporter-hub-examine-disengaged";
            args.PushMarkup(Loc.GetString(state));
        }
    }

    private void OnBeaconExamined(Entity<TrackingBeaconComponent> ent, ref ExaminedEvent args)
    {
        // vg13 /obj/item/beacon/examine (beacon.dm:23) tells the user the beacon's frequency.
        args.PushMarkup(Loc.GetString("tracking-beacon-examine-frequency", ("frequency", ent.Comp.Frequency)));
    }

    protected virtual void UpdateAppearance(Entity<TeleporterHubComponent> ent)
    {
    }
}
