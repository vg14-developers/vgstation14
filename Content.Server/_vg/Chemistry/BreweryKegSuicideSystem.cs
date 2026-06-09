using Content.Shared._vg.Chemistry.Components;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chat;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage.Components;
using Content.Shared.FixedPoint;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Robust.Shared.Player;

namespace Content.Server._vg.Chemistry;

/// <summary>
/// Handles a player committing suicide on a brewery beer keg by drinking its contents.
/// Faithful port of vg13
/// <c>/obj/structure/reagent_dispensers/brewerybeerkeg/suicide_act</c>
/// (<c>code/modules/reagents/reagent_dispenser.dm:509-512</c>): the victim drinks
/// <c>amount_per_transfer_from_this</c> of the keg and dies of the resulting toxin loss
/// (<c>SUICIDE_ACT_TOXLOSS</c>).
/// </summary>
public sealed partial class BreweryKegSuicideSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private StomachSystem _stomach = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private SharedSuicideSystem _suicide = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BreweryKegSuicideComponent, SuicideByEnvironmentEvent>(OnSuicideByEnvironment);
    }

    private void OnSuicideByEnvironment(Entity<BreweryKegSuicideComponent> ent, ref SuicideByEnvironmentEvent args)
    {
        if (args.Handled)
            return;

        var victim = args.Victim;

        // The keg can only kill something that takes damage.
        if (!TryComp<DamageableComponent>(victim, out var damageable))
            return;

        // vg13 prints to viewers: "[user] is placing \his mouth underneath the keg nozzle..."
        // reagent_dispenser.dm:510
        var othersMessage = Loc.GetString("brewery-keg-suicide-others-message",
            ("victim", Identity.Entity(victim, EntityManager)));
        var selfMessage = Loc.GetString("brewery-keg-suicide-self-message");
        _popup.PopupEntity(othersMessage, victim, Filter.PvsExcept(victim), true, PopupType.LargeCaution);
        _popup.PopupEntity(selfMessage, victim, victim, PopupType.LargeCaution);

        // vg13 drinks amount_per_transfer_from_this of the keg into the user. reagent_dispenser.dm:511
        if (_solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out var soln, out _)
            && _body.TryGetOrgansWithComponent<StomachComponent>(victim, out var stomachs))
        {
            var split = _solution.SplitSolution(soln.Value, FixedPoint2.New(ent.Comp.TransferAmount));
            foreach (var stomach in stomachs)
            {
                if (_stomach.TryTransferSolution((stomach.Owner, stomach.Comp), split))
                    break;
            }
        }

        // vg13 returns SUICIDE_ACT_TOXLOSS: the suicide kills the victim via toxin loss.
        // reagent_dispenser.dm:512
        _suicide.ApplyLethalDamage((victim, damageable), ent.Comp.DamageType);
        args.Handled = true;
    }
}
