using Robust.Shared.Prototypes;

namespace Content.Server._vg.MassMedia;

/// <summary>A newscaster machine/console: the player-facing surface over the station feed network.
/// vg13 /obj/machinery/newscaster (newscaster.dm:131); security variant (newscaster.dm:188).</summary>
[RegisterComponent]
public sealed partial class NewscasterComponent : Component
{
    /// <summary>Security caster: may issue wanted alerts. vg13 securityCaster (newscaster.dm:154).</summary>
    [DataField]
    public bool SecurityUnit;

    /// <summary>Per-unit number for flavor/identification. vg13 unit numbering (newscaster.dm:200-258).</summary>
    [DataField]
    public int UnitNumber;

    /// <summary>When the new-story alert visual/light turns off; null = not alerting. vg13 alert_delay=500 ds (newscaster.dm:159).</summary>
    [DataField]
    public TimeSpan? AlertUntil;

    /// <summary>Remaining liquid-paper budget for printing. vg13 paper_remaining=15 (newscaster.dm:157).</summary>
    [DataField]
    public int PaperRemaining = 15;

    /// <summary>Entity spawned by the print-newspaper action. Indirection lets tests point at a bare prototype.</summary>
    [DataField]
    public EntProtoId NewspaperPrototype = "Newspaper";
}
