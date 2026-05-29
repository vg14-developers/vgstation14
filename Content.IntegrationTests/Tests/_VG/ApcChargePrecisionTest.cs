#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared.APC;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._VG;

/// <summary>
/// Issue #102 — the APC UI must display the real charge fraction with at
/// least 1% precision, not the legacy upstream 5%-quantized value. This
/// fixture pushes a non-5%-multiple charge through the server and asserts
/// the UI state carries it through unchanged.
/// </summary>
[TestFixture]
[TestOf(typeof(ApcSystem))]
public sealed class ApcChargePrecisionTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly ApcSystem _apcSystem = default!;
    [SidedDependency(Side.Server)] private readonly UserInterfaceSystem _uiSystem = default!;

    private static readonly (float Stored, float Capacity, float Expected)[] Cases =
    {
        (733f, 1000f, 0.733f),  // would round to 0.75 under the old 5% quantizer
        (271f, 1000f, 0.271f),  // would round to 0.25 (or 0.30 — both wrong)
        (12f,  1000f, 0.012f),  // sub-5% charge must not collapse to 0
        (998f, 1000f, 0.998f),  // near-full must not round up to 1.00
    };

    [Test, TestCaseSource(nameof(Cases))]
    public async Task UiStateReportsUnroundedCharge((float Stored, float Capacity, float Expected) testCase)
    {
        EntityUid apc = default;

        await Server.WaitPost(() =>
        {
            apc = SSpawn("APCBasic");

            var netBat = SEntMan.GetComponent<PowerNetworkBatteryComponent>(apc);
            netBat.NetworkBattery.Capacity = testCase.Capacity;
            netBat.NetworkBattery.CurrentStorage = testCase.Stored;
        });

        await Server.WaitPost(() => _apcSystem.UpdateUIState(apc));

        await Server.WaitAssertion(() =>
        {
            Assert.That(_uiSystem.TryGetUiState<ApcBoundInterfaceState>(apc, ApcUiKey.Key, out var state),
                Is.True, "APC should have published a UI state after UpdateUIState.");

            // Tolerance is float-noise only; the bug rounded to 0.05 increments,
            // so anything below ~0.001 catches it.
            Assert.That(state!.Charge, Is.EqualTo(testCase.Expected).Within(0.001f),
                $"Charge wire value should equal CurrentStorage / Capacity ({testCase.Expected}), not the 5%-quantized value.");
        });
    }

    /// <summary>
    /// Zero-capacity edge case — guard against the divide-by-zero that the
    /// original quantizer didn't have to handle (it could produce NaN, which
    /// then poisoned the wire and the UI label).
    /// </summary>
    [Test]
    public async Task ZeroCapacityReportsZeroCharge()
    {
        EntityUid apc = default;

        await Server.WaitPost(() =>
        {
            apc = SSpawn("APCBasic");

            var netBat = SEntMan.GetComponent<PowerNetworkBatteryComponent>(apc);
            netBat.NetworkBattery.Capacity = 0f;
            netBat.NetworkBattery.CurrentStorage = 0f;
        });

        await Server.WaitPost(() => _apcSystem.UpdateUIState(apc));

        await Server.WaitAssertion(() =>
        {
            Assert.That(_uiSystem.TryGetUiState<ApcBoundInterfaceState>(apc, ApcUiKey.Key, out var state),
                Is.True);
            Assert.That(float.IsFinite(state!.Charge), Is.True, "Charge must not be NaN/Infinity even with a zero-capacity battery.");
            Assert.That(state.Charge, Is.EqualTo(0f));
        });
    }
}
