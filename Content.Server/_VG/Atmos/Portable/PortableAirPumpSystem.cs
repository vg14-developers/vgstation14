using Content.Server.Administration.Logs;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Atmos.Piping.Unary.EntitySystems;
using Content.Server.Audio;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.NodeGroups;
using Content.Server.NodeContainer.Nodes;
using Content.Server.Power.EntitySystems;
using Content.Shared._VG.Atmos.Visuals;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.Piping.Unary.Components;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.Examine;
using Content.Shared.Power;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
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
    [Dependency] private PowerReceiverSystem _powerReceiver = default!;
    [Dependency] private TransformSystem _transformSystem = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private AmbientSoundSystem _ambientSound = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PortableAirPumpComponent, AtmosDeviceUpdateEvent>(OnDeviceUpdated);
        SubscribeLocalEvent<PortableAirPumpComponent, AnchorStateChangedEvent>(OnAnchorChanged);
        SubscribeLocalEvent<PortableAirPumpComponent, PowerChangedEvent>(OnPowerChanged);
        SubscribeLocalEvent<PortableAirPumpComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<PortableAirPumpComponent, DestructionEventArgs>(OnDestroyed);
        SubscribeLocalEvent<PortableAirPumpComponent, GasAnalyzerScanEvent>(OnAnalyzed);
        SubscribeLocalEvent<PortableAirPumpComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
    }

    private void OnDeviceUpdated(EntityUid uid, PortableAirPumpComponent comp, ref AtmosDeviceUpdateEvent args)
    {
        if (!comp.Enabled || !_powerReceiver.IsPowered(uid))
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

        if (args.Grid is not { } grid)
        {
            UpdateAppearance(uid, comp, false);
            return;
        }

        var position = _transformSystem.GetGridTilePositionOrDefault(uid);
        var environment = _atmosphereSystem.GetTileMixture(grid, args.Map, position, true);
        if (environment == null)
        {
            UpdateAppearance(uid, comp, false);
            return;
        }

        var moved = comp.Direction switch
        {
            PortableAirPumpDirection.Releasing => PumpRelease(comp, environment, args.dt),
            PortableAirPumpDirection.Siphoning => PumpSiphon(comp, environment, args.dt),
            _ => false,
        };

        UpdateAppearance(uid, comp, moved);
    }

    /// <summary>
    /// Pump gas from the internal reservoir into the environment until the environment
    /// reaches <see cref="PortableAirPumpComponent.TargetPressure"/>.
    /// </summary>
    /// <returns>True if any gas was moved this tick.</returns>
    private bool PumpRelease(PortableAirPumpComponent comp, GasMixture environment, float dt)
    {
        if (dt <= 0f || comp.Air.Pressure <= 0f || comp.Air.Temperature <= 0f)
            return false;

        var room = comp.TargetPressure - environment.Pressure;
        if (room <= 0f)
            return false;

        var pressureDelta = MathF.Min(dt * comp.TargetPressureChange, room);
        if (pressureDelta <= 0f)
            return false;

        // Moles needed to raise the environment by pressureDelta, at the source's temperature.
        // Mirrors GasVentPumpSystem.OnGasVentPumpUpdated (Releasing branch).
        var transferMoles = pressureDelta * environment.Volume / (comp.Air.Temperature * Atmospherics.R);

        // Cap by how many moles are actually in the reservoir, so we never push it negative.
        transferMoles = MathF.Min(transferMoles, comp.Air.TotalMoles);
        if (transferMoles <= 0f)
            return false;

        _atmosphereSystem.Merge(environment, comp.Air.Remove(transferMoles));
        return true;
    }

    /// <summary>
    /// Pull gas from the environment into the internal reservoir until the environment
    /// drops to <see cref="PortableAirPumpComponent.TargetPressure"/>, refusing past the hard cap.
    /// </summary>
    /// <returns>True if any gas was moved this tick.</returns>
    private bool PumpSiphon(PortableAirPumpComponent comp, GasMixture environment, float dt)
    {
        if (dt <= 0f || environment.Pressure <= 0f || environment.Temperature <= 0f)
            return false;

        if (comp.Air.Pressure >= comp.MaxPressure)
            return false;

        var room = environment.Pressure - comp.TargetPressure;
        if (room <= 0f)
            return false;

        var pressureDelta = MathF.Min(dt * comp.TargetPressureChange, room);
        // Also clamp by remaining headroom in the reservoir.
        pressureDelta = MathF.Min(pressureDelta, comp.MaxPressure - comp.Air.Pressure);
        if (pressureDelta <= 0f)
            return false;

        // Mirrors GasVentPumpSystem.OnGasVentPumpUpdated (Siphoning branch): moles needed
        // to raise the *reservoir* pressure by pressureDelta, evaluated at the source temp.
        var transferMoles = pressureDelta * comp.Air.Volume / (environment.Temperature * Atmospherics.R);

        transferMoles = MathF.Min(transferMoles, environment.TotalMoles);
        if (transferMoles <= 0f)
            return false;

        _atmosphereSystem.Merge(comp.Air, environment.Remove(transferMoles));
        return true;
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

    private void OnPowerChanged(EntityUid uid, PortableAirPumpComponent comp, ref PowerChangedEvent args)
    {
        UpdateAppearance(uid, comp, args.Powered && comp.Enabled);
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
                UpdateAppearance(uid, comp, comp.Enabled && _powerReceiver.IsPowered(uid));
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
                UpdateAppearance(uid, comp, comp.Enabled && _powerReceiver.IsPowered(uid));
            },
        });
    }

    private void UpdateAppearance(EntityUid uid, PortableAirPumpComponent comp, bool isRunning)
    {
        _ambientSound.SetAmbience(uid, isRunning);
        _appearance.SetData(uid, PortableAirPumpVisuals.IsRunning, isRunning);
        _appearance.SetData(uid, PortableAirPumpVisuals.IsFull,
            comp.Direction == PortableAirPumpDirection.Siphoning && comp.Air.Pressure >= comp.MaxPressure);
        _appearance.SetData(uid, PortableAirPumpVisuals.IsReleasing,
            comp.Direction == PortableAirPumpDirection.Releasing);
    }
}
