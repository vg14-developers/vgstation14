using Content.Server.Administration.Logs;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Atmos.Piping.Unary.EntitySystems;
using Content.Server.Audio;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.NodeGroups;
using Content.Server.NodeContainer.Nodes;
using Content.Shared._VG.Atmos.Visuals;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.Examine;
using Content.Shared.Power;
using Robust.Server.GameObjects;

namespace Content.Server._VG.Atmos.Portable;

/// <summary>
/// Drives the portable air pump: ties into pipenets when sat on a
/// <c>GasPort</c>, pressurises or depressurises the tile based on the
/// configured direction, and dumps its contents on destruction.
/// </summary>
public sealed partial class PortableAirPumpSystem : EntitySystem
{
    [Dependency] private GasPortableSystem _gasPortableSystem = default!;
    [Dependency] private GasCanisterSystem _canisterSystem = default!;
    [Dependency] private AtmosphereSystem _atmosphereSystem = default!;
    [Dependency] private TransformSystem _transformSystem = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private AmbientSoundSystem _ambientSound = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private NodeContainerSystem _nodeContainer = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PortableAirPumpComponent, AtmosDeviceUpdateEvent>(OnDeviceUpdated);
        SubscribeLocalEvent<PortableAirPumpComponent, AnchorStateChangedEvent>(OnAnchorChanged);
        SubscribeLocalEvent<PortableAirPumpComponent, PowerChangedEvent>(OnPowerChanged);
        SubscribeLocalEvent<PortableAirPumpComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<PortableAirPumpComponent, DestructionEventArgs>(OnDestroyed);
        SubscribeLocalEvent<PortableAirPumpComponent, GasAnalyzerScanEvent>(OnAnalyzed);
    }

    private void OnDeviceUpdated(EntityUid uid, PortableAirPumpComponent component, ref AtmosDeviceUpdateEvent args)
    {
        if (!component.Enabled)
        {
            UpdateAppearance(uid, IndicatorLit(component), false);
            return;
        }

        // If anchored on a GasPort, equilibrate the internal tank with the pipenet:
        // releasing pumps then draw from a (possibly large) network supply, siphoning
        // dumps captured gas back into the network. Same pattern as PortableScrubber.
        if (_nodeContainer.TryGetNode(uid, component.PortName, out PortablePipeNode? portableNode)
            && portableNode.ConnectionsEnabled)
        {
            _atmosphereSystem.React(component.Air, portableNode);
            if (portableNode.NodeGroup is PipeNet { NodeCount: > 1 } net)
                _canisterSystem.MixContainerWithPipeNet(component.Air, net.Air);
        }

        var running = false;

        if (args.Grid is { } grid)
        {
            var position = _transformSystem.GetGridTilePositionOrDefault(uid);
            var environment = _atmosphereSystem.GetTileMixture(grid, args.Map, position, true);

            if (environment != null)
            {
                running = component.Direction switch
                {
                    PortableAirPumpDirection.Releasing => Release(component, environment),
                    PortableAirPumpDirection.Siphoning => Siphon(component, environment),
                    _ => false,
                };
            }
        }

        UpdateAppearance(uid, IndicatorLit(component), running);
    }

    private bool Release(PortableAirPumpComponent component, GasMixture environment)
    {
        if (environment.Pressure >= component.TargetPressure)
            return false;
        if (component.Air.TotalMoles <= 0)
            return false;

        return _atmosphereSystem.PumpGasTo(component.Air, environment, component.TargetPressure);
    }

    private bool Siphon(PortableAirPumpComponent component, GasMixture environment)
    {
        if (IsFull(component))
            return false;
        if (environment.Pressure <= component.TargetPressure)
            return false;

        // Pull only enough moles to bring the tile down to TargetPressure, capped by
        // the headroom remaining in the internal tank so we never overshoot MaxPressure.
        var pressureDelta = environment.Pressure - component.TargetPressure;
        if (pressureDelta < 0.01f || environment.Temperature <= 0f || environment.TotalMoles <= 0f)
            return false;

        var transferMoles = pressureDelta * environment.Volume / (environment.Temperature * Atmospherics.R);

        var tankHeadroom = (component.MaxPressure - component.Air.Pressure) * component.Air.Volume
            / (environment.Temperature * Atmospherics.R);
        transferMoles = MathF.Min(transferMoles, MathF.Max(0f, tankHeadroom));

        if (transferMoles <= 0f)
            return false;

        _atmosphereSystem.Merge(component.Air, environment.Remove(transferMoles));
        return true;
    }

    private bool IsFull(PortableAirPumpComponent component)
    {
        return component.Air.Pressure >= component.MaxPressure;
    }

    /// <summary>
    /// Indicator light: "full" while siphoning (tank can't take more), "empty"
    /// while releasing (tank can't give any more).
    /// </summary>
    private bool IndicatorLit(PortableAirPumpComponent component)
    {
        return component.Direction switch
        {
            PortableAirPumpDirection.Siphoning => IsFull(component),
            PortableAirPumpDirection.Releasing => component.Air.TotalMoles <= 0f,
            _ => false,
        };
    }

    /// <summary>
    /// Toggle pipenet connectivity when (un)anchored over a <c>GasPort</c>.
    /// </summary>
    private void OnAnchorChanged(EntityUid uid, PortableAirPumpComponent component, ref AnchorStateChangedEvent args)
    {
        if (!_nodeContainer.TryGetNode(uid, component.PortName, out PipeNode? portableNode))
            return;

        portableNode.ConnectionsEnabled = args.Anchored
            && _gasPortableSystem.FindGasPortIn(Transform(uid).GridUid, Transform(uid).Coordinates, out _);

        _appearance.SetData(uid, PortableAirPumpVisuals.IsDraining, portableNode.ConnectionsEnabled);
    }

    private void OnPowerChanged(EntityUid uid, PortableAirPumpComponent component, ref PowerChangedEvent args)
    {
        component.Enabled = args.Powered;
        UpdateAppearance(uid, IndicatorLit(component), args.Powered);
    }

    private void OnExamined(EntityUid uid, PortableAirPumpComponent component, ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var percentage = Math.Round(component.Air.Pressure / component.MaxPressure * 100);
        args.PushMarkup(Loc.GetString("portable-air-pump-fill-level", ("percent", percentage)));
        args.PushMarkup(Loc.GetString(component.Direction == PortableAirPumpDirection.Releasing
            ? "portable-air-pump-mode-release"
            : "portable-air-pump-mode-siphon"));
    }

    /// <summary>
    /// Dump the internal tank into the local environment when destroyed.
    /// </summary>
    private void OnDestroyed(EntityUid uid, PortableAirPumpComponent component, DestructionEventArgs args)
    {
        var environment = _atmosphereSystem.GetContainingMixture(uid, false, true);

        if (environment != null)
            _atmosphereSystem.Merge(environment, component.Air);

        _adminLogger.Add(LogType.CanisterPurged, LogImpact.Medium, $"Portable air pump {ToPrettyString(uid):canister} purged its contents of {component.Air} into the environment.");
        component.Air.Clear();
    }

    private void UpdateAppearance(EntityUid uid, bool isFull, bool isRunning)
    {
        _ambientSound.SetAmbience(uid, isRunning);
        _appearance.SetData(uid, PortableAirPumpVisuals.IsFull, isFull);
        _appearance.SetData(uid, PortableAirPumpVisuals.IsRunning, isRunning);
    }

    private void OnAnalyzed(EntityUid uid, PortableAirPumpComponent component, GasAnalyzerScanEvent args)
    {
        args.GasMixtures ??= new List<(string, GasMixture?)>();
        args.GasMixtures.Add((Name(uid), component.Air));
    }
}
