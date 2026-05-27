#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Traits;

namespace Content.IntegrationTests.Tests._VG;

/// <summary>
/// Issue #84: enforce the trait-economy invariants that keep overpowered positive
/// traits (Shadestep, psychic actions, innate tools, etc.) off the character
/// creation screen. The invariants are structural - they protect against an
/// exploitable "trade a disability for a roundstart ability" loop without naming
/// individual upstream prototypes.
///
/// Two families of guard live here:
///
/// 1. Point-economy invariants (NoTraitGrantsPoints, PositiveCostTraitsAreCapped,
///    EveryTraitHasACategory, ExpectedNegativeAndQuirkTraitsRemain) — close the
///    arithmetic shape of the disability-trading exploit.
///
/// 2. Default-deny allowlists (TraitComponentsAreOnAllowlist,
///    TraitSpecialsAreOnAllowlist, TraitGearIsOnAllowlist) — close the payload
///    side-channel where a Cost: 0 trait could still ship a Shadestep component,
///    an arbitrary implant via Specials, or a weapon via TraitGear. When upstream
///    adds a flavor disability with a new component, these tests force a
///    deliberate allowlist update during PR review.
/// </summary>
[TestFixture]
[TestOf(typeof(TraitPrototype))]
public sealed class PositiveTraitsBlockedTest : GameTest
{
    /// <summary>
    /// Component registration names permitted as a trait payload. Sourced from the
    /// current Resources/Prototypes/Traits YAML and audited as flavor / debuff only.
    /// Adding a new entry here is a deliberate act and should be reviewed against
    /// the issue #84 policy (no innate wizard/antag abilities).
    /// </summary>
    private static readonly HashSet<string> AllowedTraitComponents = new()
    {
        // Disabilities (disabilities.yml).
        "PermanentBlindness",
        "Narcolepsy",
        "Unrevivable",
        "BlackAndWhiteOverlay",
        "Muted",
        "Paracusia",
        "ImpairedMobility",

        // Quirks (quirks.yml).
        "Pacified",
        "LightweightDrunk",
        "Snoring",

        // Speech traits (speech.yml).
        "Accentless",
        "SouthernAccent",
        "GermanAccent",
        "FrenchAccent",
        "SpanishAccent",
        "ReplacementAccent",
        "StutteringAccent",
        "FrontalLisp",
    };

    /// <summary>
    /// JobSpecial subtypes permitted in a trait's Specials list. Currently only
    /// ApplyStatusEffectSpecial is in use (PainNumbness, Hemophilia). Adding
    /// AddComponentSpecial or AddImplantSpecial here would re-open the payload
    /// side-channel; review carefully.
    /// </summary>
    private static readonly HashSet<string> AllowedSpecialTypes = new()
    {
        "ApplyStatusEffectSpecial",
    };

    /// <summary>
    /// Entity prototype IDs permitted as TraitGear. Today these are flavor items
    /// (cane, glasses) — never weapons, tools, or implants. A new entry should
    /// be a non-mechanical cosmetic.
    /// </summary>
    private static readonly HashSet<string> AllowedTraitGear = new()
    {
        "WhiteCane",
        "ClothingEyesGlasses",
        "OffsetCane",
    };

    /// <summary>
    /// No trait may have negative cost. A negative-cost trait grants points the
    /// player can spend on positive-cost traits in the same category, opening the
    /// disability-trading exploit.
    /// </summary>
    [Test]
    public async Task NoTraitGrantsPointsByNegativeCost()
    {
        await Server.WaitAssertion(() =>
        {
            var offenders = SProtoMan.EnumeratePrototypes<TraitPrototype>()
                .Where(t => t.Cost < 0)
                .Select(t => $"{t.ID} (cost {t.Cost})")
                .ToList();

            Assert.That(offenders, Is.Empty,
                "Negative-cost traits would let players bank points to spend on positive innate "
                + "abilities, breaking the trait economy. Offenders: " + string.Join(", ", offenders));
        });
    }

    /// <summary>
    /// Every positive-cost trait must live in a category with a finite
    /// MaxTraitPoints cap. An uncapped or category-less positive trait can be
    /// taken freely, which is exactly the exploit shape the issue prohibits.
    /// </summary>
    [Test]
    public async Task PositiveCostTraitsAreCapped()
    {
        await Server.WaitAssertion(() =>
        {
            var offenders = new List<string>();

            foreach (var trait in SProtoMan.EnumeratePrototypes<TraitPrototype>())
            {
                if (trait.Cost <= 0)
                    continue;

                if (trait.Category == null)
                {
                    offenders.Add($"{trait.ID} (cost {trait.Cost}, no category)");
                    continue;
                }

                if (!SProtoMan.TryIndex(trait.Category, out var category))
                {
                    offenders.Add($"{trait.ID} (cost {trait.Cost}, unknown category {trait.Category})");
                    continue;
                }

                if (category.MaxTraitPoints is not { } cap || cap < 0)
                    offenders.Add($"{trait.ID} (cost {trait.Cost}, category {category.ID} has no cap)");
            }

            Assert.That(offenders, Is.Empty,
                "Positive-cost traits must sit in a category with maxTraitPoints set. Offenders: "
                + string.Join(", ", offenders));
        });
    }

    /// <summary>
    /// Regression guard: the negative/disability traits and minor neutral quirks
    /// listed in the issue's acceptance criteria must remain selectable. If an
    /// upstream merge removes one of these, this test fails and the maintainer
    /// can decide whether to re-add it or update the expected list.
    /// </summary>
    [Test]
    public async Task ExpectedNegativeAndQuirkTraitsRemain()
    {
        var expected = new[]
        {
            "Blindness",
            "PoorVision",
            "Narcolepsy",
            "Unrevivable",
            "Monochromacy",
            "Muted",
            "Paracusia",
            "PainNumbness",
            "Hemophilia",
            "ImpairedMobility",
            "Pacifist",
            "LightweightDrunk",
            "Snoring",
        };

        await Server.WaitAssertion(() =>
        {
            var missing = expected
                .Where(id => !SProtoMan.HasIndex<TraitPrototype>(id))
                .ToList();

            Assert.That(missing, Is.Empty,
                "Expected disability/quirk traits are missing: " + string.Join(", ", missing));
        });
    }

    /// <summary>
    /// Every defined trait must have a category. Uncategorized traits bypass the
    /// per-category point cap because GetValidTraits accepts them unconditionally.
    /// </summary>
    [Test]
    public async Task EveryTraitHasACategory()
    {
        await Server.WaitAssertion(() =>
        {
            var uncategorized = SProtoMan.EnumeratePrototypes<TraitPrototype>()
                .Where(t => t.Category == null)
                .Select(t => t.ID)
                .ToList();

            Assert.That(uncategorized, Is.Empty,
                "Uncategorized traits bypass the trait-point cap. Offenders: "
                + string.Join(", ", uncategorized));
        });
    }

    /// <summary>
    /// Default-deny on the trait Components payload. The point-economy invariants
    /// only police Cost; a Cost: 0 trait can still ship a Shadestep / psionic /
    /// innate-tool component for free. This allowlist forces any new trait
    /// component to be reviewed as either flavor (add it here) or overpowered
    /// (block at the source).
    /// </summary>
    [Test]
    public async Task TraitComponentsAreOnAllowlist()
    {
        await Server.WaitAssertion(() =>
        {
            var offenders = new List<string>();

            foreach (var trait in SProtoMan.EnumeratePrototypes<TraitPrototype>())
            {
                foreach (var componentName in trait.Components.Keys)
                {
                    if (!AllowedTraitComponents.Contains(componentName))
                        offenders.Add($"{trait.ID} -> {componentName}");
                }
            }

            Assert.That(offenders, Is.Empty,
                "Traits granted components that are not on the trait-payload allowlist. "
                + "Either add the component to AllowedTraitComponents (flavor / debuff only) "
                + "or block the trait at the source. Offenders: " + string.Join(", ", offenders));
        });
    }

    /// <summary>
    /// Default-deny on the trait Specials payload. JobSpecial subtypes can apply
    /// implants, add arbitrary components, or grant equipment — a far broader
    /// side-channel than the deprecated Components field. Today only
    /// ApplyStatusEffectSpecial is in use.
    /// </summary>
    [Test]
    public async Task TraitSpecialsAreOnAllowlist()
    {
        await Server.WaitAssertion(() =>
        {
            var offenders = new List<string>();

            foreach (var trait in SProtoMan.EnumeratePrototypes<TraitPrototype>())
            {
                foreach (var special in trait.Specials)
                {
                    var typeName = special.GetType().Name;
                    if (!AllowedSpecialTypes.Contains(typeName))
                        offenders.Add($"{trait.ID} -> {typeName}");
                }
            }

            Assert.That(offenders, Is.Empty,
                "Traits used JobSpecial subtypes not on the trait-payload allowlist. "
                + "AddComponentSpecial / AddImplantSpecial can grant arbitrary "
                + "wizard/antag abilities. Offenders: " + string.Join(", ", offenders));
        });
    }

    /// <summary>
    /// Default-deny on the trait TraitGear payload. TraitGear is spawned and
    /// placed in the player's hands at roundstart — an unaudited EntProtoId here
    /// could equip a roundstart weapon (e.g. WeaponEnergySword) under the guise
    /// of a disability gear item.
    /// </summary>
    [Test]
    public async Task TraitGearIsOnAllowlist()
    {
        await Server.WaitAssertion(() =>
        {
            var offenders = new List<string>();

            foreach (var trait in SProtoMan.EnumeratePrototypes<TraitPrototype>())
            {
                if (trait.TraitGear == null)
                    continue;

                var gearId = trait.TraitGear.Value.Id;
                if (!AllowedTraitGear.Contains(gearId))
                    offenders.Add($"{trait.ID} -> {gearId}");
            }

            Assert.That(offenders, Is.Empty,
                "Traits referenced TraitGear entity prototypes not on the allowlist. "
                + "TraitGear must be a flavor cosmetic, not a weapon, tool, or implant. "
                + "Offenders: " + string.Join(", ", offenders));
        });
    }
}
