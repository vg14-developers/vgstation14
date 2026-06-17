using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._vg.MassMedia;
using Content.Server.Station.Systems;
using Content.Shared._vg.MassMedia;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._vg;

[TestFixture]
[TestOf(typeof(NewscasterSystem))]
public sealed class NewscasterTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly NewscasterSystem _newscaster = default!;
    [SidedDependency(Side.Server)] private readonly FeedNetworkSystem _feed = default!;
    [SidedDependency(Side.Server)] private readonly StationSystem _stationSys = default!;

    // Minimal station prototype – inherits BaseStation so StationDataComponent is present.
    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  id: NewscasterTestStation
  parent: BaseStation
- type: entity
  id: NewscasterTestPaper
  components:
  - type: Item
";

    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Create a minimal (map → grid → station) topology so that
    /// <see cref="SharedStationSystem.GetOwningStation"/> resolves for entities spawned on the grid.
    /// Must be called inside a <c>Server.WaitAssertion</c> or <c>Server.WaitPost</c> lambda.
    /// </summary>
    private (EntityUid Station, EntityUid Grid) SetupStationGrid()
    {
        var mapSys = SEntMan.System<SharedMapSystem>();
        var mapMan = Server.ResolveDependency<IMapManager>();

        // Create a map and a grid that belongs to it.
        mapSys.CreateMap(out var mapId);
        var gridEnt = mapMan.CreateGridEntity(mapId);

        // Place one tile so that entities SpawnAtPosition'd here receive a valid GridUid
        // on their TransformComponent. Without a tile the entity floats off-grid and
        // GetOwningStation cannot resolve the station.  (Pattern from EntityTest.cs.)
        mapSys.SetTile(gridEnt.Owner, gridEnt.Comp, Vector2i.Zero, new Tile(1));

        // Spawn the station entity (StationDataComponent comes via BaseStation).
        var station = SEntMan.Spawn("NewscasterTestStation");

        // Link the grid to the station – this adds StationMemberComponent to the grid.
        _stationSys.AddGridToStation(station, gridEnt.Owner);

        return (station, gridEnt.Owner);
    }

    // ── Existing tests ────────────────────────────────────────────────────────

    /// <summary>State built for an unprivileged user grants no command/security powers and reports the paper budget.
    /// (Channel passthrough is trivial and station-scoped seeding is covered by FeedNetworkTest.)</summary>
    [Test]
    public async Task BuildStateGrantsNoPowersAndReportsPaperForPlainUser()
    {
        await Server.WaitAssertion(() =>
        {
            // A bare entity has no owning station; the test asserts the no-station path is graceful
            // and the privileged flags are false. (Station-scoped seeding is covered in FeedNetworkTest.)
            var caster = SEntMan.Spawn();
            var comp = SEntMan.EnsureComponent<NewscasterComponent>(caster);
            var user = SEntMan.Spawn();

            var state = _newscaster.BuildState((caster, comp), user);

            Assert.That(state.CanCensor, Is.False);
            Assert.That(state.CanDNotice, Is.False);
            Assert.That(state.CanWanted, Is.False);
            Assert.That(state.PaperRemaining, Is.EqualTo(15));

            SEntMan.DeleteEntity(caster);
            SEntMan.DeleteEntity(user);
        });
    }

    /// <summary>A user without Command access cannot censor a channel via the machine (server-side gate).
    /// vg13 capability-gating (newscaster.dm:148-161).</summary>
    [Test]
    public async Task CensorRejectedWithoutCommandAccess()
    {
        await Server.WaitAssertion(() =>
        {
            var caster = SEntMan.Spawn();
            var comp = SEntMan.EnsureComponent<NewscasterComponent>(caster);
            var user = SEntMan.Spawn(); // no access

            var censored = _newscaster.TryCensorChannelFrom((caster, comp), user, "Tau Ceti Daily", censor: true);

            Assert.That(censored, Is.False, "No Command access => censor refused.");

            SEntMan.DeleteEntity(caster);
            SEntMan.DeleteEntity(user);
        });
    }

    /// <summary>A wanted issue on a non-security caster is rejected (SecurityUnit gate).
    /// vg13 securityCaster gating (newscaster.dm:154).</summary>
    [Test]
    public async Task WantedRejectedOnNonSecurityCaster()
    {
        await Server.WaitAssertion(() =>
        {
            var caster = SEntMan.Spawn();
            var comp = SEntMan.EnsureComponent<NewscasterComponent>(caster);
            // SecurityUnit defaults to false; user has no security access anyway
            var user = SEntMan.Spawn();

            var issued = _newscaster.TryIssueWantedFrom((caster, comp), user, "John Doe", "Wanted for theft.", photoDescription: null);

            Assert.That(issued, Is.False, "Non-security caster => wanted refused.");

            SEntMan.DeleteEntity(caster);
            SEntMan.DeleteEntity(user);
        });
    }

    // ── Consumer-side alert tests ─────────────────────────────────────────────

    /// <summary>
    /// Posting a story to the station's feed network sets <see cref="NewscasterComponent.AlertUntil"/>
    /// to approximately <c>CurTime + 50 s</c> on every caster that belongs to that station.
    /// vg13 newsAlert (newscaster.dm:751-757).
    /// </summary>
    [Test]
    public async Task StoryAlertSetsAlertUntilOnCaster()
    {
        EntityUid caster = default;
        NewscasterComponent comp = default!;

        await Server.WaitAssertion(() =>
        {
            var (station, grid) = SetupStationGrid();

            // Spawn the caster on the station grid so GetOwningStation resolves.
            caster = SEntMan.SpawnAtPosition(null, new EntityCoordinates(grid, 0, 0));
            comp = SEntMan.EnsureComponent<NewscasterComponent>(caster);

            // Set up a channel and post a story – this fires FeedStoryPostedEvent.
            _feed.CreateChannel(station, "VoidCast", "Alice", locked: false, out _);
            _feed.PostStory(station, "VoidCast", "Alice", "Breaking News", "Something happened.", out _);
        });

        await Server.WaitAssertion(() =>
        {
            var now = SGameTiming.CurTime;

            Assert.That(comp.AlertUntil, Is.Not.Null,
                "AlertUntil must be set after a story is posted to the caster's station.");

            // vg13 alert_delay = 500 ds = 50 s. Allow ±10 s tolerance for tick granularity.
            Assert.That(comp.AlertUntil!.Value, Is.InRange(now + TimeSpan.FromSeconds(35), now + TimeSpan.FromSeconds(65)),
                "AlertUntil should be approximately CurTime + 50 s.");
        });
    }

    /// <summary>
    /// A wanted alert from the station's feed network is delivered only to casters whose
    /// <see cref="NewscasterComponent.SecurityUnit"/> is <c>true</c>.
    /// Plain casters on the same station must remain un-alerted.
    /// vg13 securityCaster gating (newscaster.dm:154).
    /// </summary>
    [Test]
    public async Task WantedAlertIsSecurityCasterOnly()
    {
        EntityUid plainCaster = default;
        NewscasterComponent plainComp = default!;
        EntityUid secCaster = default;
        NewscasterComponent secComp = default!;

        await Server.WaitAssertion(() =>
        {
            var (station, grid) = SetupStationGrid();
            var coords = new EntityCoordinates(grid, 0, 0);

            // Plain caster – SecurityUnit stays false (default).
            plainCaster = SEntMan.SpawnAtPosition(null, coords);
            plainComp = SEntMan.EnsureComponent<NewscasterComponent>(plainCaster);

            // Security caster – explicitly set SecurityUnit.
            secCaster = SEntMan.SpawnAtPosition(null, coords);
            secComp = SEntMan.EnsureComponent<NewscasterComponent>(secCaster);
            secComp.SecurityUnit = true;

            // Issue a wanted alert directly on the station (bypassing the UI/access gate).
            _feed.IssueWanted(station, "Jane Doe", "Grand theft sulphuric acid.", "Officer Bob", photoDescription: null);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(secComp.AlertUntil, Is.Not.Null,
                "Security caster must receive the wanted alert.");
            Assert.That(plainComp.AlertUntil, Is.Null,
                "Plain (non-security) caster must NOT receive the wanted alert.");
        });
    }

    /// <summary>
    /// <see cref="NewscasterSystem.BuildState"/> must present a cleared wanted as <c>null</c>.
    /// After <see cref="FeedNetworkSystem.ClearWanted"/> sets <see cref="WantedIssue.Active"/>
    /// to <c>false</c>, the BUI state's <c>Wanted</c> field must be <c>null</c> — not the
    /// stale <see cref="WantedIssue"/> object — so consumers see no active alert.
    /// </summary>
    [Test]
    public async Task ClearedWantedPresentsAsNullInBuildState()
    {
        EntityUid caster = default;
        NewscasterComponent comp = default!;
        EntityUid station = default;

        await Server.WaitAssertion(() =>
        {
            var (st, grid) = SetupStationGrid();
            station = st;

            // Spawn a security caster on the station grid so BuildState can resolve the network.
            caster = SEntMan.SpawnAtPosition(null, new EntityCoordinates(grid, 0, 0));
            comp = SEntMan.EnsureComponent<NewscasterComponent>(caster);
            comp.SecurityUnit = true;

            // Issue a wanted alert directly on the station.
            _feed.IssueWanted(station, "John Doe", "Assault with sulphuric acid.", "Officer Bob", photoDescription: null);
        });

        await Server.WaitAssertion(() =>
        {
            var user = SEntMan.Spawn();

            // While active, Wanted must be non-null.
            var activeState = _newscaster.BuildState((caster, comp), user);
            Assert.That(activeState.Wanted, Is.Not.Null,
                "BuildState must carry the WantedIssue while it is active.");

            // Clear the wanted alert; BuildState must now return null for Wanted.
            _feed.ClearWanted(station);
            var clearedState = _newscaster.BuildState((caster, comp), user);
            Assert.That(clearedState.Wanted, Is.Null,
                "BuildState must return null Wanted after ClearWanted deactivates it.");

            SEntMan.DeleteEntity(user);
        });
    }

    /// <summary>
    /// When <see cref="NewscasterComponent.AlertUntil"/> is in the past the next
    /// <see cref="NewscasterSystem.Update"/> tick must clear it back to <c>null</c> and
    /// reset the visual to <see cref="NewscasterVisualState.Normal"/>.
    /// vg13 alert_delay=500 ds reset (newscaster.dm:159).
    /// </summary>
    [Test]
    public async Task UpdateClearsExpiredAlert()
    {
        EntityUid caster = default;
        NewscasterComponent comp = default!;

        await Server.WaitAssertion(() =>
        {
            caster = SEntMan.Spawn();
            comp = SEntMan.EnsureComponent<NewscasterComponent>(caster);

            // Manually plant a stale AlertUntil so the Update path can clear it.
            comp.AlertUntil = SGameTiming.CurTime - TimeSpan.FromSeconds(1);
        });

        // Advance one server tick so NewscasterSystem.Update() runs.
        await Server.WaitRunTicks(1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(comp.AlertUntil, Is.Null,
                "Update must clear AlertUntil when the alert window has expired.");

            // Verify the appearance layer was reset if the entity has AppearanceComponent.
            if (SEntMan.TryGetComponent<AppearanceComponent>(caster, out var appearance))
            {
                var appearanceSys = SEntMan.System<SharedAppearanceSystem>();
                if (appearanceSys.TryGetData<NewscasterVisualState>(caster, NewscasterVisuals.State, out var state, appearance))
                {
                    Assert.That(state, Is.EqualTo(NewscasterVisualState.Normal),
                        "Visual state must be reset to Normal after the alert expires.");
                }
            }

            SEntMan.DeleteEntity(caster);
        });
    }

    // ── Newspaper print tests ─────────────────────────────────────────────────

    /// <summary>
    /// Printing a newspaper decrements <see cref="NewscasterComponent.PaperRemaining"/> by 1,
    /// spawns a <see cref="NewspaperComponent"/> entity, and its snapshot includes only
    /// non-censored channels.
    /// </summary>
    [Test]
    public async Task PrintNewspaperDecrementsPaperAndSnapshotsNonCensoredChannels()
    {
        await Server.WaitAssertion(() =>
        {
            var (station, grid) = SetupStationGrid();
            var caster = SEntMan.SpawnAtPosition(null, new EntityCoordinates(grid, 0, 0));
            var comp = SEntMan.EnsureComponent<NewscasterComponent>(caster);
            comp.NewspaperPrototype = "NewscasterTestPaper";

            _feed.CreateChannel(station, "Open", "Alice", locked: false, out _);
            _feed.PostStory(station, "Open", "Alice", "Hello", "Body", out _);
            _feed.CreateChannel(station, "Hidden", "Bob", locked: false, out _);
            _feed.PostStory(station, "Hidden", "Bob", "Secret", "Shh", out _);

            // Censor the Hidden channel so it is excluded from the print.
            // The real API: get the channel from the network and call CensorChannel.
            var network = _feed.EnsureNetwork(station);
            var hiddenChannel = _feed.GetChannel(network, "Hidden");
            Assert.That(hiddenChannel, Is.Not.Null, "Hidden channel must exist before censoring");
            _feed.CensorChannel(hiddenChannel!);

            var before = comp.PaperRemaining;
            var ok = _newscaster.TryPrintNewspaperFrom((caster, comp), caster);

            Assert.That(ok, Is.True);
            Assert.That(comp.PaperRemaining, Is.EqualTo(before - 1));

            // Find the spawned paper next to the caster and assert its snapshot.
            NewspaperComponent paper = null!;
            var q = SEntMan.EntityQueryEnumerator<NewspaperComponent>();
            while (q.MoveNext(out _, out var p)) { paper = p; break; }
            Assert.That(paper, Is.Not.Null);
            Assert.That(paper.Channels.Any(c => c.Name == "Open"), Is.True, "non-censored channel present");
            Assert.That(paper.Channels.Any(c => c.Name == "Hidden"), Is.False, "censored channel excluded");

            SEntMan.DeleteEntity(caster);
            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>
    /// <see cref="NewscasterSystem.TryPrintNewspaperFrom"/> returns false and does not decrement
    /// paper when <see cref="NewscasterComponent.PaperRemaining"/> is already 0.
    /// </summary>
    [Test]
    public async Task PrintNewspaperRefusedAtZeroPaper()
    {
        await Server.WaitAssertion(() =>
        {
            var (station, grid) = SetupStationGrid();
            var caster = SEntMan.SpawnAtPosition(null, new EntityCoordinates(grid, 0, 0));
            var comp = SEntMan.EnsureComponent<NewscasterComponent>(caster);
            comp.NewspaperPrototype = "NewscasterTestPaper";
            comp.PaperRemaining = 0;

            var ok = _newscaster.TryPrintNewspaperFrom((caster, comp), caster);

            Assert.That(ok, Is.False);
            Assert.That(comp.PaperRemaining, Is.EqualTo(0));

            var anyPaper = false;
            var q = SEntMan.EntityQueryEnumerator<NewspaperComponent>();
            while (q.MoveNext(out _, out _)) { anyPaper = true; break; }
            Assert.That(anyPaper, Is.False, "refused print must not spawn a newspaper");

            SEntMan.DeleteEntity(caster);
            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>
    /// The snapshot stored in <see cref="NewspaperComponent"/> is a deep copy: stories posted
    /// to the live feed after printing must not appear in the already-printed newspaper.
    /// </summary>
    [Test]
    public async Task PrintNewspaperSnapshotIsDeepCopyImmuneToLaterEdits()
    {
        await Server.WaitAssertion(() =>
        {
            var (station, grid) = SetupStationGrid();
            var caster = SEntMan.SpawnAtPosition(null, new EntityCoordinates(grid, 0, 0));
            var comp = SEntMan.EnsureComponent<NewscasterComponent>(caster);
            comp.NewspaperPrototype = "NewscasterTestPaper";

            _feed.CreateChannel(station, "Open", "Alice", locked: false, out _);
            _feed.PostStory(station, "Open", "Alice", "Hello", "Body", out _);

            _newscaster.TryPrintNewspaperFrom((caster, comp), caster);

            // Mutate the LIVE feed after printing.
            _feed.PostStory(station, "Open", "Alice", "Later", "After print", out _);

            NewspaperComponent paper = null!;
            var q = SEntMan.EntityQueryEnumerator<NewspaperComponent>();
            while (q.MoveNext(out _, out var p)) { paper = p; break; }
            var openSnapshot = paper.Channels.First(c => c.Name == "Open");
            Assert.That(openSnapshot.Messages.Any(m => m.Headline == "Later"), Is.False,
                "snapshot must be a deep copy frozen at print time");

            SEntMan.DeleteEntity(caster);
            SEntMan.DeleteEntity(station);
        });
    }
}
