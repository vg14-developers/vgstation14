#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared._vg.Furniture;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the vg13 rack parts ↔ rack assembly loop.
/// Source @ vg13_sha 8f05182163946c4133aa829e5e4ea96c1abc3d37:
/// <c>rack_parts/attack_self</c> deploys a rack (table_rack_parts.dm:226), and
/// <c>/obj/structure/rack/attackby</c> wrenches it back into rack parts (tables_racks.dm:840).
/// </summary>
[TestFixture]
[TestOf(typeof(DeployableFurnitureSystem))]
public sealed class DeployableFurnitureTest : GameTest
{
    private const string PartsProto = "RackKit";
    private const string StructureProto = "RackDeployable";
    private const string WrenchProto = "Wrench";
    private const string UserProto = "MobHuman";

    /// <summary>
    /// The parts item carries the deploy hook, and the deployed rack carries the
    /// disassembly hook pointing back at the parts item — the two ends of the loop.
    /// </summary>
    [Test]
    public async Task PrototypesAreWiredForTheLoop()
    {
        EntityUid parts = default;
        EntityUid rack = default;

        await Server.WaitPost(() =>
        {
            parts = SSpawn(PartsProto);
            rack = SSpawn(StructureProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<DeployableFurnitureComponent>(parts, out var deploy),
                "Rack parts should carry DeployableFurniture.");
            Assert.That(deploy!.Structure.Id, Is.EqualTo(StructureProto),
                "Rack parts should deploy into the rack structure.");

            Assert.That(SEntMan.TryGetComponent<DisassemblesIntoComponent>(rack, out var disasm),
                "The rack should carry DisassemblesInto.");
            Assert.That(disasm!.Parts.Id, Is.EqualTo(PartsProto),
                "The rack should wrench back into rack parts.");
        });
    }

    /// <summary>
    /// Using the parts item in hand deploys a rack and consumes the item —
    /// vg13 <c>rack_parts/attack_self</c> (table_rack_parts.dm:226).
    /// </summary>
    [Test]
    public async Task UsingPartsInHandDeploysRack()
    {
        var map = await Pair.CreateTestMap();
        EntityUid user = default;
        EntityUid parts = default;

        await Server.WaitPost(() =>
        {
            user = SSpawnAtPosition(UserProto, map.GridCoords);
            parts = SSpawnAtPosition(PartsProto, map.GridCoords);

            var ev = new UseInHandEvent(user);
            SEntMan.EventBus.RaiseLocalEvent(parts, ev);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(parts), Is.True,
                "Deploying should consume the parts item.");

            var racks = SEntMan.EntityQuery<DisassemblesIntoComponent>().ToList();
            Assert.That(racks, Is.Not.Empty, "Deploying should spawn a rack structure.");
        });
    }

    /// <summary>
    /// Wrenching the deployed rack consumes it and drops a rack parts item —
    /// vg13 <c>/obj/structure/rack/attackby</c> -> <c>destroy(TRUE)</c> (tables_racks.dm:840).
    /// </summary>
    [Test]
    public async Task WrenchingRackYieldsParts()
    {
        var map = await Pair.CreateTestMap();
        EntityUid user = default;
        EntityUid rack = default;
        EntityUid wrench = default;

        await Server.WaitPost(() =>
        {
            user = SSpawnAtPosition(UserProto, map.GridCoords);
            rack = SSpawnAtPosition(StructureProto, map.GridCoords);
            wrench = SSpawn(WrenchProto);

            var coords = SEntMan.GetComponent<TransformComponent>(rack).Coordinates;
            var ev = new InteractUsingEvent(user, wrench, rack, coords);
            SEntMan.EventBus.RaiseLocalEvent(rack, ev);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(rack), Is.True,
                "Wrenching should consume the rack structure.");

            var parts = SEntMan.EntityQuery<DeployableFurnitureComponent>().ToList();
            Assert.That(parts, Is.Not.Empty, "Wrenching the rack should drop a rack parts item.");
        });
    }

    /// <summary>
    /// A non-wrench tool does not disassemble the rack — vg13 gates on <c>is_wrench(user)</c>.
    /// </summary>
    [Test]
    public async Task NonWrenchDoesNotDisassemble()
    {
        var map = await Pair.CreateTestMap();
        EntityUid user = default;
        EntityUid rack = default;
        EntityUid crowbar = default;

        await Server.WaitPost(() =>
        {
            user = SSpawnAtPosition(UserProto, map.GridCoords);
            rack = SSpawnAtPosition(StructureProto, map.GridCoords);
            crowbar = SSpawn("Crowbar");

            var coords = SEntMan.GetComponent<TransformComponent>(rack).Coordinates;
            var ev = new InteractUsingEvent(user, crowbar, rack, coords);
            SEntMan.EventBus.RaiseLocalEvent(rack, ev);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(rack), Is.False,
                "A crowbar should not disassemble the rack — only a wrench does.");
        });
    }
}
