using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Station.Systems;
using Content.Shared._vg.MassMedia;

namespace Content.Server._vg.MassMedia;

/// <summary>
/// Server-side feed-network layer porting vg13's channel-based "newscaster network"
/// (<c>/datum/feed_network</c>, <c>code/game/machinery/newscaster.dm:110-111</c>) on top
/// of upstream SS14's flat per-station news.
///
/// Upstream SS14 (<c>Content.Server.MassMedia.Systems.NewsSystem</c> +
/// <c>StationNewsComponent</c>) only keeps one flat list of articles per station with no
/// channel concept. This additive system adds the missing channel layer: a
/// <see cref="StationFeedNetworkComponent"/> holding named <see cref="FeedChannel"/>s,
/// seeded with the vg13 preset channels, plus create-channel / post-story / read APIs that
/// reproduce vg13's submit validation. It does not modify the upstream news system.
/// </summary>
public sealed partial class FeedNetworkSystem : SharedFeedNetworkSystem
{
    [Dependency] private StationSystem _station = default!;

    /// <summary>Text shown in place of censored content. vg13 swaps to a redacted string (<c>newscaster.dm:34-37</c>).</summary>
    public const string Redacted = "[REDACTED]";

    // Integration-test seam: the event bus is permanently locked after startup so tests cannot
    // subscribe directly. These counters let tests assert the events fire without bus subscription.
    internal int _storyPostedEventCount;
    internal int _wantedIssuedEventCount;

    /// <summary>
    /// Ensure the given station has a seeded feed network and return it. Mirrors vg13
    /// <c>setup_news()</c> seeding the global network with its preset channels
    /// (<c>code/modules/news/news.dm:31-32</c>), guarded by the <c>setup_news</c> flag
    /// (<c>news.dm:25-26,34</c>) so presets are seeded exactly once.
    /// </summary>
    public StationFeedNetworkComponent EnsureNetwork(EntityUid station)
    {
        var network = EnsureComp<StationFeedNetworkComponent>(station);

        if (!network.Seeded)
        {
            foreach (var preset in network.PresetChannels)
            {
                network.Channels.Add(new FeedChannel
                {
                    Name = preset.Name,
                    Author = preset.Author,
                    Locked = preset.Locked,
                    IsAdminChannel = preset.IsAdminChannel,
                    Messages = new List<FeedMessage>(),
                });
            }

            network.Seeded = true;
        }

        return network;
    }

    /// <summary>
    /// Resolve the feed network for whichever station owns <paramref name="uid"/> (e.g. a
    /// newscaster device), seeding it if needed. Matches how the upstream news system scopes
    /// articles to the owning station.
    /// </summary>
    public bool TryGetNetwork(EntityUid uid, [NotNullWhen(true)] out StationFeedNetworkComponent? network, out EntityUid station)
    {
        network = null;
        station = default;

        if (_station.GetOwningStation(uid) is not { } owningStation)
            return false;

        station = owningStation;
        network = EnsureNetwork(owningStation);
        return true;
    }

    /// <summary>
    /// Find a channel by name on the given network. vg13 looks channels up by
    /// <c>channel_name</c> when posting (<c>newscaster.dm:732-735</c>).
    /// </summary>
    public FeedChannel? GetChannel(StationFeedNetworkComponent network, string name)
    {
        return network.Channels.FirstOrDefault(c => c.Name == name);
    }

    /// <summary>
    /// Set or clear a channel's Nanotrasen D-Notice. A D-Noticed channel rejects new stories without
    /// deleting existing ones. vg13 <c>newscaster.dm:432-440</c>.
    /// </summary>
    public void SetDNotice(FeedChannel channel, bool dNotice)
    {
        channel.DNotice = dNotice;
    }

    /// <summary>Command-censor a story: back up and redact its headline + body. Idempotent. vg13 <c>newscaster.dm:33-37</c>.</summary>
    public void CensorMessage(FeedMessage message)
    {
        if (message.Censored)
            return;

        message.BackupHeadline = message.Headline;
        message.BackupBody = message.Body;
        message.Headline = Redacted;
        message.Body = Redacted;
        message.Censored = true;
    }

    /// <summary>Reverse <see cref="CensorMessage"/>, restoring the backed-up headline + body.</summary>
    public void UncensorMessage(FeedMessage message)
    {
        if (!message.Censored)
            return;

        message.Headline = message.BackupHeadline ?? message.Headline;
        message.Body = message.BackupBody ?? message.Body;
        message.BackupHeadline = null;
        message.BackupBody = null;
        message.Censored = false;
    }

    /// <summary>Command-censor a channel: back up and redact its author (Name kept as key). vg13 <c>newscaster.dm:50-52</c>.</summary>
    public void CensorChannel(FeedChannel channel)
    {
        if (channel.Censored)
            return;

        channel.BackupAuthor = channel.Author;
        channel.Author = Redacted;
        channel.Censored = true;
    }

    /// <summary>Reverse <see cref="CensorChannel"/>, restoring the backed-up author.</summary>
    public void UncensorChannel(FeedChannel channel)
    {
        if (!channel.Censored)
            return;

        channel.Author = channel.BackupAuthor ?? channel.Author;
        channel.BackupAuthor = null;
        channel.Censored = false;
    }

    /// <summary>
    /// Issue a station-wide wanted alert. vg13 <c>news_network.wanted_issue</c> (<c>newscaster.dm:112</c>);
    /// security-caster gating is applied by the UI layer (vg13 <c>securityCaster</c>, <c>newscaster.dm:154</c>).
    /// </summary>
    public WantedIssue IssueWanted(EntityUid station, string criminal, string description, string author, string? photoDescription)
    {
        var network = EnsureNetwork(station);
        network.Wanted = new WantedIssue
        {
            Active = true,
            Criminal = criminal.Trim(),
            Description = description.Trim(),
            Author = author,
            PhotoDescription = photoDescription,
        };

        var wev = new FeedWantedIssuedEvent(station, network.Wanted);
        RaiseLocalEvent(ref wev);
        _wantedIssuedEventCount++;

        return network.Wanted;
    }

    /// <summary>Deactivate the station's wanted alert, if any.</summary>
    public void ClearWanted(EntityUid station)
    {
        var network = EnsureNetwork(station);
        if (network.Wanted != null)
            network.Wanted.Active = false;
    }

    public CreateChannelResult CreateChannel(EntityUid station, string name, string author, bool locked, out FeedChannel? channel)
        => CreateChannel(station, name, author, locked, anonymous: false, out channel);

    /// <summary>
    /// Create a channel. Anonymous channels store their author as "Anonymous" and are exempt from
    /// the one-channel-per-author rule (vg13 <c>!c_anonymous</c>, <c>newscaster.dm:631,638</c>).
    /// </summary>
    public CreateChannelResult CreateChannel(EntityUid station, string name, string author, bool locked, bool anonymous, out FeedChannel? channel)
    {
        channel = null;
        var network = EnsureNetwork(station);

        name = name.Trim();
        if (string.IsNullOrEmpty(name))
            return CreateChannelResult.EmptyName;

        // vg13: duplicate channel-name check (newscaster.dm:626-629).
        if (network.Channels.Any(c => c.Name == name))
            return CreateChannelResult.DuplicateName;

        // vg13: one channel per author, EXCEPT anonymous creation (newscaster.dm:620-624,631).
        if (!anonymous && network.Channels.Any(c => c.Author == author))
            return CreateChannelResult.AuthorHasChannel;

        channel = new FeedChannel
        {
            Name = name,
            Author = anonymous ? "Anonymous" : author,
            Locked = locked,
            IsAdminChannel = false,
            Anonymous = anonymous,
            Messages = new List<FeedMessage>(),
        };

        network.Channels.Add(channel);
        return CreateChannelResult.Success;
    }

    public PostStoryResult PostStory(EntityUid station, string channelName, string author, string headline, string body, out FeedMessage? message)
        => PostStory(station, channelName, author, headline, body, anonymous: false, photoDescription: null, photoCaption: null, out message);

    /// <summary>
    /// Post a story. The locked-channel access check always uses the real <paramref name="author"/>;
    /// the stored display author is "Anonymous" only when posting anonymously to an anonymous channel
    /// (vg13 <c>newscaster.dm:744-747</c>). Optional photo text is copied onto the story.
    /// </summary>
    public PostStoryResult PostStory(EntityUid station, string channelName, string author, string headline, string body, bool anonymous, string? photoDescription, string? photoCaption, out FeedMessage? message)
    {
        message = null;
        var network = EnsureNetwork(station);

        body = body.Trim();
        if (string.IsNullOrEmpty(body))
            return PostStoryResult.EmptyBody;

        var channel = GetChannel(network, channelName);
        if (channel == null)
            return PostStoryResult.NoSuchChannel;

        // vg13 receiving-channel filter: a locked channel only accepts its own author's stories (newscaster.dm:651-653).
        if (channel.Locked && channel.Author != author)
            return PostStoryResult.ChannelLocked;

        if (channel.DNotice)
            return PostStoryResult.ChannelDNotice;

        var displayAuthor = anonymous && channel.Anonymous ? "Anonymous" : author;

        message = new FeedMessage
        {
            Author = displayAuthor,
            Headline = headline.Trim(),
            Body = body,
            PhotoDescription = photoDescription,
            PhotoCaption = photoCaption,
        };

        channel.Messages.Add(message);

        var ev = new FeedStoryPostedEvent(station, channel, message);
        RaiseLocalEvent(ref ev);
        _storyPostedEventCount++;

        return PostStoryResult.Success;
    }
}
