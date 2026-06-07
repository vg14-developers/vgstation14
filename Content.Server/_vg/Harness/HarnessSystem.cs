using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Content.Shared._vg.Harness;
using Content.Shared.GameTicking;
using Robust.Server;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;

namespace Content.Server._vg.Harness;

/// <summary>
/// Server-side driver of the in-game test harness. Dormant unless the
/// <c>vg.harness.scenario</c> CVar points to a scenario file. On the first client
/// connection it builds a minimal test map, spawns a harness user with hands and an
/// eye, attaches the session, then executes scenario steps over successive ticks.
/// Camera framing is done authoritatively by retargeting the user's eye (replicated
/// to the client); screenshots are delegated to the client over the network. Writes
/// results.json and shuts the server down when the scenario completes.
/// </summary>
public sealed partial class HarnessSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private IMapManager _mapMan = default!;
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private ITileDefinitionManager _tileDef = default!;
    [Dependency] private IBaseServer _server = default!;

    // A ghost-style admin observer: declares hand slots and an eye directly, so it is
    // immediately usable (unlike MobHuman, whose hand slots come from body parts that
    // attach a tick later). Single constant so the harness user is trivial to swap.
    private const string HarnessUserProto = "AdminObserver";
    private const string HarnessLightProto = "LightPostSmall";

    private HarnessScenario? _scenario;
    private string _artifactsDir = string.Empty;
    private HarnessStepExecutor _exec = default!;
    private readonly HarnessRunState _state = new();
    private readonly List<HarnessStepResult> _results = new();

    private enum Phase { Idle, WaitingForClient, Running, AwaitingAck, Done }
    private Phase _phase = Phase.Idle;
    private bool _attached;
    private int _stepIndex;
    private int _waitTicks;
    private string _awaitName = string.Empty;

    public override void Initialize()
    {
        base.Initialize();

        var path = _cfg.GetCVar(HarnessCVars.Scenario);
        if (string.IsNullOrWhiteSpace(path))
            return; // dormant in normal play

        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        _scenario = JsonSerializer.Deserialize<HarnessScenario>(File.ReadAllText(path), opts)
                    ?? throw new Exception($"failed to parse scenario {path}");

        _artifactsDir = string.IsNullOrEmpty(_scenario.ArtifactsDir)
            ? _cfg.GetCVar(HarnessCVars.ArtifactsDir)
            : _scenario.ArtifactsDir;
        if (string.IsNullOrWhiteSpace(_artifactsDir))
            throw new Exception(
                "harness armed but no artifacts dir set (scenario.artifactsDir or vg.harness.artifacts_dir)");
        Directory.CreateDirectory(_artifactsDir);
        Directory.CreateDirectory(Path.Combine(_artifactsDir, "screenshots"));
        Directory.CreateDirectory(Path.Combine(_artifactsDir, "state"));

        _exec = new HarnessStepExecutor(EntityManager);
        SubscribeNetworkEvent<HarnessScreenshotAckEvent>(OnAck);
        _player.PlayerStatusChanged += OnPlayerStatus;

        _phase = Phase.WaitingForClient;
        File.WriteAllText(Path.Combine(_artifactsDir, "server-ready"), "ready");
        Log.Info($"[harness] armed; scenario={_scenario.Name}");
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _player.PlayerStatusChanged -= OnPlayerStatus;
    }

    private void OnPlayerStatus(object? sender, SessionStatusEventArgs args)
    {
        // The dummy ticker auto-joins the session (Connected -> InGame). Attach our
        // harness user to the first session that reaches either state, exactly once.
        if (_attached || _phase != Phase.WaitingForClient)
            return;
        if (args.NewStatus != SessionStatus.Connected && args.NewStatus != SessionStatus.InGame)
            return;

        BuildEnvironmentAndUser(args.Session);
        _attached = true;
        _phase = Phase.Running;
    }

    private void BuildEnvironmentAndUser(ICommonSession session)
    {
        var env = _scenario!.Environment ?? new HarnessEnvironment();
        _map.CreateMap(out var mapId);
        var grid = _mapMan.CreateGridEntity(mapId);

        var tile = new Tile(_tileDef[env.Tiles].TileId);
        var half = env.Size / 2;
        for (var x = -half; x <= half; x++)
        for (var y = -half; y <= half; y++)
            _map.SetTile(grid, new EntityCoordinates(grid.Owner, x, y), tile);

        var center = new EntityCoordinates(grid.Owner, 0, 0);
        if (env.Light)
            SpawnAtPosition(HarnessLightProto, center);

        _state.User = SpawnAtPosition(HarnessUserProto, center);
        _state.SpawnCoords = new EntityCoordinates(grid.Owner, 1, 0);
        _player.SetAttachedEntity(session, _state.User, true);

        // The dummy ticker never runs the content GameTicker, so the client is never
        // told to leave the main menu. Send the same event a real round start would:
        // it makes the client switch to GameplayState and render the world from the
        // attached user's eye (without it, screenshots capture the menu UI instead).
        RaiseNetworkEvent(new TickerJoinGameEvent(), session.Channel);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        switch (_phase)
        {
            case Phase.Running:
                StepUntilBlockedOrDone();
                break;
            case Phase.AwaitingAck:
                break; // resumes in OnAck
            case Phase.Done:
                Finish();
                break;
        }
    }

    private void StepUntilBlockedOrDone()
    {
        var steps = _scenario!.Steps;
        while (_stepIndex < steps.Count)
        {
            if (_waitTicks > 0)
            {
                _waitTicks--;
                return;
            }

            var step = steps[_stepIndex];

            if (step.Op == "wait")
            {
                _waitTicks = step.Ticks ?? 1;
                _stepIndex++;
                return;
            }

            try
            {
                if (!HandleVisualOrAuthoritative(step))
                    return; // visual op switched us to AwaitingAck
                _results.Add(new HarnessStepResult { Index = _stepIndex, Op = step.Op, Ok = true });
            }
            catch (Exception e)
            {
                _results.Add(new HarnessStepResult
                {
                    Index = _stepIndex, Op = step.Op, Ok = false, Message = e.Message
                });
            }

            _stepIndex++;
        }

        _phase = Phase.Done;
    }

    /// <returns>true if the step is complete; false if we are now awaiting an ack.</returns>
    private bool HandleVisualOrAuthoritative(HarnessStep step)
    {
        switch (step.Op)
        {
            case "frameCamera":
            {
                // Server-authoritative: point the harness user's eye at the target.
                // EyeComponent.Target is an AutoNetworkedField, so this replicates to
                // the client viewport (which renders from the attached user's eye).
                var target = _state.Named.TryGetValue(step.Target ?? "", out var t) ? t : _state.User;
                _eye.SetTarget(_state.User, target);
                return true;
            }

            case "screenshot":
            {
                var name = step.Name ?? $"step{_stepIndex}";
                var session = _player.Sessions.Length > 0 ? _player.Sessions[0] : null;
                // Throwing here records a failed result and advances, rather than
                // parking in AwaitingAck forever waiting for an ack that can't come.
                if (session == null)
                    throw new Exception("no client session to screenshot");
                // The client writes the file (its sandboxed user-data dir); we only
                // name the shot. The launcher copies it into the artifacts dir.
                RaiseNetworkEvent(new HarnessScreenshotEvent(name), session.Channel);
                _awaitName = name;
                _phase = Phase.AwaitingAck;
                return false;
            }

            case "dumpState":
                DumpState(step);
                return true;

            default:
                _exec.Execute(step, _state); // authoritative ops
                return true;
        }
    }

    private void OnAck(HarnessScreenshotAckEvent ev, EntitySessionEventArgs args)
    {
        if (_phase != Phase.AwaitingAck || ev.Name != _awaitName)
            return;

        _results.Add(new HarnessStepResult
        {
            Index = _stepIndex, Op = "screenshot", Ok = ev.Ok, Message = ev.Error
        });
        _stepIndex++;
        _phase = Phase.Running;
    }

    private void DumpState(HarnessStep step)
    {
        var target = _state.Named.TryGetValue(step.Target ?? "", out var t) ? t : _state.User;
        var dump = new Dictionary<string, object?>();
        foreach (var comp in EntityManager.GetComponents(target))
        {
            var typeName = comp.GetType().Name;
            if (step.Components != null
                && Array.IndexOf(step.Components, typeName.Replace("Component", "")) < 0
                && Array.IndexOf(step.Components, typeName) < 0)
                continue;
            dump[typeName] = comp.ToString();
        }
        var name = step.Name ?? $"state{_stepIndex}";
        File.WriteAllText(
            Path.Combine(_artifactsDir, "state", $"{name}.json"),
            JsonSerializer.Serialize(dump, new JsonSerializerOptions { WriteIndented = true }));
    }

    private void Finish()
    {
        File.WriteAllText(
            Path.Combine(_artifactsDir, "results.json"),
            JsonSerializer.Serialize(_results, new JsonSerializerOptions { WriteIndented = true }));

        var session = _player.Sessions.Length > 0 ? _player.Sessions[0] : null;
        if (session != null)
            RaiseNetworkEvent(new HarnessQuitEvent(), session.Channel);
        Log.Info($"[harness] complete; {_results.Count} steps");
        _phase = Phase.Idle;
        _server.Shutdown("harness complete");
    }
}
