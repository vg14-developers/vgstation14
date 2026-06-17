using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._vg.MassMedia;
using Content.Shared._vg.MassMedia;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the additive <c>_vg</c> feed-network layer, which ports vg13's
/// channel-based newscaster network (<c>/datum/feed_network</c>,
/// <c>code/game/machinery/newscaster.dm:110-111</c>) on top of upstream SS14's flat
/// per-station news.
///
/// Covers the shipped slice: preset-channel seeding (vg13 <c>setup_news</c>,
/// <c>code/modules/news/news.dm:31-32</c>), channel creation with vg13's
/// <c>submit_new_channel</c> validation (<c>newscaster.dm:616-643</c>), and story posting with
/// vg13's <c>submit_new_message</c> validation + locked-channel receiving filter
/// (<c>newscaster.dm:725-757,651-653</c>).
/// </summary>
[TestFixture]
[TestOf(typeof(FeedNetworkSystem))]
public sealed class FeedNetworkTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly FeedNetworkSystem _feed = default!;

    /// <summary>
    /// A freshly ensured network seeds exactly the two vg13 preset channels, both locked admin
    /// channels. vg13 <c>setup_news()</c> (<c>news.dm:31-32</c>) + preset defs
    /// (<c>newscaster.dm:119-129</c>).
    /// </summary>
    [Test]
    public async Task EnsureNetworkSeedsPresetChannels()
    {
        EntityUid station = default;

        await Server.WaitAssertion(() =>
        {
            station = SEntMan.Spawn();
            var network = _feed.EnsureNetwork(station);

            Assert.That(network.Seeded, Is.True, "Network should be marked seeded after ensure.");
            Assert.That(network.Channels, Has.Count.EqualTo(2), "Two preset channels should be seeded.");

            var tauCeti = network.Channels.FirstOrDefault(c => c.Name == "Tau Ceti Daily");
            Assert.That(tauCeti, Is.Not.Null, "Tau Ceti Daily preset should be present.");
            Assert.That(tauCeti!.Author, Is.EqualTo("CentComm Minister of Information"));
            Assert.That(tauCeti.Locked, Is.True, "Preset channels are locked (newscaster.dm:120).");
            Assert.That(tauCeti.IsAdminChannel, Is.True, "Preset channels are admin channels (newscaster.dm:120).");

            var gibson = network.Channels.FirstOrDefault(c => c.Name == "The Gibson Gazette");
            Assert.That(gibson, Is.Not.Null, "The Gibson Gazette preset should be present.");
            Assert.That(gibson!.Author, Is.EqualTo("Editor Mike Hammers"));

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>Ensuring a network twice does not duplicate the preset channels (vg13 <c>setup_news</c> guard, <c>news.dm:25-26,34</c>).</summary>
    [Test]
    public async Task EnsureNetworkIsIdempotent()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            _feed.EnsureNetwork(station);
            var network = _feed.EnsureNetwork(station);

            Assert.That(network.Channels, Has.Count.EqualTo(2), "Re-ensuring must not re-seed presets.");

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>A new channel is appended to the network on success (vg13 <c>newscaster.dm:636-642</c>).</summary>
    [Test]
    public async Task CreateChannelSucceeds()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();

            var result = _feed.CreateChannel(station, "Engineering Times", "Alice", locked: false, out var channel);

            Assert.That(result, Is.EqualTo(SharedFeedNetworkSystem.CreateChannelResult.Success));
            Assert.That(channel, Is.Not.Null);
            Assert.That(channel!.Name, Is.EqualTo("Engineering Times"));
            Assert.That(channel.Author, Is.EqualTo("Alice"));
            Assert.That(channel.Locked, Is.False);

            var network = _feed.EnsureNetwork(station);
            Assert.That(_feed.GetChannel(network, "Engineering Times"), Is.SameAs(channel),
                "Created channel should be retrievable from the network by name.");

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>An empty channel name is rejected (vg13 <c>channel_name == ""</c>, <c>newscaster.dm:631</c>).</summary>
    [Test]
    public async Task CreateChannelRejectsEmptyName()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();

            var result = _feed.CreateChannel(station, "   ", "Alice", locked: false, out var channel);

            Assert.That(result, Is.EqualTo(SharedFeedNetworkSystem.CreateChannelResult.EmptyName));
            Assert.That(channel, Is.Null);

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>A duplicate channel name is rejected (vg13 duplicate-name check, <c>newscaster.dm:626-629,631</c>).</summary>
    [Test]
    public async Task CreateChannelRejectsDuplicateName()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            _feed.CreateChannel(station, "Daily Bugle", "Alice", locked: false, out _);

            var result = _feed.CreateChannel(station, "Daily Bugle", "Bob", locked: false, out var channel);

            Assert.That(result, Is.EqualTo(SharedFeedNetworkSystem.CreateChannelResult.DuplicateName));
            Assert.That(channel, Is.Null);

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>An author who already owns a channel cannot create a second (vg13 one-channel-per-author, <c>newscaster.dm:620-624,631</c>).</summary>
    [Test]
    public async Task CreateChannelRejectsAuthorWithExistingChannel()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            _feed.CreateChannel(station, "First Channel", "Alice", locked: false, out _);

            var result = _feed.CreateChannel(station, "Second Channel", "Alice", locked: false, out var channel);

            Assert.That(result, Is.EqualTo(SharedFeedNetworkSystem.CreateChannelResult.AuthorHasChannel));
            Assert.That(channel, Is.Null);

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>A story is appended to its channel on success (vg13 <c>newscaster.dm:751-757</c>).</summary>
    [Test]
    public async Task PostStorySucceeds()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            _feed.CreateChannel(station, "Open Channel", "Alice", locked: false, out _);

            var result = _feed.PostStory(station, "Open Channel", "Bob", "Big News", "Something happened.", out var message);

            Assert.That(result, Is.EqualTo(SharedFeedNetworkSystem.PostStoryResult.Success));
            Assert.That(message, Is.Not.Null);
            Assert.That(message!.Author, Is.EqualTo("Bob"));
            Assert.That(message.Headline, Is.EqualTo("Big News"));
            Assert.That(message.Body, Is.EqualTo("Something happened."));

            var network = _feed.EnsureNetwork(station);
            var channel = _feed.GetChannel(network, "Open Channel");
            Assert.That(channel!.Messages, Has.Count.EqualTo(1), "Story should be appended to the channel.");
            Assert.That(channel.Messages[0], Is.SameAs(message));

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>An empty story body is rejected (vg13 <c>msg == ""</c>, <c>newscaster.dm:728</c>).</summary>
    [Test]
    public async Task PostStoryRejectsEmptyBody()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            _feed.CreateChannel(station, "Open Channel", "Alice", locked: false, out _);

            var result = _feed.PostStory(station, "Open Channel", "Bob", "Headline only", "   ", out var message);

            Assert.That(result, Is.EqualTo(SharedFeedNetworkSystem.PostStoryResult.EmptyBody));
            Assert.That(message, Is.Null);

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>Posting to a non-existent channel is rejected (vg13 looks up the channel by name, <c>newscaster.dm:732-735</c>).</summary>
    [Test]
    public async Task PostStoryRejectsMissingChannel()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();

            var result = _feed.PostStory(station, "Ghost Channel", "Bob", "H", "B", out var message);

            Assert.That(result, Is.EqualTo(SharedFeedNetworkSystem.PostStoryResult.NoSuchChannel));
            Assert.That(message, Is.Null);

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>
    /// A locked channel only accepts stories from its own author; a non-author is rejected, while
    /// the author succeeds. vg13 receiving filter <c>!locked || author == poster</c>
    /// (<c>newscaster.dm:651-653</c>).
    /// </summary>
    [Test]
    public async Task PostStoryHonoursLockedChannelFilter()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            _feed.CreateChannel(station, "Private Channel", "Alice", locked: true, out _);

            var rejected = _feed.PostStory(station, "Private Channel", "Bob", "H", "B", out var bobMsg);
            Assert.That(rejected, Is.EqualTo(SharedFeedNetworkSystem.PostStoryResult.ChannelLocked),
                "A non-author must not post to a locked channel.");
            Assert.That(bobMsg, Is.Null);

            var accepted = _feed.PostStory(station, "Private Channel", "Alice", "H", "B", out var aliceMsg);
            Assert.That(accepted, Is.EqualTo(SharedFeedNetworkSystem.PostStoryResult.Success),
                "The channel author may post to their own locked channel.");
            Assert.That(aliceMsg, Is.Not.Null);

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>An anonymous channel stores its author as "Anonymous" (vg13 <c>newscaster.dm:638</c>).</summary>
    [Test]
    public async Task CreateAnonymousChannelHidesAuthor()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            var result = _feed.CreateChannel(station, "Whispers", "Alice", locked: false, anonymous: true, out var channel);

            Assert.That(result, Is.EqualTo(SharedFeedNetworkSystem.CreateChannelResult.Success));
            Assert.That(channel!.Anonymous, Is.True);
            Assert.That(channel.Author, Is.EqualTo("Anonymous"));

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>Anonymous creation is exempt from the one-channel-per-author rule (vg13 <c>!c_anonymous</c>, <c>newscaster.dm:631</c>).</summary>
    [Test]
    public async Task AnonymousCreationExemptFromOneChannelRule()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            _feed.CreateChannel(station, "Alice's Channel", "Alice", locked: false, out _);

            var result = _feed.CreateChannel(station, "Alice's Secret", "Alice", locked: false, anonymous: true, out var channel);

            Assert.That(result, Is.EqualTo(SharedFeedNetworkSystem.CreateChannelResult.Success),
                "Anonymous creation must bypass the one-channel-per-author check.");
            Assert.That(channel!.Author, Is.EqualTo("Anonymous"));

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>Anonymous posting to an anonymous channel hides the poster (vg13 <c>newscaster.dm:744-747</c>).</summary>
    [Test]
    public async Task AnonymousPostHidesAuthorOnAnonymousChannel()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            _feed.CreateChannel(station, "Anon Board", "Alice", locked: false, anonymous: true, out _);

            var result = _feed.PostStory(station, "Anon Board", "Bob", "H", "Body", anonymous: true,
                photoDescription: null, photoCaption: null, out var message);

            Assert.That(result, Is.EqualTo(SharedFeedNetworkSystem.PostStoryResult.Success));
            Assert.That(message!.Author, Is.EqualTo("Anonymous"));

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>Anonymous posting is ignored on a non-anonymous channel (real author kept).</summary>
    [Test]
    public async Task AnonymousPostIgnoredOnNormalChannel()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            _feed.CreateChannel(station, "Public Board", "Alice", locked: false, out _);

            var result = _feed.PostStory(station, "Public Board", "Bob", "H", "Body", anonymous: true,
                photoDescription: null, photoCaption: null, out var message);

            Assert.That(result, Is.EqualTo(SharedFeedNetworkSystem.PostStoryResult.Success));
            Assert.That(message, Is.Not.Null);
            Assert.That(message!.Author, Is.EqualTo("Bob"), "A normal channel does not permit anonymous posting.");

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>A posted story carries the copied photo description + caption (vg13 attached <c>img</c>, <c>newscaster.dm:42-46</c>).</summary>
    [Test]
    public async Task PostStoryCarriesPhoto()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            _feed.CreateChannel(station, "Photo Channel", "Alice", locked: false, out _);

            _feed.PostStory(station, "Photo Channel", "Alice", "Look", "See attached.", anonymous: false,
                photoDescription: "A picture of the singularity.", photoCaption: "the singularity", out var message);

            Assert.That(message!.PhotoDescription, Is.EqualTo("A picture of the singularity."));
            Assert.That(message.PhotoCaption, Is.EqualTo("the singularity"));

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>A D-Noticed channel rejects new stories but keeps existing ones (vg13 <c>newscaster.dm:432-440</c>).</summary>
    [Test]
    public async Task DNoticeRejectsNewStoriesKeepsExisting()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            _feed.CreateChannel(station, "Daily", "Alice", locked: false, out var channel);
            _feed.PostStory(station, "Daily", "Alice", "First", "Before the notice.", out _);

            _feed.SetDNotice(channel!, true);
            var blocked = _feed.PostStory(station, "Daily", "Alice", "Second", "After the notice.", out var blockedMsg);

            Assert.That(blocked, Is.EqualTo(SharedFeedNetworkSystem.PostStoryResult.ChannelDNotice));
            Assert.That(blockedMsg, Is.Null);
            Assert.That(channel!.Messages, Has.Count.EqualTo(1), "Existing stories must be kept.");

            _feed.SetDNotice(channel, false);
            var allowed = _feed.PostStory(station, "Daily", "Alice", "Third", "Notice lifted.", out _);
            Assert.That(allowed, Is.EqualTo(SharedFeedNetworkSystem.PostStoryResult.Success));

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>Censoring a story redacts headline+body reversibly (vg13 <c>newscaster.dm:33-37</c>).</summary>
    [Test]
    public async Task CensorMessageRedactsAndRestores()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            _feed.CreateChannel(station, "Daily", "Alice", locked: false, out _);
            _feed.PostStory(station, "Daily", "Alice", "Scandal", "The real story.", out var message);

            _feed.CensorMessage(message!);
            Assert.That(message!.Censored, Is.True);
            Assert.That(message.Headline, Is.EqualTo("[REDACTED]"));
            Assert.That(message.Body, Is.EqualTo("[REDACTED]"));

            _feed.UncensorMessage(message);
            Assert.That(message.Censored, Is.False);
            Assert.That(message.Headline, Is.EqualTo("Scandal"));
            Assert.That(message.Body, Is.EqualTo("The real story."));

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>Censoring a channel redacts its author reversibly, keeping Name as the stable key (vg13 <c>newscaster.dm:50-52</c>).</summary>
    [Test]
    public async Task CensorChannelRedactsAuthorAndRestores()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();
            _feed.CreateChannel(station, "Daily", "Alice", locked: false, out var channel);

            _feed.CensorChannel(channel!);
            Assert.That(channel!.Censored, Is.True);
            Assert.That(channel.Author, Is.EqualTo("[REDACTED]"));
            Assert.That(channel.Name, Is.EqualTo("Daily"), "Channel name stays the stable network key.");

            _feed.UncensorChannel(channel);
            Assert.That(channel.Censored, Is.False);
            Assert.That(channel.Author, Is.EqualTo("Alice"));

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>Issuing and clearing a wanted alert sets/deactivates the network's wanted issue (vg13 <c>wanted_issue</c>, <c>newscaster.dm:112</c>).</summary>
    [Test]
    public async Task IssueAndClearWanted()
    {
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn();

            var issue = _feed.IssueWanted(station, "John Doe", "Wanted for grand theft.", "Officer Bob", photoDescription: "A mugshot of John Doe.");
            Assert.That(issue.Active, Is.True);

            var network = _feed.EnsureNetwork(station);
            Assert.That(network.Wanted, Is.Not.Null);
            Assert.That(network.Wanted!.Criminal, Is.EqualTo("John Doe"));
            Assert.That(network.Wanted.Author, Is.EqualTo("Officer Bob"));
            Assert.That(network.Wanted!.Description, Is.EqualTo("Wanted for grand theft."));
            Assert.That(network.Wanted!.PhotoDescription, Is.EqualTo("A mugshot of John Doe."));

            _feed.ClearWanted(station);
            Assert.That(network.Wanted!.Active, Is.False, "Clearing deactivates the issue.");

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>Posting a story raises <see cref="FeedStoryPostedEvent"/> so casters can flash the alert visual.
    /// vg13 newsAlert (newscaster.dm:751-757).
    /// Note: the event bus is permanently locked after startup, so we verify via FeedNetworkSystem._storyPostedEventCount
    /// rather than subscribing at test time.</summary>
    [Test]
    public async Task PostStoryRaisesFeedStoryPostedEvent()
    {
        await Server.WaitAssertion(() =>
        {
            var before = _feed._storyPostedEventCount;

            var station = SEntMan.Spawn();
            _feed.CreateChannel(station, "Open", "Alice", locked: false, out _);
            _feed.PostStory(station, "Open", "Alice", "H", "B", out _);

            Assert.That(_feed._storyPostedEventCount, Is.EqualTo(before + 1),
                "PostStory must raise FeedStoryPostedEvent once per successful post.");

            SEntMan.DeleteEntity(station);
        });
    }

    /// <summary>Issuing a wanted alert raises <see cref="FeedWantedIssuedEvent"/> so security casters flash the wanted visual.
    /// vg13 wanted-issue alert (newscaster.dm:751-757).
    /// Note: the event bus is permanently locked after startup, so we verify via FeedNetworkSystem._wantedIssuedEventCount
    /// rather than subscribing at test time.</summary>
    [Test]
    public async Task IssueWantedRaisesFeedWantedIssuedEvent()
    {
        await Server.WaitAssertion(() =>
        {
            var before = _feed._wantedIssuedEventCount;

            var station = SEntMan.Spawn();
            _feed.IssueWanted(station, "Jane Doe", "Theft.", "Officer Bob", photoDescription: null);

            Assert.That(_feed._wantedIssuedEventCount, Is.EqualTo(before + 1),
                "IssueWanted must raise FeedWantedIssuedEvent once per call.");

            SEntMan.DeleteEntity(station);
        });
    }
}
