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

    /// <summary>
    /// Nanotrasen D-Notice: when set the channel rejects all further stories without deleting
    /// existing ones. vg13 <c>NEWSCASTER_D_NOTICE</c> path (<c>newscaster.dm:432-440</c>).
    /// </summary>
    [DataField]
    public bool DNotice;

    /// <summary>
    /// True while the channel itself is command-censored. vg13 <c>/datum/feed_channel/censored</c>
    /// (<c>newscaster.dm:50</c>). The channel <see cref="Name"/> is the network key and is kept
    /// stable; only the displayed <see cref="Author"/> is redacted (reversible via the backup).
    /// </summary>
    [DataField]
    public bool Censored;

    /// <summary>Original author saved while the channel is censored. vg13 <c>backup_author</c> (<c>newscaster.dm:51-52</c>).</summary>
    [DataField]
    public string? BackupAuthor;

    /// <summary>
    /// Anonymous channel: author is shown as "Anonymous" and the one-channel-per-author rule is
    /// skipped on creation. vg13 <c>anonymous</c> flag + <c>c_anonymous</c> (<c>newscaster.dm:56,631</c>).
    /// </summary>
    [DataField]
    public bool Anonymous;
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

    /// <summary>
    /// True while this story is command-censored. vg13 <c>/datum/feed_message/censored</c>
    /// (<c>newscaster.dm:33</c>); the headline/body are swapped for "[REDACTED]" and the
    /// originals kept in the backup fields so it is reversible (<c>newscaster.dm:34-37</c>).
    /// </summary>
    [DataField]
    public bool Censored;

    /// <summary>Original headline saved while censored. vg13 <c>backup_*</c> (<c>newscaster.dm:34-37</c>).</summary>
    [DataField]
    public string? BackupHeadline;

    /// <summary>Original body saved while censored. vg13 <c>backup_*</c> (<c>newscaster.dm:34-37</c>).</summary>
    [DataField]
    public string? BackupBody;

    /// <summary>
    /// Self-contained copy of an attached photo's description text. vg13 stories carry an
    /// <c>img</c> (<c>newscaster.dm:42-46</c>); SS14 photos are text-based
    /// (<c>PhotographComponent.Description</c>), so we copy the markup here. Null = no photo.
    /// </summary>
    [DataField]
    public string? PhotoDescription;

    /// <summary>Identity caption of the attached photo (vg13 <c>img_info</c>, <c>newscaster.dm:44</c>).</summary>
    [DataField]
    public string? PhotoCaption;
}
