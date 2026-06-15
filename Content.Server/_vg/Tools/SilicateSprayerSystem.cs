using Content.Shared._vg.Tools;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._vg.Tools;

/// <summary>
/// Repairs damaged windows with silicate when a <see cref="SilicateSprayerComponent"/>
/// is used on them. Mirrors vg13 <c>/obj/item/device/silicate_sprayer/proc/preattack</c>
/// dispatching to <c>/obj/structure/window/silicate_act</c> (window.dm:166): each use
/// heals as much window damage as the held silicate allows, at a fixed cost per point.
/// </summary>
public sealed partial class SilicateSprayerSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private TagSystem _tag = default!;

    private static readonly ProtoId<TagPrototype> WindowTag = "Window";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SilicateSprayerComponent, AfterInteractEvent>(OnAfterInteract);
    }

    private void OnAfterInteract(Entity<SilicateSprayerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        // vg13's silicate_act is only meaningful on windows; other silicate_act
        // targets (solar panels, glass floor turfs) are not ported here.
        if (!_tag.HasTag(target, WindowTag))
            return;

        args.Handled = true;

        if (!TryComp<DamageableComponent>(target, out var damageable))
            return;

        var damageableEnt = new Entity<DamageableComponent?>(target, damageable);

        if (!_solutionContainer.TryGetSolution(ent.Owner, ent.Comp.Solution, out var solutionEnt, out var solution))
            return;

        var available = solution.GetTotalPrototypeQuantity(ent.Comp.Reagent);
        if (available <= 0)
        {
            _popup.PopupEntity(Loc.GetString("silicate-sprayer-empty", ("sprayer", ent.Owner)), ent.Owner, args.User);
            return;
        }

        var totalDamage = _damageable.GetTotalDamage(damageableEnt);
        if (totalDamage <= 0)
        {
            _popup.PopupEntity(Loc.GetString("silicate-sprayer-target-undamaged", ("target", target)), ent.Owner, args.User);
            return;
        }

        // vg13: diff = min(damage, get_amount() / SILICATE_PER_DAMAGE)
        var repairBudget = available / ent.Comp.SilicatePerDamage;
        var repaired = FixedPoint2.Min(totalDamage, repairBudget);
        if (repaired <= 0)
            return;

        _damageable.HealEvenly(damageableEnt, -repaired, origin: args.User);

        // vg13: remove_silicate(diff * SILICATE_PER_DAMAGE)
        _solutionContainer.RemoveReagent(solutionEnt.Value, ent.Comp.Reagent, repaired * ent.Comp.SilicatePerDamage);

        _audio.PlayPvs(ent.Comp.SpraySound, ent.Owner);
        _popup.PopupEntity(Loc.GetString("silicate-sprayer-repair", ("target", target), ("sprayer", ent.Owner)), target, args.User);
    }
}
