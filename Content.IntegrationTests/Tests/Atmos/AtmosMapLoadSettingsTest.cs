using System.Collections.Generic;
using Content.Server.Atmos.Piping.EntitySystems;
using Content.Server.Atmos.Piping.Trinary.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.Piping.Binary.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.Atmos;

/// <summary>
/// Test for ensuring that atmospherics components deserialize and spawn with settings applied.
/// </summary>
[TestFixture]
public sealed class AtmosMapLoadSettingsTest : AtmosTest
{
    // These values correspond to settings in the test map.
    private const float PumpSetting = 180f;
    private const float MixerMainSetting = 0.1f;
    private const float MixerSideSetting = 0.9f;

    /// <summary>
    /// Test map containing saved atmos components.
    /// </summary>
    protected override ResPath? TestMapPath => new("Maps/Test/Atmospherics/load_atmos_test_room.yml");

    /// <summary>
    /// Test to verify that the settings have been properly applied.
    /// </summary>
    [Test]
    public async Task TestMapLoading()
    {
        await Server.WaitAssertion(() =>
        {
            var volumePumpQuery = SEntMan.EntityQueryEnumerator<GasVolumePumpComponent>();
            while (volumePumpQuery.MoveNext(out var volumePump))
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(volumePump.Enabled, Is.True, "Volume pump did not load enabled!");
                    Assert.That(
                        volumePump.TransferRate,
                        Is.EqualTo(PumpSetting),
                        "Volume pump did not load correct setting!"
                        );
                }
            }

            var pressurePumpQuery = SEntMan.EntityQueryEnumerator<GasPressurePumpComponent>();
            while (pressurePumpQuery.MoveNext(out var pressurePump))
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(pressurePump.Enabled, Is.True, "Pressure pump did not load enabled!");
                    Assert.That(
                        pressurePump.TargetPressure,
                        Is.EqualTo(PumpSetting),
                        "Pressure pump did not load correct setting!"
                        );
                }
            }

            var mixerQuery = SEntMan.EntityQueryEnumerator<GasMixerComponent>();
            while (mixerQuery.MoveNext(out var mixer))
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(mixer.Enabled, Is.True, "Mixer did not load enabled!");
                    Assert.That(
                        mixer.TargetPressure,
                        Is.EqualTo(PumpSetting),
                        "Mixer pump did not load correct setting!"
                        );
                    Assert.That(
                        mixer.InletOneConcentration,
                        Is.EqualTo(MixerMainSetting),
                        "Mixer split did not load correct setting!"
                        );
                    Assert.That(
                        mixer.InletTwoConcentration,
                        Is.EqualTo(MixerSideSetting),
                        "Mixer split did not load correct setting!"
                        );
                }
            }

            var filterQuery = SEntMan.EntityQueryEnumerator<GasFilterComponent>();
            while (filterQuery.MoveNext(out var filter))
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(filter.Enabled, Is.True, "Filter did not load enabled!");
                    Assert.That(
                        filter.TransferRate,
                        Is.EqualTo(PumpSetting),
                        "Filter did not load correct setting!"
                        );
                }
            }
        });
    }

    /// <summary>
    /// Regression test for vg14 issue #40: gas mixers, gas filters, volume pumps, and
    /// pressure pumps must keep their <c>Enabled</c> state across an atmos rejoin cycle.
    /// That cycle is the path the bug travels through at roundstart — devices initialise
    /// before the grid's <c>GridAtmosphereComponent</c> is ready, land in the off-grid
    /// queue, and are later rejoined by <c>AtmosDeviceSystem.Update</c>. Rejoin raises
    /// <c>AtmosDeviceDisabledEvent</c> followed by <c>AtmosDeviceEnabledEvent</c>; the
    /// bug was that the four device systems force-disabled <c>Enabled</c> in the disabled
    /// handler and never resubscribed to re-enable, so map-defined presets were lost.
    /// </summary>
    [Test]
    public async Task TestRejoinPreservesEnabledState()
    {
        await Server.WaitAssertion(() =>
        {
            var atmosDevice = SEntMan.System<AtmosDeviceSystem>();
            var volumePumpUids = new List<EntityUid>();
            var pressurePumpUids = new List<EntityUid>();
            var mixerUids = new List<EntityUid>();
            var filterUids = new List<EntityUid>();

            var volumePumpQuery = SEntMan.EntityQueryEnumerator<GasVolumePumpComponent, AtmosDeviceComponent>();
            while (volumePumpQuery.MoveNext(out var uid, out _, out var device))
            {
                volumePumpUids.Add(uid);
                atmosDevice.RejoinAtmosphere((uid, device));
            }

            var pressurePumpQuery = SEntMan.EntityQueryEnumerator<GasPressurePumpComponent, AtmosDeviceComponent>();
            while (pressurePumpQuery.MoveNext(out var uid, out _, out var device))
            {
                pressurePumpUids.Add(uid);
                atmosDevice.RejoinAtmosphere((uid, device));
            }

            var mixerQuery = SEntMan.EntityQueryEnumerator<GasMixerComponent, AtmosDeviceComponent>();
            while (mixerQuery.MoveNext(out var uid, out _, out var device))
            {
                mixerUids.Add(uid);
                atmosDevice.RejoinAtmosphere((uid, device));
            }

            var filterQuery = SEntMan.EntityQueryEnumerator<GasFilterComponent, AtmosDeviceComponent>();
            while (filterQuery.MoveNext(out var uid, out _, out var device))
            {
                filterUids.Add(uid);
                atmosDevice.RejoinAtmosphere((uid, device));
            }

            // Guard against silent coverage loss if the test map is edited.
            Assert.That(volumePumpUids, Is.Not.Empty, "Test map has no volume pump to exercise.");
            Assert.That(pressurePumpUids, Is.Not.Empty, "Test map has no pressure pump to exercise.");
            Assert.That(mixerUids, Is.Not.Empty, "Test map has no mixer to exercise.");
            Assert.That(filterUids, Is.Not.Empty, "Test map has no filter to exercise.");

            using (Assert.EnterMultipleScope())
            {
                foreach (var uid in volumePumpUids)
                    Assert.That(SEntMan.GetComponent<GasVolumePumpComponent>(uid).Enabled, Is.True,
                        $"Volume pump {uid} lost Enabled across RejoinAtmosphere.");

                foreach (var uid in pressurePumpUids)
                    Assert.That(SEntMan.GetComponent<GasPressurePumpComponent>(uid).Enabled, Is.True,
                        $"Pressure pump {uid} lost Enabled across RejoinAtmosphere.");

                foreach (var uid in mixerUids)
                    Assert.That(SEntMan.GetComponent<GasMixerComponent>(uid).Enabled, Is.True,
                        $"Mixer {uid} lost Enabled across RejoinAtmosphere.");

                foreach (var uid in filterUids)
                    Assert.That(SEntMan.GetComponent<GasFilterComponent>(uid).Enabled, Is.True,
                        $"Filter {uid} lost Enabled across RejoinAtmosphere.");
            }
        });
    }
}
