using Content.Client.Power;
using Content.Shared._VG.Atmos.Visuals;
using Robust.Client.GameObjects;

namespace Content.Client._VG.Atmos.Visualizers;

/// <summary>
/// Client-side appearance handler for the portable air pump. Layout mirrors
/// <see cref="Content.Client.Atmos.Visualizers.PortableScrubberSystem"/> with the
/// addition of a directional accent driven by <see cref="PortableAirPumpVisuals.IsReleasing"/>.
/// </summary>
public sealed class PortableAirPumpVisualsSystem : VisualizerSystem<PortableAirPumpVisualsComponent>
{
    protected override void OnAppearanceChange(EntityUid uid, PortableAirPumpVisualsComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        if (AppearanceSystem.TryGetData<bool>(uid, PortableAirPumpVisuals.IsFull, out var isFull, args.Component)
            && AppearanceSystem.TryGetData<bool>(uid, PortableAirPumpVisuals.IsRunning, out var isRunning, args.Component))
        {
            var runningState = isRunning ? component.RunningState : component.IdleState;
            SpriteSystem.LayerSetRsiState((uid, args.Sprite), PortableAirPumpVisualLayers.IsRunning, runningState);

            var fullState = isFull ? component.FullState : component.ReadyState;
            SpriteSystem.LayerSetRsiState((uid, args.Sprite), PowerDeviceVisualLayers.Powered, fullState);
        }

        if (AppearanceSystem.TryGetData<bool>(uid, PortableAirPumpVisuals.IsDraining, out var isDraining, args.Component))
        {
            SpriteSystem.LayerSetVisible((uid, args.Sprite), PortableAirPumpVisualLayers.IsDraining, isDraining);
        }

        if (AppearanceSystem.TryGetData<bool>(uid, PortableAirPumpVisuals.IsReleasing, out var isReleasing, args.Component))
        {
            SpriteSystem.LayerSetVisible((uid, args.Sprite), PortableAirPumpVisualLayers.IsReleasing, isReleasing);
        }
    }
}

public enum PortableAirPumpVisualLayers : byte
{
    IsRunning,
    IsDraining,
    IsReleasing,
}
