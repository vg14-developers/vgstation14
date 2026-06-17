namespace Content.Shared._vg.MassMedia;

/// <summary>
/// Shared base for the additive <c>_vg</c> feed-network layer that ports vg13's
/// channel-based newscaster network on top of upstream SS14's flat per-station news.
/// Holds the validation outcomes for creating channels and posting stories so they
/// can be asserted from tests and surfaced in UI without duplicating the rules.
/// </summary>
public abstract class SharedFeedNetworkSystem : EntitySystem
{
    /// <summary>
    /// Result of attempting to create a feed channel. Mirrors the rejection branch of vg13
    /// <c>submit_new_channel</c> (<c>code/game/machinery/newscaster.dm:631-632</c>): a channel
    /// is rejected when its name is empty, the name is already in use, or the author already
    /// owns a channel.
    /// </summary>
    public enum CreateChannelResult : byte
    {
        Success,

        /// <summary>Channel name was empty/whitespace. vg13 <c>channel_name == ""</c> (<c>newscaster.dm:631</c>).</summary>
        EmptyName,

        /// <summary>A channel with this name already exists. vg13 duplicate-name check (<c>newscaster.dm:625-629,631</c>).</summary>
        DuplicateName,

        /// <summary>The author already owns a channel. vg13 one-channel-per-author check (<c>newscaster.dm:620-624,631</c>).</summary>
        AuthorHasChannel,
    }

    /// <summary>
    /// Result of attempting to post a story. Mirrors the rejection branch of vg13
    /// <c>submit_new_message</c> (<c>code/game/machinery/newscaster.dm:728</c>): a story is
    /// rejected when the body is empty or the target channel does not exist / cannot receive.
    /// </summary>
    public enum PostStoryResult : byte
    {
        Success,

        /// <summary>Story body was empty/whitespace. vg13 <c>msg == ""</c> (<c>newscaster.dm:728</c>).</summary>
        EmptyBody,

        /// <summary>No channel with the requested name exists. vg13 looks up the channel by name (<c>newscaster.dm:732-735</c>).</summary>
        NoSuchChannel,

        /// <summary>
        /// The channel is locked to public feeds and the poster is not its author. vg13 only
        /// offers a channel for posting when <c>!locked || author == poster</c>
        /// (<c>newscaster.dm:651-653</c>).
        /// </summary>
        ChannelLocked,

        /// <summary>
        /// The channel is under a Nanotrasen D-Notice and rejects all new stories. vg13
        /// D-Notice path (<c>newscaster.dm:432-440</c>).
        /// </summary>
        ChannelDNotice,
    }
}
