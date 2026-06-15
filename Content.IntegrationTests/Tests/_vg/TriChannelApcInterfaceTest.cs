#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._vg.Power.TriChannelApc;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared.APC;
using Content.Shared.Coordinates;
using Content.Shared._vg.Power.TriChannelApc;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the tri-channel APC interface + functional-gating slice
/// (per-channel settings, manual/auto drive resolution, the composable
/// <see cref="ApcPowerReceiverComponent.ChannelSuppressed"/> gate, the
/// <see cref="TriChannelApcGatingSystem"/> whole-net suppression + draw sum across the
/// APC's <c>ApcNet</c>, the access-gated set-channel handler, and the device channel
/// tags). The pure model (powered/usage/SetChannelStatuses/power_change) is covered by
/// <see cref="TriChannelApcTest"/>; the all-auto charge ladder by its
/// DriverChargeLadderMatchesProcessAutoset.
/// </summary>
[TestFixture]
[TestOf(typeof(TriChannelApcGatingSystem))]
public sealed class TriChannelApcInterfaceTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly TriChannelApcDriverSystem _driver = default!;
    [SidedDependency(Side.Server)] private readonly TriChannelApcGatingSystem _gating = default!;
    [SidedDependency(Side.Server)] private readonly ApcSystem _apcSys = default!;
    [SidedDependency(Side.Server)] private readonly ExtensionCableSystem _cable = default!;
    [SidedDependency(Side.Server)] private readonly SharedMapSystem _mapSys = default!;
    [SidedDependency(Side.Server)] private readonly IMapManager _mapMan = default!;

    [TestPrototypes]
    private const string Prototypes = @"
# A minimal APC the set-channel handler can run against in nullspace: real Apc + battery
# + UI (so UpdateUIState resolves) and a TriChannelApc, but NO AccessReader (any actor
# passes the gate) and no NodeContainer/cables (ticks cleanly with no net).
- type: entity
  id: TriChannelApcInterfaceTestApc
  components:
  - type: Battery
    netsync: false
    maxCharge: 10000
    startingCharge: 10000
  - type: PowerNetworkBattery
    maxChargeRate: 1000
    maxSupply: 1000
    supplyRampTolerance: 1000
  - type: Apc
    voltage: Apc
  - type: UserInterface
    interfaces:
      enum.ApcUiKey.Key:
        type: ApcBoundUserInterface
  - type: TriChannelApc

# Cable-connectable receivers for the whole-net wiring test: ApcPowerReceiver +
# ExtensionCableReceiver so they link to a cable provider, anchored so power works.
- type: entity
  id: TriChannelLightReceiverTestDummy
  components:
  - type: ApcPowerReceiver
    powerLoad: 100
  - type: ExtensionCableReceiver
  - type: TriChannelPowerResponder
    channel: Light
  - type: Transform
    anchored: true

- type: entity
  id: TriChannelEquipReceiverTestDummy
  components:
  - type: ApcPowerReceiver
    powerLoad: 200
  - type: ExtensionCableReceiver
  - type: Transform
    anchored: true
";

    /// <summary>The player setting defaults to AUTO_ON on every channel (apc.dm:36-39).</summary>
    [Test]
    public async Task ChannelSettingsDefaultToAutoOn()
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
                Assert.That(comp.EquipSetting, Is.EqualTo(ApcChannelStatus.AutoOn));
                Assert.That(comp.LightSetting, Is.EqualTo(ApcChannelStatus.AutoOn));
                Assert.That(comp.EnvironSetting, Is.EqualTo(ApcChannelStatus.AutoOn));
            });
        });
    }

    /// <summary>
    /// Manual On/Off settings ignore the charge ladder (vg13 autoset only adjusts AUTO
    /// channels): a manual-Off channel stays dark at full charge, a manual-On channel
    /// stays lit at a charge the ladder would auto-off it.
    /// </summary>
    [Test]
    public async Task ManualSettingIsStickyAcrossChargeChange()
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

            comp.EquipSetting = ApcChannelStatus.Off;
            _driver.Drive(ent, 1f);
            Assert.That(comp.PowerEquip, Is.False, "manual Off ignores the auto ladder at full charge.");

            comp.LightSetting = ApcChannelStatus.On;
            _driver.Drive(ent, 0.05f); // <15%: ladder would auto-off lighting
            Assert.That(comp.PowerLight, Is.True, "manual On ignores the auto ladder at low charge.");
        });
    }

    /// <summary>
    /// The server-only <see cref="ApcPowerReceiverComponent.ChannelSuppressed"/> gate
    /// composes with the device's own <see cref="ApcPowerReceiverComponent.PowerDisabled"/>:
    /// the network load is enabled only when neither holds it off, and neither flag reads
    /// the other.
    /// </summary>
    [Test]
    public async Task ChannelSuppressedComposesWithPowerDisabled()
    {
        EntityUid dev = default;
        await Server.WaitPost(() =>
        {
            dev = SSpawn(null);
            SEntMan.AddComponent<ApcPowerReceiverComponent>(dev);
        });

        await Server.WaitAssertion(() =>
        {
            var r = SEntMan.GetComponent<ApcPowerReceiverComponent>(dev);

            Assert.That(r.NetworkLoad.Enabled, Is.True, "enabled by default.");

            r.ChannelSuppressed = true;
            Assert.That(r.NetworkLoad.Enabled, Is.False, "channel cut disables the load.");
            Assert.That(r.PowerDisabled, Is.False, "channel cut must not read as the device's own off-switch.");

            r.PowerDisabled = true;
            Assert.That(r.NetworkLoad.Enabled, Is.False);

            r.ChannelSuppressed = false;
            Assert.That(r.NetworkLoad.Enabled, Is.False, "self-disable still holds it off.");
            Assert.That(r.PowerDisabled, Is.True);

            r.PowerDisabled = false;
            Assert.That(r.NetworkLoad.Enabled, Is.True, "clearing both re-enables.");
        });
    }

    /// <summary>
    /// The real bug fix: an APC powers devices spread across its whole <c>ApcNet</c> — every
    /// LV cable tile is its own provider, and devices link to the nearest cable, not the APC.
    /// Cutting a channel must suppress that channel's receivers across the entire net (and
    /// pow3r must actually unpower them), not just the few wired directly to the APC tile.
    /// This wires real <c>APCBasic</c> + <c>CableApcExtension</c> + cable-connected receivers
    /// and toggles via the public <see cref="ApcSystem.SetChannelSetting"/> path.
    /// </summary>
    [Test]
    public async Task ChannelCutUnpowersCableConnectedReceiversAcrossTheNet()
    {
        EntityUid apc = default, lightDev = default, equipDev = default;
        ApcPowerReceiverComponent lightRecv = default!, equipRecv = default!;
        ApcPowerProviderComponent apcProvider = default!;

        await Server.WaitPost(() =>
        {
            _mapSys.CreateMap(out var mapId);
            var grid = _mapMan.CreateGridEntity(mapId);

            const int len = 5;
            for (var i = 0; i < len; i++)
                _mapSys.SetTile(grid, new Vector2i(0, i), new Tile(1));

            var apcProtoId = "APCBasic";
            var cableProtoId = "CableApcExtension";
            var lightProtoId = "TriChannelLightReceiverTestDummy";
            var equipProtoId = "TriChannelEquipReceiverTestDummy";

            apc = SSpawnAtPosition(apcProtoId, grid.Owner.ToCoordinates(0, 0));

            // A contiguous LV cable run so the APC + cables form one ApcNet.
            for (var i = 0; i < len; i++)
            {
                var cable = SSpawnAtPosition(cableProtoId, grid.Owner.ToCoordinates(0, i));
                _cable.SetProviderTransferRange(cable, 2);
            }

            // The APC tile's own provider must NOT reach the devices, so they connect to the
            // cable network (the real in-game topology) rather than directly to the APC.
            _cable.SetProviderTransferRange(apc, 0);

            lightDev = SSpawnAtPosition(lightProtoId, grid.Owner.ToCoordinates(0, 4));
            equipDev = SSpawnAtPosition(equipProtoId, grid.Owner.ToCoordinates(0, 3));
            _cable.SetReceiverReceptionRange(lightDev, 2);
            _cable.SetReceiverReceptionRange(equipDev, 2);

            lightRecv = SEntMan.GetComponent<ApcPowerReceiverComponent>(lightDev);
            equipRecv = SEntMan.GetComponent<ApcPowerReceiverComponent>(equipDev);
            apcProvider = SEntMan.GetComponent<ApcPowerProviderComponent>(apc);
        });

        await RunTicksSync(10); // node grouping + cable connection + power solve

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(lightRecv.Powered, Is.True, "light device should power up through the cable net.");
                Assert.That(equipRecv.Powered, Is.True, "equip device should power up through the cable net.");
                // The bug's premise: cable-connected devices are NOT on the APC's own provider.
                Assert.That(apcProvider.LinkedReceivers, Does.Not.Contain(lightRecv),
                    "the light device lives on a cable provider, not the APC's own provider.");
                Assert.That(_gating.GetChannelDraw(apcProvider, PowerChannel.Light), Is.EqualTo(100f),
                    "per-channel draw must sum across the whole net, not just the APC's provider.");
                Assert.That(_gating.GetChannelDraw(apcProvider, PowerChannel.Equip), Is.EqualTo(200f));
            });
        });

        await Server.WaitPost(() => _apcSys.SetChannelSetting(apc, PowerChannel.Light, ApcChannelStatus.Off));
        await RunTicksSync(10);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(lightRecv.ChannelSuppressed, Is.True, "Light off suppresses the cable-connected light device.");
                Assert.That(lightRecv.Powered, Is.False, "and pow3r actually unpowers it across the net.");
                Assert.That(equipRecv.ChannelSuppressed, Is.False, "the equip device is on another channel, untouched.");
                Assert.That(equipRecv.Powered, Is.True);
                Assert.That(_gating.GetChannelDraw(apcProvider, PowerChannel.Light), Is.EqualTo(0f),
                    "a cut channel reads ~0 draw.");
            });
        });

        await Server.WaitPost(() => _apcSys.SetChannelSetting(apc, PowerChannel.Light, ApcChannelStatus.On));
        await RunTicksSync(10);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(lightRecv.ChannelSuppressed, Is.False, "Light on restores the device.");
                Assert.That(lightRecv.Powered, Is.True);
            });
        });
    }

    /// <summary>The base tube light is tagged onto the Light channel.</summary>
    [Test]
    public async Task BaseLightCarriesLightChannelTag()
    {
        await Server.WaitAssertion(() =>
        {
            // Indirect through a variable: the RA0033 analyzer forbids a string literal here.
            var lightProtoId = "PoweredlightEmpty";
            var proto = SProtoMan.Index<EntityPrototype>(lightProtoId);
            Assert.That(
                proto.TryGetComponent<TriChannelPowerResponderComponent>(out var responder, SEntMan.ComponentFactory),
                Is.True, "base tube light must carry TriChannelPowerResponder.");
            Assert.That(responder!.Channel, Is.EqualTo(PowerChannel.Light));
        });
    }

    /// <summary>
    /// Regression: the access-gated set-channel handler (<c>ApcSystem.OnSetChannel</c>)
    /// admin-logs the change with the channel and setting enums interpolated in. Only
    /// entity-representation values may carry a <c>LogStringHandler</c> format tag (e.g.
    /// <c>:user</c>); applying one to a plain enum forwards it as a .NET format string and
    /// throws <see cref="System.FormatException"/> at runtime, crashing the server. The
    /// other tests call <see cref="ApcSystem.SetChannelSetting"/> directly and never touch
    /// this path, so it needs its own guard: raise the real BUI message and assert the
    /// handler runs past the admin log and applies the setting.
    /// </summary>
    [Test]
    public async Task SetChannelMessageRunsTheAdminLogWithoutThrowing()
    {
        EntityUid apc = default, actor = default;
        await Server.WaitPost(() =>
        {
            // Indirect through a variable: the RA0033 analyzer forbids a string literal here.
            var apcProtoId = "TriChannelApcInterfaceTestApc";
            apc = SSpawn(apcProtoId);
            actor = SSpawn(null);
        });

        await Server.WaitAssertion(() =>
        {
            var msg = new ApcSetChannelMessage(PowerChannel.Light, ApcChannelStatus.Off) { Actor = actor };

            Assert.DoesNotThrow(
                () => SEntMan.EventBus.RaiseLocalEvent(apc, msg),
                "the set-channel admin log must not apply a format tag to the channel/setting enums.");

            var comp = SEntMan.GetComponent<TriChannelApcComponent>(apc);
            Assert.That(comp.LightSetting, Is.EqualTo(ApcChannelStatus.Off),
                "the handler ran past the admin log and applied the setting.");
        });
    }
}
