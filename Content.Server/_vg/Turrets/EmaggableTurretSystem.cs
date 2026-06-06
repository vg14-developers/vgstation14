using Content.Shared.Emag.Systems;
using Content.Shared.Popups;
using Content.Shared.Turrets;

namespace Content.Server._vg.Turrets;

/// <summary>
/// Ports vgstation13's portable-turret emag behaviour: shorting out a turret's
/// threat-assessment circuits makes it open fire on <em>everyone</em>, ignoring
/// the access exemptions that normally protect crew.
///
/// vg13 reference: <c>/obj/machinery/turret/portable/emag_act</c> in
/// <c>code/game/machinery/portable_turret.dm:226</c> sets <c>emagged = 1</c> and
/// clears <c>req_access</c>; the downstream effect lives in <c>assess_perp</c>
/// (<c>code/game/machinery/portable_turret.dm:452</c>):
/// <c>if(src.emagged) return PERP_LEVEL_ARREST + rand(...)</c> — an emagged
/// turret always assesses every target above the arrest threshold, i.e. it
/// targets all non-silicon mobs regardless of ID/access. The user-facing line
/// (<c>portable_turret.dm:229</c>) is "You short out [src]'s threat assessment
/// circuits."
/// vg13_sha 8f05182163946c4133aa829e5e4ea96c1abc3d37.
///
/// SS14 already has the deployable turret, its access-exemption targeting
/// (<see cref="TurretTargetSettingsSystem.EntityIsTargetForTurret"/>), the
/// control panel and the lethal/stun fire modes. This system only adds the
/// missing emag interaction: it marks the turret emagged via the existing
/// <see cref="EmaggedComponent"/> flow (so a charge is spent) and shows the
/// short-out popup. The actual "now targets everyone" effect is gated in
/// <see cref="TurretTargetSettingsSystem.EntityIsTargetForTurret"/>, which
/// treats an emagged turret as having no exemptions.
/// </summary>
public sealed partial class EmaggableTurretSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TurretTargetSettingsComponent, GotEmaggedEvent>(OnEmagged);
    }

    private void OnEmagged(Entity<TurretTargetSettingsComponent> ent, ref GotEmaggedEvent args)
    {
        // vg13's turret is EMAGGABLE — shorted out by the iconic emag (cryptographic
        // sequencer), which is EmagType.Interaction in SS14, not the access-breaker's
        // EmagType.Access. The effect is sabotage of the threat-assessment circuits,
        // not an access-card overwrite.
        if (!args.Type.HasFlag(EmagType.Interaction))
            return;

        // Already shorted out — don't burn another charge (mirrors vg13's
        // `if(!emagged)` guard at portable_turret.dm:227).
        if (HasComp<Content.Shared.Emag.Components.EmaggedComponent>(ent))
            return;

        _popup.PopupEntity(Loc.GetString("emag-turret-success"), ent, args.UserUid, PopupType.Medium);

        // Handle the event so EmagSystem spends a charge and applies EmaggedComponent.
        // EntityIsTargetForTurret keys off that component to drop all exemptions.
        args.Handled = true;
    }
}
