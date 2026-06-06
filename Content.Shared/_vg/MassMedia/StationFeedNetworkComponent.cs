namespace Content.Shared._vg.MassMedia;

/// <summary>
/// Station-scoped feed network: the set of news feed channels available at every
/// newscaster on the station. Mirrors vg13's global <c>/datum/feed_network</c> and its
/// <c>network_channels</c> list (<c>code/game/machinery/newscaster.dm:110-111</c>).
///
/// vg13 keeps a single world-global feed network; this port scopes the network to the
/// owning station (the same scoping upstream <c>StationNewsComponent</c> uses), so
/// multi-station rounds get independent feeds. The network is ensured on the station
/// when a feed device first maps in, and seeded with the vg13 preset channels.
/// </summary>
[RegisterComponent]
public sealed partial class StationFeedNetworkComponent : Component
{
    /// <summary>
    /// All channels on this station's feed network. vg13
    /// <c>var/list/datum/feed_channel/network_channels</c> (<c>newscaster.dm:111</c>).
    /// </summary>
    [DataField]
    public List<FeedChannel> Channels = new();

    /// <summary>
    /// Set once the preset channels have been seeded, so re-ensuring the network on a
    /// second device does not duplicate them. vg13 guards this with the
    /// <c>setup_news</c> flag (<c>code/modules/news/news.dm:25-26,34</c>).
    /// </summary>
    [DataField]
    public bool Seeded;

    /// <summary>
    /// Preset channels seeded into a fresh network. vg13 seeds "Tau Ceti Daily" and
    /// "The Gibson Gazette" in <c>setup_news()</c> (<c>news.dm:31-32</c>), both defined as
    /// locked admin presets (<c>newscaster.dm:119-129</c>).
    /// </summary>
    [DataField]
    public List<FeedChannel> PresetChannels = new()
    {
        // vg13 /datum/feed_channel/preset/tauceti (newscaster.dm:122-124)
        new FeedChannel
        {
            Name = "Tau Ceti Daily",
            Author = "CentComm Minister of Information",
            Locked = true,
            IsAdminChannel = true,
        },
        // vg13 /datum/feed_channel/preset/gibsongazette (newscaster.dm:126-128)
        new FeedChannel
        {
            Name = "The Gibson Gazette",
            Author = "Editor Mike Hammers",
            Locked = true,
            IsAdminChannel = true,
        },
    };
}
