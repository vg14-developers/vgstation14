using Content.Shared._VG.Atmos.Visuals;
using Robust.Client.GameObjects;

namespace Content.Client._VG.Atmos.Visualizers;

/// <summary>
/// Client-side appearance handler for the portable air pump. Swaps the base layer
/// between idle/running for the on/off animation and toggles the holding-tank and
/// connector overlays, mirroring vg13's psiphon / siphon-open / siphon-connector art.
/// </summary>
public sealed class PortableAirPumpVisualsSystem : VisualizerSystem<PortableAirPumpVisualsComponent>
{
    protected override void OnAppearanceChange(EntityUid uid, PortableAirPumpVisualsComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        if (AppearanceSystem.TryGetData<bool>(uid, PortableAirPumpVisuals.IsRunning, out var isRunning, args.Component))
        {
            var runningState = isRunning ? component.RunningState : component.IdleState;
            SpriteSystem.LayerSetRsiState((uid, args.Sprite), PortableAirPumpVisualLayers.IsRunning, runningState);
        }

        if (AppearanceSystem.TryGetData<bool>(uid, PortableAirPumpVisuals.IsDraining, out var isDraining, args.Component))
        {
            SpriteSystem.LayerSetVisible((uid, args.Sprite), PortableAirPumpVisualLayers.IsDraining, isDraining);
        }

        if (AppearanceSystem.TryGetData<bool>(uid, PortableAirPumpVisuals.IsHolding, out var isHolding, args.Component))
        {
            SpriteSystem.LayerSetVisible((uid, args.Sprite), PortableAirPumpVisualLayers.IsHolding, isHolding);
        }
    }
}

public enum PortableAirPumpVisualLayers : byte
{
    IsRunning,
    IsDraining,
    IsHolding,
}
