using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom.Prototype;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Dataset;

namespace Content.Shared._vg.Chemistry.Components;

/// <summary>
/// Server-side randomized brewery beer keg. On <c>MapInit</c> the keg rolls a
/// randomized name, description, sprite tint and contents, mirroring vg13
/// <c>/obj/structure/reagent_dispensers/brewerybeerkeg/proc/makerandomkeg</c>
/// (<c>code/modules/reagents/reagent_dispenser.dm:392</c>).
///
/// All weights, pools and counts are vg13-sourced and surfaced as data fields so
/// the contraband variant (lower <see cref="DangerChance"/>, higher
/// <see cref="GoodChance"/>) can override them in YAML — matching vg13
/// <c>/obj/structure/reagent_dispensers/brewerybeerkeg/contraband</c>
/// (<c>reagent_dispenser.dm:521</c>).
/// </summary>
[RegisterComponent]
public sealed partial class BreweryKegComponent : Component
{
    /// <summary>Name of the solution to fill. vg13 fills the keg's own reagents holder.</summary>
    [DataField]
    public string Solution = "tank";

    /// <summary>
    /// Base reagent that fills the bulk of the keg (1000u). Default Beer.
    /// Mirrors vg13 <c>var/basechem = BEER</c> (<c>reagent_dispenser.dm:388</c>).
    /// Some rare variants null this out (no base fill).
    /// </summary>
    [DataField(customTypeSerializer: typeof(PrototypeIdSerializer<ReagentPrototype>))]
    public string? BaseChem = "Beer";

    /// <summary>How much of <see cref="BaseChem"/> to add. vg13: 1000u (<c>reagent_dispenser.dm:503</c>).</summary>
    [DataField]
    public int BaseChemAmount = 1000;

    /// <summary>
    /// Per-roll chance (0-100) the extra reagent is drawn from the dangerous pool.
    /// vg13 <c>var/dangerchance = 0</c> (<c>reagent_dispenser.dm:389</c>); contraband sets 10
    /// (<c>:523</c>). The hard-mode "station does not tip" event raised this to 60
    /// (<c>:491</c>) — surfaced as a scope candidate, not ported here.
    /// </summary>
    [DataField]
    public int DangerChance = 0;

    /// <summary>
    /// Per-roll chance (0-100) the extra reagent is drawn from the special pool when the
    /// danger roll fails. vg13 <c>var/goodchance = 50</c> (<c>reagent_dispenser.dm:390</c>);
    /// contraband sets 65 (<c>:524</c>).
    /// </summary>
    [DataField]
    public int GoodChance = 50;

    /// <summary>How many extra reagents to roll. vg13: <c>for(i=0; i&lt;4; i++)</c> (<c>reagent_dispenser.dm:497</c>).</summary>
    [DataField]
    public int ExtraReagentRolls = 4;

    /// <summary>Lower bound of each extra-reagent fill. vg13 <c>rand(125,175)</c> (<c>reagent_dispenser.dm:499-501</c>).</summary>
    [DataField]
    public int ExtraReagentMin = 125;

    /// <summary>Upper bound of each extra-reagent fill. vg13 <c>rand(125,175)</c> (<c>reagent_dispenser.dm:499-501</c>).</summary>
    [DataField]
    public int ExtraReagentMax = 175;

    /// <summary>
    /// Weighted first-name pool. vg13 <c>firstname</c> list
    /// (<c>reagent_dispenser.dm:393</c>); names re-themed to vg14-appropriate equivalents.
    /// </summary>
    [DataField]
    public Dictionary<string, float> FirstNames = new();

    /// <summary>
    /// Weighted second-name pool. vg13 <c>secondname</c> list (<c>reagent_dispenser.dm:394</c>).
    /// </summary>
    [DataField]
    public Dictionary<string, float> SecondNames = new();

    /// <summary>
    /// Weighted optional third-name suffix. vg13 <c>thirdname</c> list (<c>reagent_dispenser.dm:395</c>).
    /// The empty-string entry's high weight means most kegs get no suffix.
    /// </summary>
    [DataField]
    public Dictionary<string, float> ThirdNames = new();

    /// <summary>
    /// Default safe reagent pool. vg13 <c>safeingredients</c> (<c>reagent_dispenser.dm:399</c>).
    /// </summary>
    [DataField]
    public List<string> SafeIngredients = new();

    /// <summary>
    /// Default special reagent pool (empty until a variant bucket appends to it).
    /// vg13 <c>specialingredients = list()</c> (<c>reagent_dispenser.dm:400</c>).
    /// </summary>
    [DataField]
    public List<string> SpecialIngredients = new();

    /// <summary>
    /// Default dangerous reagent pool. vg13 <c>dangerousingredients</c> (<c>reagent_dispenser.dm:401</c>).
    /// </summary>
    [DataField]
    public List<string> DangerousIngredients = new();

    /// <summary>
    /// The variant buckets ported from vg13's <c>switch(rand(1,520))</c>
    /// (<c>reagent_dispenser.dm:403-489</c>). Each bucket may override the picked names
    /// and append to the special pool. Buckets are rolled by their <see cref="KegVariant.Weight"/>.
    /// </summary>
    [DataField]
    public List<KegVariant> Variants = new();

    // The randomized sprite pick + tinted "_colorbase" overlay (vg13 reagent_dispenser.dm:486-489)
    // is handled entirely by the RandomSprite component in YAML, not by this system.
}

/// <summary>
/// One of vg13's randomized-keg "buckets". A roll selects a variant by weight; the
/// variant may force first/second names and append special-pool reagents. Mirrors the
/// per-range arms of vg13 <c>switch(rand(1,520))</c> (<c>reagent_dispenser.dm:403-489</c>).
/// </summary>
[DataDefinition]
public sealed partial class KegVariant
{
    /// <summary>Relative weight for this variant (vg13 used contiguous integer ranges in a 1-520 roll).</summary>
    [DataField]
    public float Weight = 1f;

    /// <summary>If set, forces the first name to one weighted pick from this pool (overrides the base first-name roll).</summary>
    [DataField]
    public Dictionary<string, float> FirstNameOverrides = new();

    /// <summary>If set, forces the second name to one of these (uniform pick).</summary>
    [DataField]
    public List<string> SecondNameOverrides = new();

    /// <summary>
    /// If set, the first name may be drawn from this clown-name dataset (with a trailing "'s")
    /// instead of using <see cref="SecondNameOverrides"/>. Mirrors vg13's HONK bucket
    /// <c>if(prob(50)) selectedfirstname = "[pick(clown_names)]'s" else selectedsecondname = ...</c>
    /// (<c>reagent_dispenser.dm:410-414</c>); <c>clown_names</c> is the
    /// <c>config/names/clown.txt</c> pool, ported as the <c>NamesClown</c> dataset.
    /// </summary>
    [DataField]
    public ProtoId<LocalizedDatasetPrototype>? FirstNameFromDataset;

    /// <summary>
    /// Probability (0-1) the <see cref="FirstNameFromDataset"/> clown name is used; otherwise the
    /// variant falls back to <see cref="SecondNameOverrides"/>. vg13 HONK bucket <c>prob(50)</c>
    /// (<c>reagent_dispenser.dm:410</c>).
    /// </summary>
    [DataField]
    public float FirstNameFromDatasetChance = 0.5f;

    /// <summary>Reagents appended to the special pool for this variant.</summary>
    [DataField]
    public List<string> SpecialIngredients = new();

    /// <summary>If true, this variant replaces the good-chance with 100 (vg13 HONK bucket, <c>reagent_dispenser.dm:412</c>).</summary>
    [DataField]
    public bool ForceGoodChance;

    /// <summary>
    /// If set, replaces the safe pool entirely (vg13 hardcoded variants reassign
    /// <c>safeingredients</c>, e.g. vomit keg <c>reagent_dispenser.dm:436</c>).
    /// </summary>
    [DataField]
    public List<string>? SafeOverrides;

    /// <summary>
    /// If set, replaces the special pool entirely (vg13 hardcoded variants reassign
    /// <c>specialingredients</c>, e.g. Disco Elysium <c>reagent_dispenser.dm:467</c>).
    /// </summary>
    [DataField]
    public List<string>? SpecialOverrides;

    /// <summary>
    /// If set, replaces the dangerous pool entirely (vg13 hardcoded variants reassign
    /// <c>dangerousingredients</c>, e.g. Uncle Ian's <c>reagent_dispenser.dm:481</c>).
    /// </summary>
    [DataField]
    public List<string>? DangerousOverrides;

    /// <summary>
    /// If true, the keg gets no base-chem fill (vg13 <c>basechem = null</c>, e.g. ROID RAT meat keg
    /// <c>reagent_dispenser.dm:428</c>).
    /// </summary>
    [DataField]
    public bool NullBaseChem;

    /// <summary>
    /// If set, overrides the keg's base chem for this variant (vg13 vomit keg <c>basechem = VOMIT</c>,
    /// <c>reagent_dispenser.dm:435</c>).
    /// </summary>
    [DataField(customTypeSerializer: typeof(PrototypeIdSerializer<ReagentPrototype>))]
    public string? BaseChemOverride;

    /// <summary>
    /// Reagents added directly (not from a pool), keyed by reagent id with a unit amount.
    /// Mirrors vg13 variants calling <c>reagents.add_reagent(X, n)</c> directly
    /// (e.g. Uncle Ian's 250u mint essence <c>reagent_dispenser.dm:478</c>).
    /// </summary>
    [DataField]
    public Dictionary<string, int> GuaranteedReagents = new();

    /// <summary>
    /// Entity prototypes spawned next to the keg for this variant
    /// (vg13 Disco Elysium instruments <c>reagent_dispenser.dm:469-472</c>).
    /// </summary>
    [DataField]
    public List<string> SpawnEntities = new();
}
