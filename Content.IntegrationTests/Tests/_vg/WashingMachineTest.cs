#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._vg.Laundry;
using Content.Server.Forensics;
using Content.Shared._vg.Laundry;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the washing machine (vg13
/// <c>/obj/machinery/washing_machine</c>): load valid clothing, run a timed wash
/// cycle, and have blood cleaned off the contents at the end.
/// </summary>
[TestFixture]
[TestOf(typeof(WashingMachineComponent))]
public sealed class WashingMachineTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly WashingMachineSystem _washer = default!;

    private const string MachineProto = "WashingMachine";
    private const string ClothingProto = "ClothingUniformJumpsuitColorGrey";

    [Test]
    public async Task WashingMachineSpawnsWithExpectedDefaults()
    {
        EntityUid machine = default;
        await Server.WaitPost(() => machine = SSpawn(MachineProto));

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<WashingMachineComponent>(machine, out var comp), Is.True,
                "WashingMachine should have WashingMachineComponent.");
            // vg13: 20 SECONDS * speed_coefficient(1) = 200ds = 20s (washing_machine.dm:99).
            Assert.That(comp!.WashDuration, Is.EqualTo(TimeSpan.FromSeconds(20)),
                "Default wash cycle should be 20 seconds.");
            Assert.That(comp.CycleEndsAt, Is.Null, "A fresh machine should be idle.");
        });
    }

    [Test]
    public async Task EmptyMachineRefusesToStart()
    {
        var map = await Pair.CreateTestMap();
        EntityUid machine = default;

        await Server.WaitPost(() => machine = SSpawnAtPosition(MachineProto, map.GridCoords));
        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var ent = new Entity<WashingMachineComponent>(machine, SEntMan.GetComponent<WashingMachineComponent>(machine));
            Assert.That(_washer.TryStartCycle(ent), Is.False,
                "Starting a cycle with an empty drum must be rejected.");
            Assert.That(ent.Comp.CycleEndsAt, Is.Null, "No cycle should be armed when start is rejected.");
        });
    }

    [Test]
    public async Task LoadedMachineStartsCycle()
    {
        var map = await Pair.CreateTestMap();
        EntityUid machine = default;
        EntityUid clothing = default;

        await Server.WaitPost(() =>
        {
            machine = SSpawnAtPosition(MachineProto, map.GridCoords);
            clothing = SSpawnAtPosition(ClothingProto, map.GridCoords);
        });
        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var container = SEntMan.System<SharedContainerSystem>();
            var drum = container.GetContainer(machine, WashingMachineComponent.ContainerDefault);
            Assert.That(container.Insert(clothing, drum), Is.True, "Clothing should load into the drum.");

            var ent = new Entity<WashingMachineComponent>(machine, SEntMan.GetComponent<WashingMachineComponent>(machine));
            Assert.That(_washer.TryStartCycle(ent), Is.True, "A loaded machine should start a cycle.");
            Assert.That(ent.Comp.CycleEndsAt, Is.Not.Null, "Starting should arm the cycle timer.");
        });
    }

    [Test]
    public async Task CycleCleansBloodOffContents()
    {
        var map = await Pair.CreateTestMap();
        EntityUid machine = default;
        EntityUid clothing = default;

        await Server.WaitPost(() =>
        {
            machine = SSpawnAtPosition(MachineProto, map.GridCoords);
            clothing = SSpawnAtPosition(ClothingProto, map.GridCoords);
        });
        await RunTicksSync(1);

        await Server.WaitPost(() =>
        {
            // Stain the jumpsuit with someone else's blood DNA.
            var forensics = SEntMan.EnsureComponent<ForensicsComponent>(clothing);
            forensics.DNAs.Add("AAAACCCCGGGGTTTT");

            var container = SEntMan.System<SharedContainerSystem>();
            var drum = container.GetContainer(machine, WashingMachineComponent.ContainerDefault);
            container.Insert(clothing, drum);

            var ent = new Entity<WashingMachineComponent>(machine, SEntMan.GetComponent<WashingMachineComponent>(machine));
            _washer.TryStartCycle(ent);
            // Force the cycle to have already elapsed; the Update loop should finish it.
            ent.Comp.CycleEndsAt = TimeSpan.Zero;
        });

        await RunTicksSync(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<WashingMachineComponent>(machine).CycleEndsAt, Is.Null,
                "The cycle timer should clear once it finishes.");

            Assert.That(SEntMan.TryGetComponent<ForensicsComponent>(clothing, out var forensics), Is.True);
            Assert.That(forensics!.DNAs, Is.Empty,
                "A finished wash cycle should clean the blood DNA off loaded clothing (vg13 clean_blood()).");
        });
    }

    [Test]
    public async Task CycleKeepsUncleanableDna()
    {
        var map = await Pair.CreateTestMap();
        EntityUid machine = default;
        EntityUid clothing = default;

        await Server.WaitPost(() =>
        {
            machine = SSpawnAtPosition(MachineProto, map.GridCoords);
            clothing = SSpawnAtPosition(ClothingProto, map.GridCoords);
        });
        await RunTicksSync(1);

        await Server.WaitPost(() =>
        {
            var forensics = SEntMan.EnsureComponent<ForensicsComponent>(clothing);
            forensics.DNAs.Add("AAAACCCCGGGGTTTT");
            // vg13 clean_blood() is gated nowhere, but SS14 forensics respects this flag
            // (e.g. cigarette DNA): the washer must not strip DNA that cannot be cleaned.
            forensics.CanDnaBeCleaned = false;

            var container = SEntMan.System<SharedContainerSystem>();
            var drum = container.GetContainer(machine, WashingMachineComponent.ContainerDefault);
            container.Insert(clothing, drum);

            var ent = new Entity<WashingMachineComponent>(machine, SEntMan.GetComponent<WashingMachineComponent>(machine));
            _washer.TryStartCycle(ent);
            ent.Comp.CycleEndsAt = TimeSpan.Zero;
        });

        await RunTicksSync(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<ForensicsComponent>(clothing, out var forensics), Is.True);
            Assert.That(forensics!.DNAs, Has.Count.EqualTo(1),
                "DNA flagged CanDnaBeCleaned=false must survive the wash.");
        });
    }
}
