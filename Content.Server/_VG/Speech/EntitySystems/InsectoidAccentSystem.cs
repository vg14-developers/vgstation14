using System.Text.RegularExpressions;
using Content.Server._VG.Speech.Components;
using Content.Shared.Speech;

namespace Content.Server._VG.Speech.EntitySystems;

// Ports vg13's /datum/speech_filter/insectoid (code/modules/dna/genes/speech.dm):
//   addReplacement("s", "z", 1)
//   addReplacement("S", "Z", 1)
public sealed class InsectoidAccentSystem : EntitySystem
{
    private static readonly Regex RegexLowerS = new("s");
    private static readonly Regex RegexUpperS = new("S");

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<InsectoidAccentComponent, AccentGetEvent>(OnAccent);
    }

    private void OnAccent(EntityUid uid, InsectoidAccentComponent component, AccentGetEvent args)
    {
        var message = args.Message;

        message = RegexLowerS.Replace(message, "z");
        message = RegexUpperS.Replace(message, "Z");

        args.Message = message;
    }
}
