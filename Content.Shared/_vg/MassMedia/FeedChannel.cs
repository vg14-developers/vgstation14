using Robust.Shared.Serialization;

namespace Content.Shared._vg.MassMedia;

/// <summary>
/// A single news feed channel on the station-wide feed network. Mirrors vg13
/// <c>/datum/feed_channel</c> (<c>code/game/machinery/newscaster.dm:48</c>): a named
/// channel owns an author, an ordered list of stories, and a public/locked flag.
///
/// Upstream SS14 has only a single flat per-station article list
/// (<c>StationNewsComponent</c>); it has no concept of feed channels at all. This is
/// the genuine parity gap vs vg13's channel-based "newscaster network", ported here
/// additively as a parallel feed-network layer.
/// </summary>
[Serializable, NetSerializable, DataDefinition]
public sealed partial class FeedChannel
{
    /// <summary>Display name of the channel. vg13 <c>channel_name</c> (<c>newscaster.dm:49</c>).</summary>
    [DataField]
    public string Name = "";

    /// <summary>Channel author / owner. vg13 <c>author</c> (<c>newscaster.dm:53</c>).</summary>
    [DataField]
    public string Author = "";

    /// <summary>
    /// Stories published to this channel, oldest first. vg13
    /// <c>var/list/datum/feed_message/messages</c> (<c>newscaster.dm:51</c>).
    /// </summary>
    [DataField]
    public List<FeedMessage> Messages = new();

    /// <summary>
    /// When true the channel rejects stories from anyone but its author. vg13
    /// <c>locked</c> ("Will Accept Public Feeds" toggle, <c>newscaster.dm:52</c>); the
    /// receiving-channel filter at <c>newscaster.dm:651-653</c> only offers a channel
    /// for posting when <c>!locked || author == poster</c>.
    /// </summary>
    [DataField]
    public bool Locked;

    /// <summary>
    /// Admin/preset channel flag. vg13 <c>is_admin_channel</c> (<c>newscaster.dm:55</c>);
    /// preset network channels are seeded with this set (<c>newscaster.dm:120</c>).
    /// </summary>
    [DataField]
    public bool IsAdminChannel;
}

/// <summary>
/// A single story posted to a <see cref="FeedChannel"/>. Mirrors vg13
/// <c>/datum/feed_message</c> (<c>code/game/machinery/newscaster.dm:28</c>).
///
/// The vg13 datum also carries censorship backup fields, an attached photo
/// (<c>img</c>/<c>img_pda</c>) and an admin-message flag; those ride on the
/// censorship, photo-attachment and auto-news-cycle capabilities, which are
/// surfaced as scope candidates rather than shipped here.
/// </summary>
[Serializable, NetSerializable, DataDefinition]
public sealed partial class FeedMessage
{
    /// <summary>Story author. vg13 <c>author</c> (<c>newscaster.dm:29</c>).</summary>
    [DataField]
    public string Author = "";

    /// <summary>Story headline. vg13 <c>headline</c> (<c>newscaster.dm:30</c>).</summary>
    [DataField]
    public string Headline = "";

    /// <summary>Story body. vg13 <c>body</c> (<c>newscaster.dm:31</c>).</summary>
    [DataField]
    public string Body = "";
}
