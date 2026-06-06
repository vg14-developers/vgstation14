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
    /// Create a new channel on the station's network, reproducing vg13's
    /// <c>submit_new_channel</c> validation (<c>code/game/machinery/newscaster.dm:616-643</c>):
    /// reject empty names, duplicate channel names, and authors who already own a channel; on
    /// success append a new channel to <c>network_channels</c> (<c>newscaster.dm:636-642</c>).
    /// </summary>
    /// <param name="station">The station whose feed network receives the channel.</param>
    /// <param name="name">Requested channel name.</param>
    /// <param name="author">Verified author (the scanned user in vg13).</param>
    /// <param name="locked">If true the channel refuses public feeds. vg13 <c>c_locked</c> (<c>newscaster.dm:639</c>).</param>
    /// <param name="channel">The created channel on success.</param>
    public CreateChannelResult CreateChannel(EntityUid station, string name, string author, bool locked, out FeedChannel? channel)
    {
        channel = null;
        var network = EnsureNetwork(station);

        name = name.Trim();
        if (string.IsNullOrEmpty(name))
            return CreateChannelResult.EmptyName;

        // vg13: duplicate channel-name check (newscaster.dm:626-629).
        if (network.Channels.Any(c => c.Name == name))
            return CreateChannelResult.DuplicateName;

        // vg13: one channel per author (newscaster.dm:620-624,631).
        if (network.Channels.Any(c => c.Author == author))
            return CreateChannelResult.AuthorHasChannel;

        channel = new FeedChannel
        {
            Name = name,
            Author = author,
            Locked = locked,
            IsAdminChannel = false,
            Messages = new List<FeedMessage>(),
        };

        network.Channels.Add(channel);
        return CreateChannelResult.Success;
    }

    /// <summary>
    /// Post a story to a named channel, reproducing vg13's <c>submit_new_message</c>
    /// validation (<c>code/game/machinery/newscaster.dm:725-757</c>): reject empty bodies and
    /// missing channels, honour the locked/public receiving filter
    /// (<c>newscaster.dm:651-653</c>), then append the message to that channel's story list
    /// (<c>newscaster.dm:757</c>).
    /// </summary>
    /// <param name="station">The station whose feed network holds the channel.</param>
    /// <param name="channelName">Target channel name.</param>
    /// <param name="author">Story author (the scanned user in vg13).</param>
    /// <param name="headline">Story headline. vg13 <c>hdln</c> (<c>newscaster.dm:751</c>).</param>
    /// <param name="body">Story body. vg13 <c>msg</c> (<c>newscaster.dm:752</c>).</param>
    /// <param name="message">The posted message on success.</param>
    public PostStoryResult PostStory(EntityUid station, string channelName, string author, string headline, string body, out FeedMessage? message)
    {
        message = null;
        var network = EnsureNetwork(station);

        body = body.Trim();
        if (string.IsNullOrEmpty(body))
            return PostStoryResult.EmptyBody;

        var channel = GetChannel(network, channelName);
        if (channel == null)
            return PostStoryResult.NoSuchChannel;

        // vg13 receiving-channel filter: a locked channel only accepts its own author's
        // stories (newscaster.dm:651-653).
        if (channel.Locked && channel.Author != author)
            return PostStoryResult.ChannelLocked;

        message = new FeedMessage
        {
            Author = author,
            Headline = headline.Trim(),
            Body = body,
        };

        channel.Messages.Add(message);
        return PostStoryResult.Success;
    }
}
