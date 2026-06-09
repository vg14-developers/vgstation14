using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Random;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Regression guard: the player-choosable species roster
/// is curated to match the /vg/station13 set. Upstream species kept in the
/// codebase (Dwarf, Reptilian, Vulpkanin, Arachnid, Moth, SlimePerson) must
/// remain gated out of character creation via RoundStart=false.
/// </summary>
[TestFixture]
[TestOf(typeof(SpeciesPrototype))]
public sealed class PlayableSpeciesRosterTest : GameTest
{
    private const string DefaultRandomSpeciesPoolId = "SpeciesWeights";

    private static readonly HashSet<string> ExpectedRoundStartSpecies = new()
    {
        "Human",
        "Vox",
        "Diona",
        "Insectoid",
        "Grey",
        "Plasmaman",
        "Mushroom",
    };

    [Test]
    public async Task RoundStartSpeciesMatchesCuratedRoster()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var actual = Server.ProtoMan
                .EnumeratePrototypes<SpeciesPrototype>()
                .Where(s => s.RoundStart)
                .Select(s => s.ID)
                .ToHashSet();

            Assert.That(actual, Is.EquivalentTo(ExpectedRoundStartSpecies),
                "Round-start species roster has drifted from the curated /vg/ set. " +
                "If you are adding a species, update ExpectedRoundStartSpecies and " +
                "review docs/vg/divergence-policy.md. If a previously-gated upstream " +
                "species (Dwarf/Reptilian/Vulpkanin/Arachnid/Moth/SlimePerson) is back " +
                "in the list, an upstream sync likely re-enabled it.");
        });
    }

    [Test]
    public async Task RandomSpeciesPoolStaysWithinRoundStartRoster()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var pool = Server.ProtoMan.Index<WeightedRandomSpeciesPrototype>(DefaultRandomSpeciesPoolId);
            var roundStart = Server.ProtoMan
                .EnumeratePrototypes<SpeciesPrototype>()
                .Where(s => s.RoundStart)
                .Select(s => s.ID)
                .ToHashSet();

            var leaked = pool.Weights.Keys.Where(id => !roundStart.Contains(id)).ToList();

            Assert.That(leaked, Is.Empty,
                $"WeightedRandomSpecies '{DefaultRandomSpeciesPoolId}' contains entries " +
                $"that are not RoundStart species: {string.Join(", ", leaked)}. " +
                "A random-species pick would resolve to a gated species and be silently " +
                "bounced to the default by HumanoidCharacterProfile.EnsureValid.");
        });
    }
}
