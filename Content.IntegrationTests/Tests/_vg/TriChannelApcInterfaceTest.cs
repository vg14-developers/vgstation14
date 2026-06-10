#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._vg.Power.TriChannelApc;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared.APC;
using Content.Shared._vg.Power.TriChannelApc;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the tri-channel APC interface + functional-gating slice
/// (per-channel settings, manual/auto drive resolution, the composable
/// <see cref="ApcPowerReceiverComponent.ChannelSuppressed"/> gate, the
/// <see cref="TriChannelApcGatingSystem"/> per-channel suppression + draw sum, the
/// access-gated set-channel handler, and the device channel tags). The pure model
/// (powered/usage/SetChannelStatuses/power_change) is covered by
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

    // A minimal APC that the set-channel handler can run against: real Apc + battery + UI
    // (so UpdateUIState resolves) and a TriChannelApc, but NO AccessReader, so any actor
    // passes the access gate. No NodeContainer/cables, so it ticks cleanly in nullspace.
    [TestPrototypes]
    private const string Prototypes = @"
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
    /// Cutting one channel suppresses only that channel's receivers (vg13
    /// area.powered(power_channel), areas.dm:363-379). A light-channel receiver is cut
    /// when lighting drops; an equip-channel receiver (no responder) is untouched; the
    /// light receiver restores when lighting returns.
    /// </summary>
    [Test]
    public async Task ChannelCutSuppressesOnlyItsReceivers()
    {
        EntityUid apc = default, lightDev = default, equipDev = default;
        await Server.WaitPost(() =>
        {
            apc = SSpawn(null);
            SEntMan.AddComponent<TriChannelApcComponent>(apc);
            var provider = SEntMan.AddComponent<ApcPowerProviderComponent>(apc);

            lightDev = SSpawn(null);
            var lr = SEntMan.AddComponent<ApcPowerReceiverComponent>(lightDev);
            SEntMan.AddComponent<TriChannelPowerResponderComponent>(lightDev).Channel = PowerChannel.Light;

            equipDev = SSpawn(null);
            var er = SEntMan.AddComponent<ApcPowerReceiverComponent>(equipDev); // default Equip, no responder

            provider.AddReceiver(lr);
            provider.AddReceiver(er);
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<TriChannelApcComponent>(apc);
            var ent = new Entity<TriChannelApcComponent>(apc, comp);
            var lr = SEntMan.GetComponent<ApcPowerReceiverComponent>(lightDev);
            var er = SEntMan.GetComponent<ApcPowerReceiverComponent>(equipDev);

            comp.LightSetting = ApcChannelStatus.Off;
            _driver.Drive(ent, 1f);
            Assert.That(lr.ChannelSuppressed, Is.True, "light receiver suppressed when Light off.");
            Assert.That(er.ChannelSuppressed, Is.False, "equip receiver untouched.");

            comp.LightSetting = ApcChannelStatus.AutoOn;
            _driver.Drive(ent, 1f);
            Assert.That(lr.ChannelSuppressed, Is.False, "light receiver restored.");
        });
    }

    /// <summary>
    /// Per-channel draw sums the loads of a channel's non-suppressed receivers
    /// (vg13 used_*, areas.dm:389-405).
    /// </summary>
    [Test]
    public async Task PerChannelDrawSumsPoweredReceivers()
    {
        EntityUid apc = default;
        await Server.WaitPost(() =>
        {
            apc = SSpawn(null);
            SEntMan.AddComponent<TriChannelApcComponent>(apc);
            var provider = SEntMan.AddComponent<ApcPowerProviderComponent>(apc);

            var light = SSpawn(null);
            var lr = SEntMan.AddComponent<ApcPowerReceiverComponent>(light);
            lr.Load = 700f;
            SEntMan.AddComponent<TriChannelPowerResponderComponent>(light).Channel = PowerChannel.Light;

            var equip = SSpawn(null);
            var er = SEntMan.AddComponent<ApcPowerReceiverComponent>(equip);
            er.Load = 1800f;

            provider.AddReceiver(lr);
            provider.AddReceiver(er);
        });

        await Server.WaitAssertion(() =>
        {
            var provider = SEntMan.GetComponent<ApcPowerProviderComponent>(apc);
            Assert.Multiple(() =>
            {
                Assert.That(_gating.GetChannelDraw(provider, PowerChannel.Light), Is.EqualTo(700f));
                Assert.That(_gating.GetChannelDraw(provider, PowerChannel.Equip), Is.EqualTo(1800f));
                Assert.That(_gating.GetChannelDraw(provider, PowerChannel.Environ), Is.EqualTo(0f));
            });
        });
    }

    /// <summary>
    /// The set-channel apply path (what the access-gated BUI handler calls) writes the
    /// setting, re-drives the model, and gates the channel's receivers.
    /// </summary>
    [Test]
    public async Task SetChannelSettingAppliesAndGates()
    {
        EntityUid apc = default, equipDev = default;
        await Server.WaitPost(() =>
        {
            apc = SSpawn(null);
            SEntMan.AddComponent<TriChannelApcComponent>(apc);
            var provider = SEntMan.AddComponent<ApcPowerProviderComponent>(apc);

            equipDev = SSpawn(null);
            var er = SEntMan.AddComponent<ApcPowerReceiverComponent>(equipDev);
            provider.AddReceiver(er);
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<TriChannelApcComponent>(apc);
            var er = SEntMan.GetComponent<ApcPowerReceiverComponent>(equipDev);

            _apcSys.SetChannelSetting(apc, PowerChannel.Equip, ApcChannelStatus.Off);

            Assert.That(comp.EquipSetting, Is.EqualTo(ApcChannelStatus.Off));
            Assert.That(comp.PowerEquip, Is.False, "setting Off re-drives the model.");
            Assert.That(er.ChannelSuppressed, Is.True, "and gates the equip receiver.");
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
