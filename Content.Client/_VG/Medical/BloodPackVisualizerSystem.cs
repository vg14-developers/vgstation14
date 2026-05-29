using Content.Client.Chemistry.Visualizers;
using Content.Shared._VG.Medical;
using Content.Shared.Chemistry;
using Robust.Client.GameObjects;

namespace Content.Client._VG.Medical;

/// <summary>
/// Drives the blood-pack base sprite state:
///   - "cut" when the pack is slashed open (<see cref="BloodPackVisuals.Cut"/>).
///   - Otherwise the neutral "bloodpack-empty" outline so the tinted fill layer
///     supplies the contents colour. The default "bloodpack" sprite is avoided
///     because it has red baked into the interior, which would show through
///     non-red contents (e.g. Vox blue blood) as a stray red overlay.
/// Runs after <see cref="SolutionContainerVisualsSystem"/> so the cut state wins over fill-level
/// visibility on the same appearance change.
/// </summary>
public sealed partial class BloodPackVisualizerSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    private const string CutState = "bloodpack-cut";
    private const string OutlineState = "bloodpack-empty";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BloodPackComponent, AppearanceChangeEvent>(OnAppearanceChange,
            after: [typeof(SolutionContainerVisualsSystem)]);
    }

    private void OnAppearanceChange(Entity<BloodPackComponent> ent, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        if (!_appearance.TryGetData<bool>(ent.Owner, BloodPackVisuals.Cut, out var cut, args.Component))
            cut = ent.Comp.Cut;

        _appearance.TryGetData<float>(ent.Owner, SolutionContainerVisuals.FillFraction, out var fraction, args.Component);
        var empty = fraction <= 0f;

        var baseState = cut ? CutState : OutlineState;

        if (_sprite.LayerMapTryGet((ent.Owner, args.Sprite), BloodPackLayers.Base, out var baseLayer, false))
            _sprite.LayerSetRsiState((ent.Owner, args.Sprite), baseLayer, baseState);

        if (_sprite.LayerMapTryGet((ent.Owner, args.Sprite), SolutionContainerLayers.Fill, out var fillLayer, false))
            _sprite.LayerSetVisible((ent.Owner, args.Sprite), fillLayer, !cut && !empty);
    }
}
