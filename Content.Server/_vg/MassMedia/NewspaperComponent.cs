using Content.Shared._vg.MassMedia;

namespace Content.Server._vg.MassMedia;

/// <summary>A printed newspaper's frozen, read-only snapshot of the station feed at print time. Additive `_vg`; vg13 /obj/item/weapon/newspaper news_content + important_message.</summary>
[RegisterComponent]
public sealed partial class NewspaperComponent : Component
{
    /// <summary>Deep-copied non-censored channels captured when printed.</summary>
    [ViewVariables]
    public List<FeedChannel> Channels = new();

    /// <summary>Deep-copied active wanted issue at print time, if any.</summary>
    [ViewVariables]
    public WantedIssue? Wanted;
}
