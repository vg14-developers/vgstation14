using Content.Server.Atmos.EntitySystems;
using Content.IntegrationTests.Fixtures;
using Content.Server.Atmos.Piping.EntitySystems;
using Content.Server.Atmos.Piping.Trinary.Components;
using Content.Shared.Atmos.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.Atmos;

[TestFixture]
public sealed class GridJoinTest : GameTest
{
    private const string CanisterProtoId = "AirCanister";
    private const string ValveProtoId = "PressureControlledValve";

    [Test]
    public async Task TestGridJoinAtmosphere()
    {
        var pair = Pair;
        var server = pair.Server;

        var entMan = server.EntMan;
        var protoMan = server.ProtoMan;
        var atmosSystem = entMan.System<AtmosphereSystem>();
        var atmosDeviceSystem = entMan.System<AtmosDeviceSystem>();
        var transformSystem = entMan.System<SharedTransformSystem>();

        var testMap = await pair.CreateTestMap();

        await server.WaitPost(() =>
        {
            // Spawn an atmos device on the grid
            var canister = entMan.Spawn(CanisterProtoId);
            transformSystem.SetCoordinates(canister, testMap.GridCoords);
            var deviceComp = entMan.GetComponent<AtmosDeviceComponent>(canister);
            var canisterEnt = (canister, deviceComp);

            // Make sure the canister is tracked as an off-grid device
            Assert.That(atmosDeviceSystem.IsJoinedOffGrid(canisterEnt));

            // Add an atmosphere to the grid
            entMan.AddComponent<GridAtmosphereComponent>(testMap.Grid);

            // Force AtmosDeviceSystem to update off-grid devices
            // This means the canister is now considered on-grid,
            // but it's still tracked as off-grid!
            Assert.DoesNotThrow(() => atmosDeviceSystem.Update(atmosSystem.AtmosTime));

            // Make sure that the canister is now properly tracked as on-grid
            Assert.That(atmosDeviceSystem.IsJoinedOffGrid(canisterEnt), Is.False);
        });
    }

    /// <summary>
    /// Regression test: the pressure-controlled valve must not lose its <c>Enabled</c>
    /// flag across an atmos Leave/Join cycle. That cycle is the path the bug travels at
    /// roundstart — devices initialise before the grid's <c>GridAtmosphereComponent</c>
    /// is ready and are later rejoined by <c>AtmosDeviceSystem</c>, which raises
    /// <c>AtmosDeviceDisabledEvent</c> followed by <c>AtmosDeviceEnabledEvent</c>. The
    /// bug was that the valve system force-disabled <c>Enabled</c> in the disabled
    /// handler. The valve self-heals <c>Enabled</c> from pressure on the next
    /// <c>AtmosDeviceUpdateEvent</c>, so neither Leave nor Join should touch it on their own.
    /// </summary>
    [Test]
    public async Task TestValvePreservesEnabledAcrossRejoin()
    {
        var pair = Pair;
        var server = pair.Server;

        var entMan = server.EntMan;
        var atmosDeviceSystem = entMan.System<AtmosDeviceSystem>();
        var transformSystem = entMan.System<SharedTransformSystem>();

        var testMap = await pair.CreateTestMap();

        await server.WaitPost(() =>
        {
            var valve = entMan.Spawn(ValveProtoId);
            transformSystem.SetCoordinates(valve, testMap.GridCoords);

            var valveComp = entMan.GetComponent<PressureControlledValveComponent>(valve);
            var deviceComp = entMan.GetComponent<AtmosDeviceComponent>(valve);
            var valveEnt = (valve, deviceComp);

            // Simulate a map-defined / mid-round enabled valve.
            valveComp.Enabled = true;

            // A bare Leave/Join cycle (Disabled then Enabled event) must not stomp Enabled;
            // only an AtmosDeviceUpdateEvent recomputes it from pressure.
            atmosDeviceSystem.RejoinAtmosphere(valveEnt);

            Assert.That(valveComp.Enabled, Is.True,
                "Pressure-controlled valve lost Enabled across an atmos Leave/Join cycle.");
        });
    }
}
