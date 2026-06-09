using Content.Shared.Damage.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._vg.Chemistry.Components;

/// <summary>
/// Lets a reagent dispenser (e.g. the brewery beer keg) be used to commit suicide:
/// the victim "drinks" a transfer of its contents and dies of the resulting damage.
/// Faithful port of vg13
/// <c>/obj/structure/reagent_dispensers/brewerybeerkeg/suicide_act</c>
/// (<c>code/modules/reagents/reagent_dispenser.dm:509</c>), which drinks
/// <c>amount_per_transfer_from_this</c> and returns <c>SUICIDE_ACT_TOXLOSS</c>
/// (<c>__DEFINES/setup.dm:619</c> = toxin loss).
/// </summary>
[RegisterComponent]
public sealed partial class BreweryKegSuicideComponent : Component
{
    /// <summary>Name of the keg solution drunk during the suicide. Matches the keg's fill solution.</summary>
    [DataField]
    public string Solution = "tank";

    /// <summary>
    /// How much of the keg's contents the victim drinks, mirroring vg13
    /// <c>amount_per_transfer_from_this</c> (<c>reagent_dispenser.dm:386</c>, default 10u).
    /// </summary>
    [DataField]
    public int TransferAmount = 10;

    /// <summary>
    /// Damage type applied to kill the victim. vg13 returns <c>SUICIDE_ACT_TOXLOSS</c>
    /// (<c>reagent_dispenser.dm:512</c>), i.e. toxin loss.
    /// </summary>
    [DataField]
    public ProtoId<DamageTypePrototype> DamageType = "Poison";
}
