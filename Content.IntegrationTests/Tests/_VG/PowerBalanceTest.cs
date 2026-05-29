#nullable enable
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Light.Components;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._VG;

/// <summary>
/// Verifies the /vg/ power-and-battery balance pass (issue #43): APCs,
/// substations and SMES units carry enough charge to sustain the station for
/// a vg-appropriate duration; emergency oxygen tanks spawn full with the
/// new volumes; flashlight cells drain slowly enough to last a round.
/// </summary>
[TestFixture]
public sealed class PowerBalanceTest : Fixtures.GameTest
{
    [SidedDependency(Side.Server)] private readonly SharedBatterySystem _battery = default!;

    private const float OneAtmosphere = 101.325f;

    // APC capacities (joules): basic 1.8 kWh = 1,800,000 J etc.
    [TestCase("APCBasic", 1_800_000f)]
    [TestCase("APCHighCapacity", 4_320_000f)]
    [TestCase("APCSuperCapacity", 6_480_000f)]
    [TestCase("APCHyperCapacity", 9_360_000f)]
    [TestCase("APCXenoborg", 1_800_000f)]
    public async Task ApcsSpawnAtExpectedCapacity(string proto, float expectedMaxCharge)
    {
        EntityUid apc = default;
        await Server.WaitPost(() => apc = SSpawn(proto));

        await Server.WaitAssertion(() =>
        {
            Assert.That(STryComp<BatteryComponent>(apc, out var battery),
                $"{proto} should have BatteryComponent.");
            Assert.That(battery!.MaxCharge, Is.EqualTo(expectedMaxCharge),
                $"{proto} max charge should be {expectedMaxCharge} J.");
            Assert.That(_battery.GetCharge((apc, battery)), Is.EqualTo(expectedMaxCharge),
                $"{proto} should spawn fully charged so departments do not lose power minutes into the round.");
        });
    }

    // Substations: 10 kWh basic, 6.5 kWh wallmount.
    [TestCase("SubstationBasic", 36_000_000f)]
    [TestCase("SubstationWallBasic", 23_400_000f)]
    public async Task SubstationsSpawnAtExpectedCapacity(string proto, float expectedMaxCharge)
    {
        EntityUid sub = default;
        await Server.WaitPost(() => sub = SSpawn(proto));

        await Server.WaitAssertion(() =>
        {
            Assert.That(STryComp<BatteryComponent>(sub, out var battery),
                $"{proto} should have BatteryComponent.");
            Assert.That(battery!.MaxCharge, Is.EqualTo(expectedMaxCharge),
                $"{proto} max charge should be {expectedMaxCharge} J.");
            Assert.That(_battery.GetCharge((sub, battery)), Is.EqualTo(expectedMaxCharge),
                $"{proto} should spawn fully charged.");
        });
    }

    // SMES: 25 kWh basic, 50 kWh advanced.
    [TestCase("SMESBasic", 90_000_000f)]
    [TestCase("SMESAdvanced", 180_000_000f)]
    public async Task SmesUnitsSpawnAtExpectedCapacity(string proto, float expectedMaxCharge)
    {
        EntityUid smes = default;
        await Server.WaitPost(() => smes = SSpawn(proto));

        await Server.WaitAssertion(() =>
        {
            Assert.That(STryComp<BatteryComponent>(smes, out var battery),
                $"{proto} should have BatteryComponent.");
            Assert.That(battery!.MaxCharge, Is.EqualTo(expectedMaxCharge),
                $"{proto} max charge should be {expectedMaxCharge} J.");
            Assert.That(_battery.GetCharge((smes, battery)), Is.EqualTo(expectedMaxCharge),
                $"{proto} should spawn fully charged.");
        });
    }

    // Emergency tanks: spawn full, with the new /vg/ moles and volumes. Mole
    // counts are checked at the gas-name level so a future ordering change in
    // GasMixture's internal array does not break the test.
    [TestCase("EmergencyOxygenTankFilled", 1.5f, Gas.Oxygen, 0.615413715f)]
    [TestCase("EmergencyNitrogenTankFilled", 1.5f, Gas.Nitrogen, 0.615413715f)]
    [TestCase("ExtendedEmergencyOxygenTankFilled", 4.5f, Gas.Oxygen, 1.846241167f)]
    [TestCase("ExtendedEmergencyNitrogenTankFilled", 4.5f, Gas.Nitrogen, 1.846241167f)]
    [TestCase("DoubleEmergencyOxygenTankFilled", 9f, Gas.Oxygen, 3.692482334f)]
    [TestCase("DoubleEmergencyNitrogenTankFilled", 9f, Gas.Nitrogen, 3.692482334f)]
    public async Task EmergencyTanksSpawnFullAtExpectedCapacity(string proto, float expectedVolume, Gas gas, float expectedMoles)
    {
        EntityUid tank = default;
        await Server.WaitPost(() => tank = SSpawn(proto));

        await Server.WaitAssertion(() =>
        {
            Assert.That(STryComp<GasTankComponent>(tank, out var gasTank),
                $"{proto} should have GasTankComponent.");
            Assert.That(gasTank!.Air.Volume, Is.EqualTo(expectedVolume).Within(0.001f),
                $"{proto} should have volume {expectedVolume} L.");
            Assert.That(gasTank.Air.GetMoles(gas), Is.EqualTo(expectedMoles).Within(0.0001f),
                $"{proto} should spawn pre-filled with {expectedMoles} mol of {gas}.");
            Assert.That(gasTank.Air.Pressure, Is.GreaterThan(OneAtmosphere),
                $"{proto} should be pressurised above one atmosphere when freshly spawned.");
        });
    }

    // Regular gas tanks: the volume change to 20 L means each tank can hold
    // ~4x more gas if refilled, but spawns with the same moles so initial
    // duration is unchanged. We assert the volume only.
    [TestCase("OxygenTankFilled", 20f)]
    [TestCase("NitrogenTankFilled", 20f)]
    [TestCase("AirTankFilled", 20f)]
    [TestCase("NitrousOxideTankFilled", 20f)]
    [TestCase("PlasmaTankFilled", 20f)]
    public async Task RegularGasTanksUseLargerVolume(string proto, float expectedVolume)
    {
        EntityUid tank = default;
        await Server.WaitPost(() => tank = SSpawn(proto));

        await Server.WaitAssertion(() =>
        {
            Assert.That(STryComp<GasTankComponent>(tank, out var gasTank),
                $"{proto} should have GasTankComponent.");
            Assert.That(gasTank!.Air.Volume, Is.EqualTo(expectedVolume).Within(0.001f),
                $"{proto} should have volume {expectedVolume} L.");
        });
    }

    [Test]
    public async Task MinimumTritiumOxyburnEnergyScalesWithTankVolume()
    {
        // GasTankBase volume went 5 L → 20 L (4x). The singletank-bomb safety
        // threshold must scale by the same factor so the contract documented
        // in gas_tanks.yml holds. Read the YAML-loaded prototype rather than
        // hard-coding the threshold here — this catches both halves of the
        // invariant drifting independently.
        EntityUid tank = default;
        await Server.WaitPost(() => tank = SSpawn("OxygenTank"));

        float baseVolume = 0f;
        await Server.WaitPost(() =>
        {
            // OxygenTank inherits its volume directly from GasTankBase, so it
            // is a faithful proxy for the upstream "5 L cylinder" baseline.
            baseVolume = SEntMan.GetComponent<GasTankComponent>(tank).Air.Volume;
        });

        await Server.WaitAssertion(() =>
        {
            // 143000 J was upstream's threshold for a 5 L tank. The /vg/ pass
            // scales volume to 20 L; the threshold must follow the same ratio.
            const float upstreamVolume = 5f;
            const float upstreamThreshold = 143_000f;
            var expected = upstreamThreshold * (baseVolume / upstreamVolume);

            // Read into a local so the actual value is not a compile-time
            // constant (NUnit2007 forbids constant actual values).
            var actual = Atmospherics.MinimumTritiumOxyburnEnergy;
            Assert.That(actual, Is.EqualTo(expected).Within(1f),
                $"MinimumTritiumOxyburnEnergy must scale with GasTankBase volume — base volume is now {baseVolume} L, threshold should be {expected} J.");
        });
    }

    [Test]
    public void HandheldLightDefaultWattageIsLow()
    {
        // 0.1 W is /vg/'s value, an 8x duration boost vs the upstream 0.8 W
        // default. Verifies the component default — prototype-level overrides
        // (e.g. Seclite at 0.5) are still allowed.
        var component = new HandheldLightComponent();
        Assert.That(component.Wattage, Is.EqualTo(0.1f),
            "HandheldLightComponent.Wattage default must remain at /vg/'s 0.1 W.");
    }

    [Test]
    public async Task FlashlightDyingStateUsesNonStrobeBehaviour()
    {
        // /vg/ binary brightness: the flashlight should not strobe at low
        // charge. We assert this at the prototype level — the dying-state
        // behaviour id must be the same fade as the low-power state (not a
        // pulse).
        EntityUid flashlight = default;
        await Server.WaitPost(() => flashlight = SSpawn("FlashlightLantern"));

        await Server.WaitAssertion(() =>
        {
            Assert.That(STryComp<HandheldLightComponent>(flashlight, out var light),
                "FlashlightLantern should have HandheldLightComponent.");
            Assert.That(light!.BlinkingBehaviourId, Is.Not.EqualTo("blinking"),
                "FlashlightLantern must not strobe at low charge — the dying state should reuse the soft radiating fade instead of a hard pulse.");
            Assert.That(light.BlinkingBehaviourId, Is.EqualTo(light.RadiatingBehaviourId),
                "FlashlightLantern's dying behaviour should match its low-power behaviour for /vg/ binary brightness.");
        });
    }
}
