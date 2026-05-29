using Content.Shared._VG.Disposal;
using Content.Shared.SubFloor;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Timing;

namespace Content.Client._VG.Disposal;

/// <summary>
/// Plays the one-shot grate flick on disposal inlets (<c>intake-closing</c>) and
/// outlets (<c>outlet-open</c>) whenever the server bumps
/// <see cref="DisposalInletOutletVisuals.LastActivation"/>. Mirrors vg13's
/// <c>flick("intake-closing", src)</c> / <c>flick("outlet-open", src)</c>.
/// </summary>
public sealed class DisposalInletOutletVisualizerSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly AnimationPlayerSystem _player = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SpriteSystem _sprite = default!;

    private const string AnimationKey = "_vg_disposal_grate";

    /// <summary>
    /// How recent an activation must be (relative to client time) for us to play
    /// its flick. Stops a stale timestamp from replaying the moment a grate scrolls
    /// into view; genuine activations arrive within a tick or two.
    /// </summary>
    private static readonly TimeSpan FreshnessWindow = TimeSpan.FromSeconds(1);

    // Lengths match the RSI animation totals in
    // Resources/Textures/Structures/Piping/disposal.rsi/meta.json.
    private static readonly Animation IntakeAnimation = MakeFlick("intake-closing", 1.2);
    private static readonly Animation OutletAnimation = MakeFlick("outlet-open", 4.2);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DisposalInletComponent, AppearanceChangeEvent>(OnInletAppearance);
        SubscribeLocalEvent<DisposalOutletComponent, AppearanceChangeEvent>(OnOutletAppearance);
        SubscribeLocalEvent<DisposalInletComponent, AnimationCompletedEvent>(OnInletComplete);
        SubscribeLocalEvent<DisposalOutletComponent, AnimationCompletedEvent>(OnOutletComplete);
    }

    private void OnInletAppearance(EntityUid uid, DisposalInletComponent comp, ref AppearanceChangeEvent args)
        => TryFlick(uid, ref args, IntakeAnimation);

    private void OnOutletAppearance(EntityUid uid, DisposalOutletComponent comp, ref AppearanceChangeEvent args)
        => TryFlick(uid, ref args, OutletAnimation);

    private void OnInletComplete(EntityUid uid, DisposalInletComponent comp, AnimationCompletedEvent args)
        => ResetGrate(uid, args, "intake");

    private void OnOutletComplete(EntityUid uid, DisposalOutletComponent comp, AnimationCompletedEvent args)
        => ResetGrate(uid, args, "outlet");

    private void TryFlick(EntityUid uid, ref AppearanceChangeEvent args, Animation animation)
    {
        if (args.Sprite == null)
            return;

        if (!_appearance.TryGetData<TimeSpan>(uid, DisposalInletOutletVisuals.LastActivation, out var last, args.Component)
            || last == TimeSpan.Zero
            || _timing.CurTime - last > FreshnessWindow)
            return;

        var player = EnsureComp<AnimationPlayerComponent>(uid);
        if (_player.HasRunningAnimation(uid, player, AnimationKey))
            return;

        _player.Play((uid, player), animation, AnimationKey);
    }

    private void ResetGrate(EntityUid uid, AnimationCompletedEvent args, string baseState)
    {
        if (args.Key != AnimationKey)
            return;

        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;

        // Flicking leaves the layer on the animation's last frame; snap it back to
        // the resting grate sprite.
        if (_sprite.LayerMapTryGet((uid, sprite), SubfloorLayers.FirstLayer, out var layer, false))
            _sprite.LayerSetRsiState((uid, sprite), layer, baseState);
    }

    private static Animation MakeFlick(string state, double seconds) => new()
    {
        Length = TimeSpan.FromSeconds(seconds),
        AnimationTracks =
        {
            new AnimationTrackSpriteFlick
            {
                LayerKey = SubfloorLayers.FirstLayer,
                KeyFrames = { new AnimationTrackSpriteFlick.KeyFrame(new RSI.StateId(state), 0f) },
            },
        },
    };
}
