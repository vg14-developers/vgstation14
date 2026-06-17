using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._vg.CartridgeLoader.Cartridges;
using Content.Server._vg.MassMedia;
using Content.Server.Station.Systems;
using Content.Shared._vg.CartridgeLoader.Cartridges;
using Content.Shared._vg.MassMedia;
using Content.Shared.CartridgeLoader;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._vg;

[TestFixture]
[TestOf(typeof(FeedReaderCartridgeSystem))]
public sealed class FeedReaderCartridgeTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly FeedNetworkSystem _feed = default!;
    [SidedDependency(Side.Server)] private readonly FeedReaderCartridgeSystem _reader = default!;
    [SidedDependency(Side.Server)] private readonly StationSystem _stationSys = default!;

    // Minimal station prototype – inherits BaseStation so StationDataComponent is present.
    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  id: FeedReaderTestStation
  parent: BaseStation
";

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

        // Place one tile so that entities SpawnAtPosition'd here receive a valid GridUid.
        mapSys.SetTile(gridEnt.Owner, gridEnt.Comp, Vector2i.Zero, new Tile(1));

        // Spawn the station entity (StationDataComponent comes via BaseStation).
        var station = SEntMan.Spawn("FeedReaderTestStation");

        // Link the grid to the station – this adds StationMemberComponent to the grid.
        _stationSys.AddGridToStation(station, gridEnt.Owner);

        return (station, gridEnt.Owner);
    }

    /// <summary>
    /// <see cref="FeedReaderCartridgeSystem.BuildState"/> must return a
    /// <see cref="FeedReaderCartridgeBoundUserInterfaceState"/> whose channel list includes the
    /// seeded channel and the posted story – verifying the public test seam reads the station
    /// feed network correctly.
    /// </summary>
    [Test]
    public async Task BuildStateExposesStationChannelsReadOnly()
    {
        EntityUid cart = default;
        FeedReaderCartridgeComponent comp = default!;
        EntityUid station = default;

        await Server.WaitAssertion(() =>
        {
            var (st, grid) = SetupStationGrid();
            station = st;

            // Spawn a cartridge entity on the station grid so GetOwningStation resolves.
            cart = SEntMan.SpawnAtPosition(null, new EntityCoordinates(grid, 0, 0));
            comp = SEntMan.EnsureComponent<FeedReaderCartridgeComponent>(cart);

            // Seed a channel and post a story to it.
            _feed.CreateChannel(station, "Open", "Alice", locked: false, out _);
            _feed.PostStory(station, "Open", "Alice", "Hello", "Body text.", anonymous: false,
                photoDescription: null, photoCaption: null, out _);
        });

        await Server.WaitAssertion(() =>
        {
            var state = _reader.BuildState((cart, comp)) as FeedReaderCartridgeBoundUserInterfaceState;

            Assert.That(state, Is.Not.Null, "BuildState must return a non-empty state when the cartridge is on a station with channels.");
            Assert.That(state!.Channels.Any(c => c.Name == "Open" && c.Messages.Any(m => m.Headline == "Hello")), Is.True,
                "BuildState must expose the posted story in the channel list.");
            Assert.That(state.NotificationOn, Is.True, "Default NotificationOn must be true.");

            SEntMan.DeleteEntity(cart);
            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>
    /// When a story is posted on the same station the cartridge belongs to,
    /// and <see cref="FeedReaderCartridgeComponent.NotificationOn"/> is true,
    /// <see cref="FeedReaderCartridgeSystem.NotificationsSent"/> must increment by one.
    /// </summary>
    [Test]
    public async Task PostingStoryNotifiesCartridgeOnSameStation()
    {
        int before = 0;

        await Server.WaitAssertion(() =>
        {
            var (station, grid) = SetupStationGrid();

            // Spawn a cartridge loader (PDA) entity so CartridgeLoaderComponent is present.
            var loader = SEntMan.SpawnAtPosition(null, new EntityCoordinates(grid, 0, 0));
            SEntMan.EnsureComponent<CartridgeLoaderComponent>(loader);

            // Spawn cartridge and wire it to the loader.
            var cart = SEntMan.SpawnAtPosition(null, new EntityCoordinates(grid, 0, 0));
            var comp = SEntMan.EnsureComponent<FeedReaderCartridgeComponent>(cart);
            SEntMan.EnsureComponent<CartridgeComponent>(cart).LoaderUid = loader;

            // NotificationOn defaults to true; confirm before capturing the counter.
            Assert.That(comp.NotificationOn, Is.True, "NotificationOn must default to true.");

            before = _reader.NotificationsSent;

            // Seed a channel and post a story → fires FeedStoryPostedEvent.
            _feed.CreateChannel(station, "Alpha", "Alice", locked: false, out _);
            _feed.PostStory(station, "Alpha", "Alice", "Breaking", "Body.", out _);

            Assert.That(_reader.NotificationsSent, Is.EqualTo(before + 1),
                "NotificationsSent must increment by 1 when a story is posted on the cartridge's station with NotificationOn=true.");

            SEntMan.DeleteEntity(cart);
            SEntMan.DeleteEntity(loader);
            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>
    /// When <see cref="FeedReaderCartridgeComponent.NotificationOn"/> is false the PDA notification
    /// must be suppressed and <see cref="FeedReaderCartridgeSystem.NotificationsSent"/> must not change.
    /// </summary>
    [Test]
    public async Task NotificationSuppressedWhenToggledOff()
    {
        await Server.WaitAssertion(() =>
        {
            var (station, grid) = SetupStationGrid();

            var loader = SEntMan.SpawnAtPosition(null, new EntityCoordinates(grid, 0, 0));
            SEntMan.EnsureComponent<CartridgeLoaderComponent>(loader);

            var cart = SEntMan.SpawnAtPosition(null, new EntityCoordinates(grid, 0, 0));
            var comp = SEntMan.EnsureComponent<FeedReaderCartridgeComponent>(cart);
            SEntMan.EnsureComponent<CartridgeComponent>(cart).LoaderUid = loader;

            comp.NotificationOn = false;

            var before = _reader.NotificationsSent;

            _feed.CreateChannel(station, "Beta", "Bob", locked: false, out _);
            _feed.PostStory(station, "Beta", "Bob", "Quiet", "Silence.", out _);

            Assert.That(_reader.NotificationsSent, Is.EqualTo(before),
                "NotificationsSent must not change when NotificationOn=false.");

            SEntMan.DeleteEntity(cart);
            SEntMan.DeleteEntity(loader);
            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>
    /// A cartridge on station A must not receive a notification for a story posted on station B
    /// (the station-scope guard in OnStoryPosted).
    /// </summary>
    [Test]
    public async Task CartridgeOnOtherStationNotNotified()
    {
        await Server.WaitAssertion(() =>
        {
            // Station A — cartridge lives here.
            var (stationA, gridA) = SetupStationGrid();

            var loader = SEntMan.SpawnAtPosition(null, new EntityCoordinates(gridA, 0, 0));
            SEntMan.EnsureComponent<CartridgeLoaderComponent>(loader);

            var cart = SEntMan.SpawnAtPosition(null, new EntityCoordinates(gridA, 0, 0));
            SEntMan.EnsureComponent<FeedReaderCartridgeComponent>(cart);
            SEntMan.EnsureComponent<CartridgeComponent>(cart).LoaderUid = loader;

            // Station B — post here; A's cartridge must not be notified.
            var (stationB, _gridB) = SetupStationGrid();

            var before = _reader.NotificationsSent;

            _feed.CreateChannel(stationB, "Gamma", "Charlie", locked: false, out _);
            _feed.PostStory(stationB, "Gamma", "Charlie", "Remote", "Far away.", out _);

            Assert.That(_reader.NotificationsSent, Is.EqualTo(before),
                "NotificationsSent must not change when the story is posted on a different station.");

            SEntMan.DeleteEntity(cart);
            SEntMan.DeleteEntity(loader);
            SEntMan.DeleteEntity(stationA);
            SEntMan.DeleteEntity(stationB);
        });
    }
}
