using Content.Server.Administration.Logs;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Atmos.Piping.Unary.EntitySystems;
using Content.Server.Audio;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.NodeGroups;
using Content.Server.NodeContainer.Nodes;
using Content.Shared._VG.Atmos.Portable;
using Content.Shared._VG.Atmos.Visuals;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.Piping.Unary.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.Examine;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Utility;

namespace Content.Server._VG.Atmos.Portable;

/// <summary>
/// Drives the portable air pump: moves gas between its internal reservoir and
/// the surrounding tile each device tick, mixes with the pipe net when anchored
/// on a connector port, and exposes verbs for direction/power toggles.
/// Mirrors the vg13 powered portable air pump.
/// </summary>
public sealed partial class PortableAirPumpSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmosphereSystem = default!;
    [Dependency] private GasCanisterSystem _canisterSystem = default!;
    [Dependency] private GasPortableSystem _gasPortableSystem = default!;
    [Dependency] private NodeContainerSystem _nodeContainer = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private TransformSystem _transformSystem = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private AmbientSoundSystem _ambientSound = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PortableAirPumpComponent, AtmosDeviceUpdateEvent>(OnDeviceUpdated);
        SubscribeLocalEvent<PortableAirPumpComponent, AnchorStateChangedEvent>(OnAnchorChanged);
        SubscribeLocalEvent<PortableAirPumpComponent, PowerCellChangedEvent>(OnPowerCellChanged);
        SubscribeLocalEvent<PortableAirPumpComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<PortableAirPumpComponent, DestructionEventArgs>(OnDestroyed);
        SubscribeLocalEvent<PortableAirPumpComponent, GasAnalyzerScanEvent>(OnAnalyzed);
        SubscribeLocalEvent<PortableAirPumpComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);

        // Held gas-tank slot.
        SubscribeLocalEvent<PortableAirPumpComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<PortableAirPumpComponent, EntInsertedIntoContainerMessage>(OnContainerModified);
        SubscribeLocalEvent<PortableAirPumpComponent, EntRemovedFromContainerMessage>(OnContainerModified);
        SubscribeLocalEvent<PortableAirPumpComponent, ItemSlotInsertAttemptEvent>(OnInsertAttempt);

        // Bound UI.
        SubscribeLocalEvent<PortableAirPumpComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<PortableAirPumpComponent, PortableAirPumpToggleEnabledMessage>(OnUiToggleEnabled);
        SubscribeLocalEvent<PortableAirPumpComponent, PortableAirPumpToggleDirectionMessage>(OnUiToggleDirection);
        SubscribeLocalEvent<PortableAirPumpComponent, PortableAirPumpChangeTargetPressureMessage>(OnUiChangeTargetPressure);
        SubscribeLocalEvent<PortableAirPumpComponent, PortableAirPumpEjectTankMessage>(OnUiEjectTank);
    }

    private void OnStartup(Entity<PortableAirPumpComponent> ent, ref ComponentStartup args)
    {
        _slots.AddItemSlot(ent.Owner, ent.Comp.ContainerName, ent.Comp.GasTankSlot);
    }

    private void OnContainerModified(EntityUid uid, PortableAirPumpComponent comp, ContainerModifiedMessage args)
    {
        if (args.Container.ID != comp.ContainerName)
            return;

        _appearance.SetData(uid, PortableAirPumpVisuals.IsHolding, args is EntInsertedIntoContainerMessage);
        DirtyUI(uid, comp);
    }

    private void OnInsertAttempt(EntityUid uid, PortableAirPumpComponent comp, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.Slot.ID != comp.ContainerName || args.User == null)
            return;

        // Same guard as the gas canister: only sealed gas tanks may go in.
        if (!TryComp<GasTankComponent>(args.Item, out var gasTank) || gasTank.ReleaseValveOpen)
            args.Cancelled = true;
    }

    private void OnDeviceUpdated(EntityUid uid, PortableAirPumpComponent comp, ref AtmosDeviceUpdateEvent args)
    {
        if (!comp.Enabled)
        {
            UpdateAppearance(uid, comp, false);
            return;
        }

        // Portable: the pump runs off its installed power cell, anchored or not. Spend this
        // tick's charge up front; a missing or flat cell idles the pump just like the switch being off.
        if (!_powerCell.TryUseCharge(uid, comp.PowerDrawWatts * args.dt))
        {
            UpdateAppearance(uid, comp, false);
            return;
        }

        // Mix with the pipe net if we're sitting on a connector port. Mirrors PortableScrubber,
        // gated behind power/enabled so a switched-off pump on a port doesn't silently equalize.
        if (_nodeContainer.TryGetNode(uid, comp.PortName, out PortablePipeNode? portableNode)
            && portableNode.ConnectionsEnabled)
        {
            _atmosphereSystem.React(comp.Air, portableNode);
            if (portableNode.NodeGroup is PipeNet { NodeCount: > 1 } net)
                _canisterSystem.MixContainerWithPipeNet(comp.Air, net.Air);
        }

        // With a tank in the holding slot the pump exchanges with the tank instead of the
        // room (vg13: environment = holding ? holding.air_contents : loc.return_air()).
        GasMixture? environment;
        if (comp.GasTankSlot.Item is { } tank && TryComp<GasTankComponent>(tank, out var tankComp))
        {
            environment = tankComp.Air;
        }
        else if (args.Grid is { } grid)
        {
            var position = _transformSystem.GetGridTilePositionOrDefault(uid);
            environment = _atmosphereSystem.GetTileMixture(grid, args.Map, position, true);
        }
        else
        {
            environment = null;
        }

        if (environment == null)
        {
            UpdateAppearance(uid, comp, false);
            return;
        }

        var result = comp.Direction switch
        {
            PortableAirPumpDirection.Releasing => PumpRelease(comp, environment, args.dt),
            PortableAirPumpDirection.Siphoning => PumpSiphon(comp, environment, args.dt),
            _ => PumpTickResult.Idle,
        };

        if (result == PumpTickResult.Done)
        {
            // The pump met its goal: the tile/tank reached the target pressure, or siphoning
            // topped off the reservoir. Latch the switch off so it stops draining the cell, and
            // push the new state so an open UI flips its power readout to "off" as well.
            comp.Enabled = false;
            _adminLogger.Add(LogType.AtmosDeviceSetting, LogImpact.Low,
                $"Portable air pump {ToPrettyString(uid):pump} switched itself off after reaching its target.");
            UpdateAppearance(uid, comp, false);
            DirtyUI(uid, comp);
            return;
        }

        var moved = result == PumpTickResult.Moved;
        UpdateAppearance(uid, comp, moved);

        // Keep an open UI's reservoir/tank pressure readouts live while we're pumping.
        if (moved)
            DirtyUI(uid, comp);
    }

    /// <summary>
    /// Outcome of a single pump tick, used to decide whether the pump keeps running.
    /// </summary>
    private enum PumpTickResult : byte
    {
        /// <summary>Gas moved this tick; keep running.</summary>
        Moved,

        /// <summary>Nothing moved, but the goal isn't met (empty reservoir, vacuum source, …); keep running.</summary>
        Idle,

        /// <summary>Target pressure reached, or the reservoir filled up: switch the pump off.</summary>
        Done,
    }

    /// <summary>
    /// Pump gas from the internal reservoir into the environment until the environment
    /// reaches <see cref="PortableAirPumpComponent.TargetPressure"/>.
    /// </summary>
    /// <returns>The tick outcome — see <see cref="PumpTickResult"/>.</returns>
    private PumpTickResult PumpRelease(PortableAirPumpComponent comp, GasMixture environment, float dt)
    {
        if (dt <= 0f)
            return PumpTickResult.Idle;

        var room = comp.TargetPressure - environment.Pressure;
        if (room <= 0f)
            return PumpTickResult.Done; // environment already at/above target: pressurize goal met

        // No gas (or no temperature) left to push: nothing to do this tick, but the goal isn't met,
        // so keep the pump running rather than latching it off — a refilled reservoir resumes work.
        if (comp.Air.Pressure <= 0f || comp.Air.Temperature <= 0f)
            return PumpTickResult.Idle;

        var pressureDelta = MathF.Min(dt * comp.TargetPressureChange, room);

        // Moles needed to raise the environment by pressureDelta, at the source's temperature.
        // Mirrors GasVentPumpSystem.OnGasVentPumpUpdated (Releasing branch).
        var transferMoles = pressureDelta * environment.Volume / (comp.Air.Temperature * Atmospherics.R);

        // Cap by how many moles are actually in the reservoir, so we never push it negative.
        transferMoles = MathF.Min(transferMoles, comp.Air.TotalMoles);
        if (transferMoles <= 0f)
            return PumpTickResult.Idle;

        _atmosphereSystem.Merge(environment, comp.Air.Remove(transferMoles));
        return PumpTickResult.Moved;
    }

    /// <summary>
    /// Pull gas from the environment into the internal reservoir until the environment
    /// drops to <see cref="PortableAirPumpComponent.TargetPressure"/>, refusing past the hard cap.
    /// </summary>
    /// <returns>The tick outcome — see <see cref="PumpTickResult"/>.</returns>
    private PumpTickResult PumpSiphon(PortableAirPumpComponent comp, GasMixture environment, float dt)
    {
        if (dt <= 0f)
            return PumpTickResult.Idle;

        // Reservoir is at its cap: it can't take any more, so the siphon job is finished.
        if (comp.Air.Pressure >= comp.MaxPressure)
            return PumpTickResult.Done;

        var room = environment.Pressure - comp.TargetPressure;
        if (room <= 0f)
            return PumpTickResult.Done; // environment already at/below target: depressurize goal met

        // Past the checks above the environment is above target, so it holds gas; only a zero/absolute-
        // zero source temperature can stop us now, and that's transient (don't latch the pump off).
        if (environment.Temperature <= 0f)
            return PumpTickResult.Idle;

        var pressureDelta = MathF.Min(dt * comp.TargetPressureChange, room);
        // Also clamp by remaining headroom in the reservoir.
        pressureDelta = MathF.Min(pressureDelta, comp.MaxPressure - comp.Air.Pressure);
        if (pressureDelta <= 0f)
            return PumpTickResult.Done; // no reservoir headroom left: treat as filled

        // Mirrors GasVentPumpSystem.OnGasVentPumpUpdated (Siphoning branch): moles needed
        // to raise the *reservoir* pressure by pressureDelta, evaluated at the source temp.
        var transferMoles = pressureDelta * comp.Air.Volume / (environment.Temperature * Atmospherics.R);

        transferMoles = MathF.Min(transferMoles, environment.TotalMoles);
        if (transferMoles <= 0f)
            return PumpTickResult.Idle;

        _atmosphereSystem.Merge(comp.Air, environment.Remove(transferMoles));
        return PumpTickResult.Moved;
    }

    private void OnAnchorChanged(EntityUid uid, PortableAirPumpComponent comp, ref AnchorStateChangedEvent args)
    {
        if (!_nodeContainer.TryGetNode(uid, comp.PortName, out PipeNode? portableNode))
            return;

        // Match PortableScrubber: only enable the port connection if the floor port exists too.
        var xform = Transform(uid);
        var connected = args.Anchored
                        && _gasPortableSystem.FindGasPortIn(xform.GridUid, xform.Coordinates, out _);
        portableNode.ConnectionsEnabled = connected;
        _appearance.SetData(uid, PortableAirPumpVisuals.IsDraining, connected);
    }

    private void OnPowerCellChanged(EntityUid uid, PortableAirPumpComponent comp, ref PowerCellChangedEvent args)
    {
        // A cell was inserted, removed, or swapped: refresh the running visual and the open UI's charge readout.
        UpdateAppearance(uid, comp, comp.Enabled && HasUsableCharge(uid));
        DirtyUI(uid, comp);
    }

    /// <summary>
    /// Examine output: reservoir fill % and current mode/target pressure.
    /// </summary>
    private void OnExamined(EntityUid uid, PortableAirPumpComponent comp, ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var percentage = Math.Round(comp.Air.Pressure / comp.MaxPressure * 100f);
        args.PushMarkup(Loc.GetString("portable-air-pump-fill-level", ("percent", percentage)));

        var modeKey = comp.Direction == PortableAirPumpDirection.Releasing
            ? "portable-air-pump-mode-pressurizing"
            : "portable-air-pump-mode-depressurizing";
        args.PushMarkup(Loc.GetString(modeKey,
            ("target", Math.Round(comp.TargetPressure))));
    }

    /// <summary>
    /// On destruction, vent the reservoir into the surrounding tile to avoid swallowing gas.
    /// If we're somewhere with no containing mixture (nullspace), leave the reservoir intact
    /// so any container code can still see what was inside instead of silently deleting it.
    /// </summary>
    private void OnDestroyed(EntityUid uid, PortableAirPumpComponent comp, DestructionEventArgs args)
    {
        var environment = _atmosphereSystem.GetContainingMixture(uid, false, true);
        if (environment == null)
            return;

        _atmosphereSystem.Merge(environment, comp.Air);
        _adminLogger.Add(LogType.CanisterPurged, LogImpact.Medium,
            $"Portable air pump {ToPrettyString(uid):pump} purged its contents of {comp.Air} into the environment.");
        comp.Air.Clear();
    }

    private void OnAnalyzed(EntityUid uid, PortableAirPumpComponent comp, GasAnalyzerScanEvent args)
    {
        args.GasMixtures ??= new List<(string, GasMixture?)>();
        args.GasMixtures.Add((Name(uid), comp.Air));

        // Show the held tank's contents too, like the gas canister does.
        if (comp.GasTankSlot.Item is { } tank && TryComp<GasTankComponent>(tank, out var tankComp))
            args.GasMixtures.Add((Name(tank), tankComp.Air));
    }

    private void OnGetVerbs(Entity<PortableAirPumpComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        var uid = ent.Owner;
        var comp = ent.Comp;
        var user = args.User;

        // Toggle power.
        args.Verbs.Add(new AlternativeVerb
        {
            Text = comp.Enabled
                ? Loc.GetString("portable-air-pump-verb-disable")
                : Loc.GetString("portable-air-pump-verb-enable"),
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/activate.svg.192dpi.png")),
            Priority = 2,
            Act = () =>
            {
                comp.Enabled = !comp.Enabled;
                _adminLogger.Add(LogType.AtmosDeviceSetting, LogImpact.Low,
                    $"{ToPrettyString(user):user} {(comp.Enabled ? "enabled" : "disabled")} portable air pump {ToPrettyString(uid):pump}");
                UpdateAppearance(uid, comp, comp.Enabled && HasUsableCharge(uid));
                DirtyUI(uid, comp);
            },
        });

        // Toggle direction.
        args.Verbs.Add(new AlternativeVerb
        {
            Text = comp.Direction == PortableAirPumpDirection.Releasing
                ? Loc.GetString("portable-air-pump-verb-switch-siphon")
                : Loc.GetString("portable-air-pump-verb-switch-release"),
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/rotate_cw.svg.192dpi.png")),
            Priority = 1,
            Act = () =>
            {
                comp.Direction = comp.Direction == PortableAirPumpDirection.Releasing
                    ? PortableAirPumpDirection.Siphoning
                    : PortableAirPumpDirection.Releasing;
                _adminLogger.Add(LogType.AtmosDeviceSetting, LogImpact.Low,
                    $"{ToPrettyString(user):user} switched portable air pump {ToPrettyString(uid):pump} to {comp.Direction}");
                UpdateAppearance(uid, comp, comp.Enabled && HasUsableCharge(uid));
                DirtyUI(uid, comp);
            },
        });

        // Eject the held gas tank (vg13 AltClick).
        if (comp.GasTankSlot.Item != null)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("portable-air-pump-verb-eject-tank"),
                Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/eject.svg.192dpi.png")),
                Priority = 3,
                Act = () => _slots.TryEjectToHands(uid, comp.GasTankSlot, user, excludeUserAudio: true),
            });
        }
    }

    private void OnUiOpened(Entity<PortableAirPumpComponent> ent, ref BoundUIOpenedEvent args)
    {
        DirtyUI(ent.Owner, ent.Comp);
    }

    private void OnUiToggleEnabled(Entity<PortableAirPumpComponent> ent, ref PortableAirPumpToggleEnabledMessage args)
    {
        ent.Comp.Enabled = args.Enabled;
        _adminLogger.Add(LogType.AtmosDeviceSetting, LogImpact.Low,
            $"{ToPrettyString(args.Actor):user} {(ent.Comp.Enabled ? "enabled" : "disabled")} portable air pump {ToPrettyString(ent):pump}");
        UpdateAppearance(ent.Owner, ent.Comp, ent.Comp.Enabled && HasUsableCharge(ent.Owner));
        DirtyUI(ent.Owner, ent.Comp);
    }

    private void OnUiToggleDirection(Entity<PortableAirPumpComponent> ent, ref PortableAirPumpToggleDirectionMessage args)
    {
        ent.Comp.Direction = args.Releasing
            ? PortableAirPumpDirection.Releasing
            : PortableAirPumpDirection.Siphoning;
        _adminLogger.Add(LogType.AtmosDeviceSetting, LogImpact.Low,
            $"{ToPrettyString(args.Actor):user} switched portable air pump {ToPrettyString(ent):pump} to {ent.Comp.Direction}");
        UpdateAppearance(ent.Owner, ent.Comp, ent.Comp.Enabled && HasUsableCharge(ent.Owner));
        DirtyUI(ent.Owner, ent.Comp);
    }

    private void OnUiChangeTargetPressure(Entity<PortableAirPumpComponent> ent, ref PortableAirPumpChangeTargetPressureMessage args)
    {
        ent.Comp.TargetPressure = Math.Clamp(args.Pressure, ent.Comp.MinTargetPressure, ent.Comp.MaxTargetPressure);
        _adminLogger.Add(LogType.AtmosDeviceSetting, LogImpact.Low,
            $"{ToPrettyString(args.Actor):user} set portable air pump {ToPrettyString(ent):pump} target pressure to {ent.Comp.TargetPressure}");
        DirtyUI(ent.Owner, ent.Comp);
    }

    private void OnUiEjectTank(Entity<PortableAirPumpComponent> ent, ref PortableAirPumpEjectTankMessage args)
    {
        if (ent.Comp.GasTankSlot.Item == null)
            return;

        _slots.TryEjectToHands(ent.Owner, ent.Comp.GasTankSlot, args.Actor, excludeUserAudio: true);
        DirtyUI(ent.Owner, ent.Comp);
    }

    /// <summary>Push the current pump state to any open UI.</summary>
    private void DirtyUI(EntityUid uid, PortableAirPumpComponent comp)
    {
        var portConnected = _nodeContainer.TryGetNode(uid, comp.PortName, out PortablePipeNode? portNode)
                            && portNode.ConnectionsEnabled
                            && portNode.NodeGroup is PipeNet { NodeCount: > 1 };

        string? tankLabel = null;
        var tankPressure = 0f;
        if (comp.GasTankSlot.Item is { } tank && TryComp<GasTankComponent>(tank, out var tankComp))
        {
            tankLabel = Name(tank);
            tankPressure = tankComp.Air.Pressure;
        }

        var hasCell = false;
        var chargePercent = 0f;
        if (_powerCell.TryGetBatteryFromSlot(uid, out var cell))
        {
            hasCell = true;
            chargePercent = _battery.GetChargeLevel(cell.Value.AsNullable()) * 100f;
        }

        _ui.SetUiState(uid, PortableAirPumpUiKey.Key, new PortableAirPumpBoundUserInterfaceState(
            comp.Air.Pressure,
            portConnected,
            comp.Enabled,
            comp.Direction == PortableAirPumpDirection.Releasing,
            comp.TargetPressure,
            comp.MinTargetPressure,
            comp.MaxTargetPressure,
            tankLabel,
            tankPressure,
            hasCell,
            chargePercent));
    }

    /// <summary>True when a power cell with charge to spare is installed — drives the running visual and UI state outside the tick.</summary>
    private bool HasUsableCharge(EntityUid uid)
        => _powerCell.TryGetBatteryFromSlot(uid, out var battery)
           && _battery.GetCharge(battery.Value.AsNullable()) > 0f;

    private void UpdateAppearance(EntityUid uid, PortableAirPumpComponent comp, bool isRunning)
    {
        _ambientSound.SetAmbience(uid, isRunning);
        _appearance.SetData(uid, PortableAirPumpVisuals.IsRunning, isRunning);
        _appearance.SetData(uid, PortableAirPumpVisuals.IsReleasing,
            comp.Direction == PortableAirPumpDirection.Releasing);
    }
}
