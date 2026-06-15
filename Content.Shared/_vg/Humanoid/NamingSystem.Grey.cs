using Content.Shared.Dataset;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Random.Helpers;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared.Humanoid;

/// <summary>
/// vg13 parity: the Grey species generates its round-start name probabilistically
/// rather than from a fixed first/last template
/// (<c>/datum/species/grey/makeName</c>,
/// code/modules/mob/living/carbon/species.dm:626, sha 8f05182).
///
/// vg13 logic, reproduced exactly:
/// <code>
/// if(prob(90))                 // alien-sounding name
///     switch(rand(0,1))        // 50/50
///         if(0) return first              // no surname
///         if(1) return first + " " + last // with surname
/// else                         // 10% humanized name
///     return first_h + " " + last_h       // always carries a surname
/// </code>
///
/// The alien first/last pools are the species' regular
/// <see cref="SpeciesPrototype.MaleFirstNames"/> /
/// <see cref="SpeciesPrototype.FemaleFirstNames"/> /
/// <see cref="SpeciesPrototype.LastNames"/> datasets; the humanized pools are the
/// fork-only datasets below (config/names/grey_first_male(h).txt etc.).
/// </summary>
public sealed partial class NamingSystem
{
    // Humanized name pools — the 10% branch of /datum/species/grey/makeName.
    private static readonly ProtoId<LocalizedDatasetPrototype> GreyMaleFirstHumanized = "NamesGreyFirstMaleHumanized";
    private static readonly ProtoId<LocalizedDatasetPrototype> GreyFemaleFirstHumanized = "NamesGreyFirstFemaleHumanized";
    private static readonly ProtoId<LocalizedDatasetPrototype> GreyLastHumanized = "NamesGreyLastHumanized";

    /// <summary>
    /// Builds a Grey name following vg13's 90/10 alien-vs-humanized split with an
    /// optional surname on the alien branch. Mirrors
    /// <c>/datum/species/grey/makeName</c> (species.dm:626).
    /// </summary>
    public string GetGreyName(SpeciesPrototype speciesProto, Gender? gender = null)
    {
        // prob(90): the more alien-sounding name.
        if (_random.Prob(0.9f))
        {
            // rand(0,1): 50/50 surname / no surname.
            if (_random.Prob(0.5f))
            {
                // No surname — just the (alien) first name.
                return Loc.GetString("namepreset-first",
                    ("first", GetFirstName(speciesProto, gender)));
            }

            // With surname — alien first + alien last.
            return Loc.GetString("namepreset-firstlast",
                ("first", GetFirstName(speciesProto, gender)),
                ("last", GetLastName(speciesProto)));
        }

        // else (10%): the humanized name — always first + last from the humanized pools.
        return Loc.GetString("namepreset-firstlast",
            ("first", GetGreyHumanizedFirstName(gender)),
            ("last", _random.Pick(_prototypeManager.Index(GreyLastHumanized))));
    }

    private string GetGreyHumanizedFirstName(Gender? gender = null)
    {
        switch (gender)
        {
            case Gender.Male:
                return _random.Pick(_prototypeManager.Index(GreyMaleFirstHumanized));
            case Gender.Female:
                return _random.Pick(_prototypeManager.Index(GreyFemaleFirstHumanized));
            default:
                // No concrete gender (round-start greys always supply one); fall back
                // to the upstream GetFirstName convention of a 50/50 pool split.
                return _random.Prob(0.5f)
                    ? _random.Pick(_prototypeManager.Index(GreyMaleFirstHumanized))
                    : _random.Pick(_prototypeManager.Index(GreyFemaleFirstHumanized));
        }
    }
}
