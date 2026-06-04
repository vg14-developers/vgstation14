#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._vg.Power.TriChannelApc;
using Content.Shared._vg.Power.TriChannelApc;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the vg13 per-area tri-channel APC power port
/// (<see cref="TriChannelApcComponent"/> / <see cref="TriChannelApcSystem"/>).
/// Each test pins a vg13 <c>/area</c> proc behaviour: powered(), usage(),
/// use_power(), addStaticPower(), clear_usage(), the APC channel-status drive
/// (<c>apc.dm:907-916</c>), and the power_change callback
/// (<c>areas.dm:382-387</c>). Also covers the in-round drive
/// (<see cref="TriChannelApcDriverSystem"/>, the apc.dm:1287-1331 charge ladder)
/// and the machine-side responder (<see cref="TriChannelPowerResponderSystem"/>,
/// the machinery.dm:398-413 per-machine power_change()).
/// </summary>
[TestFixture]
[TestOf(typeof(TriChannelApcComponent))]
public sealed class TriChannelApcTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly TriChannelApcSystem _triApc = default!;
    [SidedDependency(Side.Server)] private readonly TriChannelApcListenerSystem _listener = default!;
    [SidedDependency(Side.Server)] private readonly TriChannelApcDriverSystem _driver = default!;
    [SidedDependency(Side.Server)] private readonly TriChannelPowerResponderSystem _responder = default!;

    /// <summary>
    /// The component's default vars must match the vg13 <c>/area</c> defaults
    /// (areas.dm:7): all three channels powered, requires_power true,
    /// always_unpowered false, used_* / static_* zeroed.
    /// </summary>
    [Test]
    public async Task ComponentDefaultsMatchAreaSource()
    {
        EntityUid apc = default;
        await Server.WaitPost(() =>
        {
            apc = SSpawn(null);
            SEntMan.AddComponent<TriChannelApcComponent>(apc);
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<TriChannelApcComponent>(apc);
            Assert.Multiple(() =>
            {
                Assert.That(comp.PowerEquip, Is.True, "power_equip defaults to 1.");
                Assert.That(comp.PowerLight, Is.True, "power_light defaults to 1.");
                Assert.That(comp.PowerEnviron, Is.True, "power_environ defaults to 1.");
                Assert.That(comp.RequiresPower, Is.True, "requires_power defaults to 1.");
                Assert.That(comp.AlwaysUnpowered, Is.False, "always_unpowered defaults to 0.");
                Assert.That(comp.UsedEquip, Is.EqualTo(0f));
                Assert.That(comp.UsedLight, Is.EqualTo(0f));
                Assert.That(comp.UsedEnviron, Is.EqualTo(0f));
                Assert.That(comp.StaticEquip, Is.EqualTo(0f));
                Assert.That(comp.StaticLight, Is.EqualTo(0f));
                Assert.That(comp.StaticEnviron, Is.EqualTo(0f));
            });
        });
    }

    /// <summary>
    /// vg13 powered() (areas.dm:363-379): per-channel power flags gate normally,
    /// but requires_power=false forces true and always_unpowered=true forces false.
    /// </summary>
    [Test]
    public async Task PoweredHonoursChannelsAndGates()
    {
        EntityUid apc = default;
        await Server.WaitPost(() =>
        {
            apc = SSpawn(null);
            SEntMan.AddComponent<TriChannelApcComponent>(apc);
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<TriChannelApcComponent>(apc);
            var ent = new Entity<TriChannelApcComponent>(apc, comp);

            // All channels on by default.
            Assert.That(_triApc.Powered(ent, PowerChannel.Equip), Is.True);
            Assert.That(_triApc.Powered(ent, PowerChannel.Light), Is.True);
            Assert.That(_triApc.Powered(ent, PowerChannel.Environ), Is.True);

            // Drop a single channel.
            comp.PowerLight = false;
            Assert.That(_triApc.Powered(ent, PowerChannel.Light), Is.False);
            Assert.That(_triApc.Powered(ent, PowerChannel.Equip), Is.True,
                "Dropping light must not affect equip.");

            // always_unpowered forces every channel off (areas.dm:369-370).
            comp.PowerLight = true;
            comp.AlwaysUnpowered = true;
            Assert.That(_triApc.Powered(ent, PowerChannel.Equip), Is.False);
            Assert.That(_triApc.Powered(ent, PowerChannel.Light), Is.False);

            // requires_power=false forces every channel on (areas.dm:367-368).
            comp.AlwaysUnpowered = false;
            comp.RequiresPower = false;
            comp.PowerEquip = false;
            comp.PowerLight = false;
            comp.PowerEnviron = false;
            Assert.That(_triApc.Powered(ent, PowerChannel.Equip), Is.True,
                "requires_power=false should report powered even with channels off.");
        });
    }

    /// <summary>
    /// vg13 use_power()/usage()/clear_usage() (areas.dm:389-426): use_power adds
    /// to a channel, usage reads it back, usage(TOTAL) sums all three, and
    /// clear_usage zeroes the live accumulators without touching static.
    /// </summary>
    [Test]
    public async Task UsePowerUsageAndClearTrackPerChannel()
    {
        EntityUid apc = default;
        await Server.WaitPost(() =>
        {
            apc = SSpawn(null);
            SEntMan.AddComponent<TriChannelApcComponent>(apc);
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<TriChannelApcComponent>(apc);
            var ent = new Entity<TriChannelApcComponent>(apc, comp);

            _triApc.UsePower(ent, 10f, PowerChannel.Equip);
            _triApc.UsePower(ent, 5f, PowerChannel.Light);
            _triApc.UsePower(ent, 3f, PowerChannel.Environ);
            _triApc.UsePower(ent, 2f, PowerChannel.Equip); // accumulates

            Assert.That(_triApc.Usage(ent, PowerChannel.Equip), Is.EqualTo(12f));
            Assert.That(_triApc.Usage(ent, PowerChannel.Light), Is.EqualTo(5f));
            Assert.That(_triApc.Usage(ent, PowerChannel.Environ), Is.EqualTo(3f));
            Assert.That(_triApc.Usage(ent, PowerChannel.Total), Is.EqualTo(20f),
                "usage(TOTAL) sums equip+light+environ (areas.dm:399-400).");

            // Static baselines via addStaticPower keyed on STATIC_* (areas.dm:407-413).
            _triApc.AddStaticPower(ent, 100f, PowerChannel.StaticEquip);
            _triApc.AddStaticPower(ent, 40f, PowerChannel.StaticLight);
            _triApc.AddStaticPower(ent, 7f, PowerChannel.StaticEnviron);
            Assert.That(_triApc.Usage(ent, PowerChannel.StaticEquip), Is.EqualTo(100f));
            Assert.That(_triApc.Usage(ent, PowerChannel.StaticLight), Is.EqualTo(40f));
            Assert.That(_triApc.Usage(ent, PowerChannel.StaticEnviron), Is.EqualTo(7f));

            // clear_usage zeroes used_* only (areas.dm:415-418).
            _triApc.ClearUsage(ent);
            Assert.That(_triApc.Usage(ent, PowerChannel.Total), Is.EqualTo(0f));
            Assert.That(_triApc.Usage(ent, PowerChannel.StaticEquip), Is.EqualTo(100f),
                "clear_usage must not touch static channels.");
        });
    }

    /// <summary>
    /// vg13 APC update() channel drive (apc.dm:907-916): a channel powers its
    /// area only when its status is strictly &gt; 1 (On or AutoOn). AutoOff/Off
    /// leave it dark. An APC that is not operating, or is shorted, forces every
    /// channel off regardless of its per-channel status.
    /// </summary>
    [Test]
    public async Task ChannelStatusDriveMatchesGreaterThanOne()
    {
        EntityUid apc = default;
        await Server.WaitPost(() =>
        {
            apc = SSpawn(null);
            SEntMan.AddComponent<TriChannelApcComponent>(apc);
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<TriChannelApcComponent>(apc);
            var ent = new Entity<TriChannelApcComponent>(apc, comp);

            // On (2) and AutoOn (3) power the channel; AutoOff (1) and Off (0) don't.
            _triApc.SetChannelStatuses(ent,
                equip: ApcChannelStatus.On,
                light: ApcChannelStatus.AutoOff,
                environ: ApcChannelStatus.AutoOn);
            Assert.That(comp.PowerEquip, Is.True, "On (2) > 1 powers equip.");
            Assert.That(comp.PowerLight, Is.False, "AutoOff (1) is not > 1.");
            Assert.That(comp.PowerEnviron, Is.True, "AutoOn (3) > 1 powers environ.");

            // Off (0) leaves the channel dark.
            _triApc.SetChannelStatuses(ent,
                equip: ApcChannelStatus.Off,
                light: ApcChannelStatus.On,
                environ: ApcChannelStatus.Off);
            Assert.That(comp.PowerEquip, Is.False, "Off (0) is not > 1.");
            Assert.That(comp.PowerLight, Is.True);

            // Not operating → everything off (apc.dm:911-913).
            _triApc.SetChannelStatuses(ent,
                equip: ApcChannelStatus.On,
                light: ApcChannelStatus.On,
                environ: ApcChannelStatus.On,
                operating: false);
            Assert.That(comp.PowerEquip, Is.False);
            Assert.That(comp.PowerLight, Is.False);
            Assert.That(comp.PowerEnviron, Is.False);

            // Shorted → everything off even when operating.
            _triApc.SetChannelStatuses(ent,
                equip: ApcChannelStatus.AutoOn,
                light: ApcChannelStatus.AutoOn,
                environ: ApcChannelStatus.AutoOn,
                operating: true,
                shorted: true);
            Assert.That(comp.PowerEnviron, Is.False, "Shorted APC forces channels off.");
        });
    }

    /// <summary>
    /// vg13 power_change() (areas.dm:382-387): the callback fires only when a
    /// channel actually flips, and the previous state is snapshotted into
    /// old_power_* (the power-failure event relies on this: power_failure.dm:32-34).
    /// </summary>
    [Test]
    public async Task PowerChangeFiresOnFlipAndSnapshotsOld()
    {
        EntityUid apc = default;

        await Server.WaitPost(() =>
        {
            _listener.Changes.Clear();
            apc = SSpawn(null);
            SEntMan.AddComponent<TriChannelApcComponent>(apc);
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<TriChannelApcComponent>(apc);
            var ent = new Entity<TriChannelApcComponent>(apc, comp);

            // No flip → no event.
            _triApc.SetPower(ent, equip: true, light: true, environ: true);
            Assert.That(_listener.Changes, Is.Empty, "Setting the same state must not fire power_change.");

            // Flip light off → one event, old snapshot records the prior true.
            _triApc.SetPower(ent, equip: true, light: false, environ: true);
            Assert.That(_listener.Changes, Has.Count.EqualTo(1), "A channel flip fires power_change exactly once.");
            Assert.That(_listener.Changes[0].PowerLight, Is.False, "Event carries the new light state.");
            Assert.That(comp.OldPowerLight, Is.True, "old_power_light snapshots the prior powered state.");
            Assert.That(comp.OldPowerEquip, Is.True);

            // Flip the rest off → another event.
            _triApc.SetPower(ent, equip: false, light: false, environ: false);
            Assert.That(_listener.Changes, Has.Count.EqualTo(2));
        });
    }

    /// <summary>
    /// vg13 process_autoset charge ladder (apc.dm:1294-1321) drives the channels
    /// from the cell-charge fraction: &gt;=30% all on, &lt;30% equip off,
    /// &lt;15% equip+light off (environ stays on), &lt;=0 all off. An APC with the
    /// main breaker off (vg13 <c>operating</c>=false) forces every channel off
    /// regardless of charge.
    /// </summary>
    [Test]
    public async Task DriverChargeLadderMatchesProcessAutoset()
    {
        EntityUid apc = default;
        await Server.WaitPost(() =>
        {
            apc = SSpawn(null);
            SEntMan.AddComponent<TriChannelApcComponent>(apc);
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<TriChannelApcComponent>(apc);
            var ent = new Entity<TriChannelApcComponent>(apc, comp);

            // >=30% (no ApcComponent → operating defaults true): all on.
            _driver.Drive(ent, 0.50f);
            Assert.Multiple(() =>
            {
                Assert.That(comp.PowerEquip, Is.True, ">=30% powers equip.");
                Assert.That(comp.PowerLight, Is.True, ">=30% powers light.");
                Assert.That(comp.PowerEnviron, Is.True, ">=30% powers environ.");
            });

            // <30%: equip off, light + environ on.
            _driver.Drive(ent, 0.20f);
            Assert.Multiple(() =>
            {
                Assert.That(comp.PowerEquip, Is.False, "<30% drops equip.");
                Assert.That(comp.PowerLight, Is.True, "<30% keeps light.");
                Assert.That(comp.PowerEnviron, Is.True, "<30% keeps environ.");
            });

            // <15%: equip + light off, environ on.
            _driver.Drive(ent, 0.10f);
            Assert.Multiple(() =>
            {
                Assert.That(comp.PowerEquip, Is.False, "<15% drops equip.");
                Assert.That(comp.PowerLight, Is.False, "<15% drops light.");
                Assert.That(comp.PowerEnviron, Is.True, "<15% keeps environ.");
            });

            // <=0: all off.
            _driver.Drive(ent, 0f);
            Assert.Multiple(() =>
            {
                Assert.That(comp.PowerEquip, Is.False, "0 charge drops equip.");
                Assert.That(comp.PowerLight, Is.False, "0 charge drops light.");
                Assert.That(comp.PowerEnviron, Is.False, "0 charge drops environ.");
            });
        });
    }

    /// <summary>
    /// vg13 per-machine power_change() (machinery.dm:398-413): when the area's
    /// power on a machine's channel changes, the machine flips its NOPOWER stat
    /// bit. A responder on the EQUIP channel goes unpowered when equip drops and
    /// powered when it returns; dropping a different channel leaves it alone.
    /// </summary>
    [Test]
    public async Task ResponderFollowsItsOwnChannel()
    {
        EntityUid machine = default;
        await Server.WaitPost(() =>
        {
            machine = SSpawn(null);
            var responder = SEntMan.AddComponent<TriChannelPowerResponderComponent>(machine);
            responder.Channel = PowerChannel.Equip;
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<TriChannelPowerResponderComponent>(machine);
            var ent = new Entity<TriChannelPowerResponderComponent>(machine, comp);

            // Equip powered → NOPOWER cleared (machinery.dm:399-400).
            _responder.ApplyPowerChange(ent, equip: true, light: true, environ: true);
            Assert.That(comp.NoPower, Is.False, "Equip powered clears NOPOWER on an equip-channel machine.");

            // Dropping light only must not touch an equip-channel machine.
            _responder.ApplyPowerChange(ent, equip: true, light: false, environ: true);
            Assert.That(comp.NoPower, Is.False, "Dropping a different channel must not flip this machine.");

            // Dropping equip → NOPOWER set (machinery.dm:409-410).
            _responder.ApplyPowerChange(ent, equip: false, light: true, environ: true);
            Assert.That(comp.NoPower, Is.True, "Dropping equip sets NOPOWER on an equip-channel machine.");

            // Equip returns → NOPOWER cleared again.
            _responder.ApplyPowerChange(ent, equip: true, light: true, environ: true);
            Assert.That(comp.NoPower, Is.False, "Restoring equip clears NOPOWER again.");
        });
    }

    /// <summary>
    /// The APC's power_change() (areas.dm:382-387) broadcasts
    /// <see cref="TriChannelMachinePowerChangedEvent"/>, and a responder reacts to
    /// it — the SS14 stand-in for vg13's
    /// <c>for(var/obj/machinery/M in src) M.power_change()</c> loop
    /// (areas.dm:383-384).
    /// </summary>
    [Test]
    public async Task ApcBroadcastReachesResponder()
    {
        EntityUid apc = default;
        EntityUid machine = default;
        await Server.WaitPost(() =>
        {
            apc = SSpawn(null);
            SEntMan.AddComponent<TriChannelApcComponent>(apc);

            machine = SSpawn(null);
            var responder = SEntMan.AddComponent<TriChannelPowerResponderComponent>(machine);
            responder.Channel = PowerChannel.Equip;
        });

        await Server.WaitAssertion(() =>
        {
            var apcComp = SEntMan.GetComponent<TriChannelApcComponent>(apc);
            var apcEnt = new Entity<TriChannelApcComponent>(apc, apcComp);
            var machineComp = SEntMan.GetComponent<TriChannelPowerResponderComponent>(machine);

            // APC drops equip → broadcast → responder goes NOPOWER.
            _triApc.SetPower(apcEnt, equip: false, light: true, environ: true);
            Assert.That(machineComp.NoPower, Is.True,
                "APC equip drop must reach the equip-channel responder via broadcast.");

            // APC restores equip → broadcast → responder powered.
            _triApc.SetPower(apcEnt, equip: true, light: true, environ: true);
            Assert.That(machineComp.NoPower, Is.False,
                "APC equip restore must clear the responder's NOPOWER via broadcast.");
        });
    }
}
