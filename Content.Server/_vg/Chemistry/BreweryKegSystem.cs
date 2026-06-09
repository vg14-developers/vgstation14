using System.Linq;
using Content.Shared._vg.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Dataset;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Random.Helpers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._vg.Chemistry;

/// <summary>
/// Rolls a randomized name, description and contents for a brewery beer keg on map init.
/// Faithful port of vg13
/// <c>/obj/structure/reagent_dispensers/brewerybeerkeg/proc/makerandomkeg</c>
/// (<c>code/modules/reagents/reagent_dispenser.dm:392</c>), called from its
/// <c>New()</c> (<c>:505</c>).
/// </summary>
public sealed partial class BreweryKegSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private MetaDataSystem _metaData = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BreweryKegComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<BreweryKegComponent> ent, ref MapInitEvent args)
    {
        var comp = ent.Comp;

        // Working copies so a rolled variant can override pools without mutating the prototype data.
        var safe = new List<string>(comp.SafeIngredients);
        var special = new List<string>(comp.SpecialIngredients);
        var dangerous = new List<string>(comp.DangerousIngredients);
        var goodChance = comp.GoodChance;
        var baseChem = comp.BaseChem;

        // vg13 picks a first + second name up front as a safeguard, then a bucket may override them.
        // reagent_dispenser.dm:397-398
        var firstName = comp.FirstNames.Count > 0 ? _random.Pick(comp.FirstNames) : string.Empty;
        var secondName = comp.SecondNames.Count > 0 ? _random.Pick(comp.SecondNames) : string.Empty;

        // vg13 switch(rand(1,520)): roll one weighted variant bucket. reagent_dispenser.dm:403
        KegVariant? rolled = null;
        if (comp.Variants.Count > 0)
        {
            var variant = PickVariant(comp.Variants);
            rolled = variant;

            if (variant.FirstNameOverrides.Count > 0)
                firstName = _random.Pick(variant.FirstNameOverrides);

            // vg13 HONK bucket: prob(50) draws the first name from the clown-name pool (+ "'s"),
            // otherwise it forces one of the second-name overrides. reagent_dispenser.dm:410-414
            if (variant.FirstNameFromDataset != null
                && _random.Prob(variant.FirstNameFromDatasetChance)
                && _proto.TryIndex(variant.FirstNameFromDataset.Value, out var clownNames))
            {
                firstName = $"{_random.Pick(clownNames)}'s";
            }
            else if (variant.SecondNameOverrides.Count > 0)
            {
                secondName = _random.Pick(variant.SecondNameOverrides);
            }

            if (variant.ForceGoodChance)
                goodChance = 100; // vg13 HONK bucket: goodchance = 100. reagent_dispenser.dm:412

            // Hardcoded variants reassign whole pools; normal buckets only append specials.
            if (variant.SafeOverrides != null)
                safe = new List<string>(variant.SafeOverrides);
            if (variant.SpecialOverrides != null)
                special = new List<string>(variant.SpecialOverrides);
            if (variant.DangerousOverrides != null)
                dangerous = new List<string>(variant.DangerousOverrides);
            if (variant.SpecialIngredients.Count > 0)
                special.AddRange(variant.SpecialIngredients);

            if (variant.NullBaseChem)
                baseChem = null; // reagent_dispenser.dm:428 (ROID RAT meat keg)
            else if (variant.BaseChemOverride != null)
                baseChem = variant.BaseChemOverride; // reagent_dispenser.dm:435 (vomit keg)
        }

        // Name: "[first] [second][third] beer keg". reagent_dispenser.dm:484
        var thirdName = comp.ThirdNames.Count > 0 ? _random.Pick(comp.ThirdNames) : string.Empty;
        var name = $"{firstName} {secondName}{thirdName} beer keg".Trim();
        while (name.Contains("  "))
            name = name.Replace("  ", " ");
        _metaData.SetEntityName(ent.Owner, name);

        // Description from a second weighted name pick + a "best before" year. reagent_dispenser.dm:485
        var brewer = $"{(comp.FirstNames.Count > 0 ? _random.Pick(comp.FirstNames) : string.Empty)} {(comp.SecondNames.Count > 0 ? _random.Pick(comp.SecondNames) : string.Empty)}".Trim();
        var bestBefore = _random.Next(2300, 2541); // vg13 rand(2300,2540). reagent_dispenser.dm:485
        _metaData.SetEntityDescription(ent.Owner,
            $"Guaranteed quality from {brewer} brewery, best before {bestBefore}.");

        _solution.EnsureSolution(ent.Owner, comp.Solution, out var solutionEnt);

        // Variant-guaranteed direct reagent adds (e.g. ROID RAT meat blood, Uncle Ian's mint essence).
        if (rolled != null)
        {
            foreach (var (reagent, amount) in rolled.GuaranteedReagents)
            {
                if (_proto.HasIndex<ReagentPrototype>(reagent))
                    _solution.TryAddReagent(solutionEnt, reagent, FixedPoint2.New(amount), out _);
                else
                    Log.Error($"Brewery keg {ToPrettyString(ent.Owner)} variant has unknown reagent '{reagent}'.");
            }

            // Variant entity spawns (e.g. Disco Elysium instruments). reagent_dispenser.dm:469-472
            foreach (var proto in rolled.SpawnEntities)
                SpawnNextToOrDrop(proto, ent.Owner);
        }

        // The randomized pool fill + base-chem only run when a base chem is set. reagent_dispenser.dm:496
        if (baseChem == null)
            return;

        // 4 rolls: dangerous (dangerchance), else special (goodchance), else safe. reagent_dispenser.dm:497-502
        for (var i = 0; i < comp.ExtraReagentRolls; i++)
        {
            List<string>? pool;
            if (_random.Prob(comp.DangerChance / 100f) && dangerous.Count > 0)
                pool = dangerous;
            else if (_random.Prob(goodChance / 100f) && special.Count > 0)
                pool = special;
            else
                pool = safe.Count > 0 ? safe : null;

            if (pool == null)
                continue;

            var reagent = _random.Pick(pool);
            if (!_proto.HasIndex<ReagentPrototype>(reagent))
            {
                Log.Error($"Brewery keg {ToPrettyString(ent.Owner)} rolled unknown reagent '{reagent}'.");
                continue;
            }

            var amount = _random.Next(comp.ExtraReagentMin, comp.ExtraReagentMax + 1);
            _solution.TryAddReagent(solutionEnt, reagent, FixedPoint2.New(amount), out _);
        }

        // Fill the remaining space with the base chem. reagent_dispenser.dm:503
        if (_proto.HasIndex<ReagentPrototype>(baseChem))
            _solution.TryAddReagent(solutionEnt, baseChem, FixedPoint2.New(comp.BaseChemAmount), out _);
        else
            Log.Error($"Brewery keg {ToPrettyString(ent.Owner)} has unknown base chem '{baseChem}'.");
    }

    /// <summary>Weighted pick over the variant buckets (vg13's contiguous-range switch).</summary>
    private KegVariant PickVariant(List<KegVariant> variants)
    {
        var total = variants.Sum(v => v.Weight);
        var roll = _random.NextFloat() * total;
        foreach (var variant in variants)
        {
            roll -= variant.Weight;
            if (roll <= 0f)
                return variant;
        }

        return variants[^1];
    }
}
