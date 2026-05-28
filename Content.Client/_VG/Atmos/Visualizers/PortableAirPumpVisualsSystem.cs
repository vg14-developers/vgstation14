using Content.Client._VG.Atmos.Visualizers.Components;
using Content.Client.Power;
using Content.Shared._VG.Atmos.Visuals;
using Robust.Client.GameObjects;

namespace Content.Client._VG.Atmos.Visualizers;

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
    }
}

public enum PortableAirPumpVisualLayers : byte
{
    IsRunning,
    IsDraining,
}
