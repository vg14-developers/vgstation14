using Content.Shared.Body;
using Robust.Shared.Prototypes;

namespace Content.Shared._vg.Body;

/// <summary>
/// vg13 parity for /mob/living/carbon/human/frankenstein
/// (code/modules/mob/living/carbon/human/human.dm:107): on map init each external
/// organ is independently re-rolled to a random donor species, producing a
/// patchwork amalgamation instead of a single-species body.
///
/// The randomization mutates the entity's <see cref="InitialBodyComponent"/> organ
/// map *before* <see cref="InitialBodySystem"/> spawns it, so the normal appearance
/// pipeline (skin colour, markings, sex) still applies to every swapped limb. See
/// <c>Content.Server._vg.Body.FrankensteinSystem</c>.
/// </summary>
[RegisterComponent]
public sealed partial class FrankensteinComponent : Component
{
    /// <summary>
    /// Donor species to draw limbs from. These are humanoid *appearance* prototypes
    /// (e.g. AppearanceReptilian); each one's <see cref="InitialBodyComponent"/> map
    /// supplies the organ entity used for a given category. Each external organ
    /// independently picks one donor at random.
    /// </summary>
    [DataField]
    public List<EntProtoId> SpeciesPool = new();

    /// <summary>
    /// External organ categories that get an independently-random donor species.
    /// Internal organs (brain, heart, lungs, ...) are left as the base body's, matching
    /// vg13 which only randomizes <c>external</c> organs.
    /// </summary>
    [DataField]
    public List<ProtoId<OrganCategoryPrototype>> Categories = new()
    {
        "Torso", "Head", "ArmLeft", "ArmRight", "HandLeft", "HandRight",
        "LegLeft", "LegRight", "FootLeft", "FootRight",
    };
}
