using Content.Server.Atmos.EntitySystems;
using Content.IntegrationTests.Fixtures;
using Content.Server.Atmos.Piping.EntitySystems;
using Content.Server.Atmos.Piping.Trinary.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.Piping;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;

namespace Content.IntegrationTests.Tests.Atmos;

[TestFixture]
public sealed class GridJoinTest : GameTest
{
    private const string CanisterProtoId = "AirCanister";
    private const string MixerProtoId = "GasMixer";
    private const string FilterProtoId = "GasFilter";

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

    // Regression guard: an enabled gas mixer/filter that is unanchored (leaves atmosphere) must
    // drop to its idle sprite, and re-anchoring must restore the running sprite — all while
    // preserving the user/map Enabled preset.
    [Test]
    public async Task TestMixerVisualRefreshesOnUnanchor()
    {
        // RA0002: GasMixerComponent.Enabled is [Access]-restricted to GasMixerSystem; the test
        // sets the preset directly to stand in for a user/map toggle.
#pragma warning disable RA0002
        await AssertTrinaryVisualRefreshesOnUnanchor<GasMixerComponent>(
            MixerProtoId,
            (c, enabled) => c.Enabled = enabled,
            c => c.Enabled);
#pragma warning restore RA0002
    }

    [Test]
    public async Task TestFilterVisualRefreshesOnUnanchor()
    {
        // RA0002: GasFilterComponent.Enabled is [Access]-restricted to GasFilterSystem; the test
        // sets the preset directly to stand in for a user/map toggle.
#pragma warning disable RA0002
        await AssertTrinaryVisualRefreshesOnUnanchor<GasFilterComponent>(
            FilterProtoId,
            (c, enabled) => c.Enabled = enabled,
            c => c.Enabled);
#pragma warning restore RA0002
    }

    private async Task AssertTrinaryVisualRefreshesOnUnanchor<TComp>(
        string protoId,
        Action<TComp, bool> setEnabled,
        Func<TComp, bool> getEnabled)
        where TComp : IComponent
    {
        var pair = Pair;
        var server = pair.Server;

        var entMan = server.EntMan;
        var transformSystem = entMan.System<SharedTransformSystem>();
        var appearanceSystem = entMan.System<AppearanceSystem>();

        var testMap = await pair.CreateTestMap();

        await server.WaitPost(() =>
        {
            // Give the grid an atmosphere so anchored devices can join it.
            entMan.AddComponent<GridAtmosphereComponent>(testMap.Grid);

            var device = entMan.Spawn(protoId);
            transformSystem.SetCoordinates(device, testMap.GridCoords);

            var comp = entMan.GetComponent<TComp>(device);
            var deviceComp = entMan.GetComponent<AtmosDeviceComponent>(device);
            var xform = entMan.GetComponent<TransformComponent>(device);

            // Set the user/map preset: the device is "on".
            setEnabled(comp, true);

            // Anchor it: it joins the grid atmosphere and should now show its running sprite.
            Assert.That(transformSystem.AnchorEntity((device, xform)), Is.True);
            Assert.That(deviceComp.JoinedGrid, Is.Not.Null, "Anchored device should be on-grid.");
            Assert.That(appearanceSystem.TryGetData<bool>(device, FilterVisuals.Enabled, out var anchoredVisual), Is.True);
            Assert.That(anchoredVisual, Is.True, "An enabled, on-grid device should show its running sprite.");

            // Unanchor it: it leaves atmosphere. The sprite must drop to idle, but the Enabled
            // preset must be preserved.
            transformSystem.Unanchor(device, xform);
            Assert.That(deviceComp.JoinedGrid, Is.Null, "Unanchored device should be off-grid.");
            Assert.That(getEnabled(comp), Is.True, "Unanchoring must preserve the Enabled preset.");
            Assert.That(appearanceSystem.TryGetData<bool>(device, FilterVisuals.Enabled, out var offGridVisual), Is.True);
            Assert.That(offGridVisual, Is.False, "An off-grid device must show its idle sprite.");

            // Re-anchor it: the sprite must refresh back to running, reflecting the preserved preset.
            Assert.That(transformSystem.AnchorEntity((device, xform)), Is.True);
            Assert.That(deviceComp.JoinedGrid, Is.Not.Null, "Re-anchored device should be on-grid again.");
            Assert.That(getEnabled(comp), Is.True, "Re-anchoring must preserve the Enabled preset.");
            Assert.That(appearanceSystem.TryGetData<bool>(device, FilterVisuals.Enabled, out var reanchoredVisual), Is.True);
            Assert.That(reanchoredVisual, Is.True, "A re-anchored enabled device should show its running sprite again.");
        });
    }
}
