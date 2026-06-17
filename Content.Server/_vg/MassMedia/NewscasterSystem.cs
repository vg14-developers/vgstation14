using System.Linq;
using Content.Server.Station.Systems;
using Content.Shared._vg.MassMedia;
using Content.Shared.Access.Systems;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Photography;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Timing;

namespace Content.Server._vg.MassMedia;

/// <summary>
/// Server-side system bridging the newscaster BUI to the station feed-network.
/// Ports vg13 newscaster screen model (newscaster.dm:5-26) and capability-gating
/// (newscaster.dm:148-161).
/// </summary>
public sealed partial class NewscasterSystem : EntitySystem
{
    [Dependency] private FeedNetworkSystem _feed = default!;
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private IdentitySystem _identity = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedPointLightSystem _light = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private ISerializationManager _serialization = default!;

    public override void Initialize()
    {
        base.Initialize();
        Subs.BuiEvents<NewscasterComponent>(NewscasterUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnUiOpened);
            subs.Event<NewscasterCreateChannelMessage>(OnCreateChannel);
            subs.Event<NewscasterPostStoryMessage>(OnPostStory);
            subs.Event<NewscasterCensorMessageMessage>(OnCensorMessage);
            subs.Event<NewscasterCensorChannelMessage>(OnCensorChannel);
            subs.Event<NewscasterDNoticeMessage>(OnDNotice);
            subs.Event<NewscasterWantedMessage>(OnWanted);
            subs.Event<NewscasterClearWantedMessage>(OnClearWanted);
            subs.Event<NewscasterPrintNewspaperMessage>(OnPrintNewspaper);
        });

        SubscribeLocalEvent<FeedStoryPostedEvent>(OnStoryPosted);
        SubscribeLocalEvent<FeedWantedIssuedEvent>(OnWantedIssued);
    }

    // ── Alert handlers ───────────────────────────────────────────────────────

    private void OnStoryPosted(ref FeedStoryPostedEvent ev)
    {
        var query = EntityQueryEnumerator<NewscasterComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (_station.GetOwningStation(uid) != ev.Station)
                continue;

            comp.AlertUntil = _timing.CurTime + TimeSpan.FromSeconds(50);
            _appearance.SetData(uid, NewscasterVisuals.State, NewscasterVisualState.Alert);
            _light.SetEnabled(uid, true);
        }
    }

    private void OnWantedIssued(ref FeedWantedIssuedEvent ev)
    {
        var query = EntityQueryEnumerator<NewscasterComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.SecurityUnit)
                continue;
            if (_station.GetOwningStation(uid) != ev.Station)
                continue;

            comp.AlertUntil = _timing.CurTime + TimeSpan.FromSeconds(50);
            _appearance.SetData(uid, NewscasterVisuals.State, NewscasterVisualState.Wanted);
            _light.SetEnabled(uid, true);
        }
    }

    /// <summary>Reset casters whose alert has timed out back to Normal. vg13 alert_delay=500 ds (newscaster.dm:159).</summary>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<NewscasterComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.AlertUntil is not { } until || until > now)
                continue;

            comp.AlertUntil = null;
            _appearance.SetData(uid, NewscasterVisuals.State, NewscasterVisualState.Normal);
            _light.SetEnabled(uid, false);
        }
    }

    private void OnUiOpened(Entity<NewscasterComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent, args.Actor);
    }

    // ── BUI message handlers ─────────────────────────────────────────────────

    private void OnCreateChannel(Entity<NewscasterComponent> ent, ref NewscasterCreateChannelMessage msg)
    {
        TryCreateChannelFrom(ent, msg.Actor, msg.Name, msg.Locked, msg.Anonymous);
        UpdateUi(ent, msg.Actor);
    }

    private void OnPostStory(Entity<NewscasterComponent> ent, ref NewscasterPostStoryMessage msg)
    {
        var (photoDesc, photoCaption) = msg.AttachPhoto ? GetHeldPhotoText(msg.Actor) : (null, null);
        var author = _identity.GetIdentityShortInfo(msg.Actor, ent.Owner) ?? Name(msg.Actor);
        _feed.PostStory(ent.Owner, msg.ChannelName, author, msg.Headline, msg.Body,
            msg.Anonymous, photoDesc, photoCaption, out _);
        UpdateUi(ent, msg.Actor);
    }

    private void OnCensorMessage(Entity<NewscasterComponent> ent, ref NewscasterCensorMessageMessage msg)
    {
        TryCensorMessageFrom(ent, msg.Actor, msg.ChannelName, msg.MessageIndex);
        UpdateUi(ent, msg.Actor);
    }

    private void OnCensorChannel(Entity<NewscasterComponent> ent, ref NewscasterCensorChannelMessage msg)
    {
        TryCensorChannelFrom(ent, msg.Actor, msg.ChannelName, msg.Censor);
        UpdateUi(ent, msg.Actor);
    }

    private void OnDNotice(Entity<NewscasterComponent> ent, ref NewscasterDNoticeMessage msg)
    {
        TrySetDNoticeFrom(ent, msg.Actor, msg.ChannelName, msg.DNotice);
        UpdateUi(ent, msg.Actor);
    }

    private void OnWanted(Entity<NewscasterComponent> ent, ref NewscasterWantedMessage msg)
    {
        var photoDesc = msg.AttachPhoto ? GetHeldPhotoText(msg.Actor).Description : null;
        var author = _identity.GetIdentityShortInfo(msg.Actor, ent.Owner) ?? Name(msg.Actor);
        TryIssueWantedFrom(ent, msg.Actor, msg.Criminal, msg.Description, photoDesc, author);
        UpdateUi(ent, msg.Actor);
    }

    private void OnClearWanted(Entity<NewscasterComponent> ent, ref NewscasterClearWantedMessage msg)
    {
        TryClearWantedFrom(ent, msg.Actor);
        UpdateUi(ent, msg.Actor);
    }

    private void OnPrintNewspaper(Entity<NewscasterComponent> ent, ref NewscasterPrintNewspaperMessage msg)
    {
        TryPrintNewspaperFrom(ent, msg.Actor);
        UpdateUi(ent, msg.Actor);
    }

    // ── Public seams (testable without a real BUI round-trip) ────────────────

    /// <summary>Create a channel from the machine. Open to any user. vg13 submit_new_channel (newscaster.dm:616-643).</summary>
    public bool TryCreateChannelFrom(Entity<NewscasterComponent> ent, EntityUid user, string name, bool locked, bool anonymous)
    {
        var author = _identity.GetIdentityShortInfo(user, ent.Owner) ?? Name(user);
        var result = _feed.CreateChannel(ent.Owner, name, author, locked, anonymous, out _);
        return result == SharedFeedNetworkSystem.CreateChannelResult.Success;
    }

    /// <summary>Censor/uncensor a channel from the machine, gated on Command access. vg13 command censorship (newscaster.dm:50-52).</summary>
    public bool TryCensorChannelFrom(Entity<NewscasterComponent> ent, EntityUid user, string channelName, bool censor)
    {
        if (!UserHasAccess(user, "Command"))
            return false;
        if (!_feed.TryGetNetwork(ent.Owner, out var network, out _))
            return false;
        if (_feed.GetChannel(network, channelName) is not { } channel)
            return false;

        if (censor)
            _feed.CensorChannel(channel);
        else
            _feed.UncensorChannel(channel);

        return true;
    }

    /// <summary>Toggle censor on a specific message, gated on Command access. vg13 newscaster.dm:33-37.</summary>
    public bool TryCensorMessageFrom(Entity<NewscasterComponent> ent, EntityUid user, string channelName, int messageIndex)
    {
        if (!UserHasAccess(user, "Command"))
            return false;
        if (!_feed.TryGetNetwork(ent.Owner, out var network, out _))
            return false;
        if (_feed.GetChannel(network, channelName) is not { } channel)
            return false;
        if (messageIndex < 0 || messageIndex >= channel.Messages.Count)
            return false;

        var message = channel.Messages[messageIndex];
        if (message.Censored)
            _feed.UncensorMessage(message);
        else
            _feed.CensorMessage(message);

        return true;
    }

    /// <summary>Set/clear a D-Notice on a channel, gated on Command access. vg13 newscaster.dm:432-440.</summary>
    public bool TrySetDNoticeFrom(Entity<NewscasterComponent> ent, EntityUid user, string channelName, bool dNotice)
    {
        if (!UserHasAccess(user, "Command"))
            return false;
        if (!_feed.TryGetNetwork(ent.Owner, out var network, out _))
            return false;
        if (_feed.GetChannel(network, channelName) is not { } channel)
            return false;

        _feed.SetDNotice(channel, dNotice);
        return true;
    }

    /// <summary>Issue a wanted alert from the machine, gated on SecurityUnit + Security access. vg13 securityCaster (newscaster.dm:154).</summary>
    public bool TryIssueWantedFrom(Entity<NewscasterComponent> ent, EntityUid user, string criminal, string description, string? photoDescription, string? author = null)
    {
        if (!ent.Comp.SecurityUnit || !UserHasAccess(user, "Security"))
            return false;
        if (!_feed.TryGetNetwork(ent.Owner, out _, out var station))
            return false;

        author ??= _identity.GetIdentityShortInfo(user, ent.Owner) ?? Name(user);
        _feed.IssueWanted(station, criminal, description, author, photoDescription);
        return true;
    }

    /// <summary>Clear the active wanted alert from the machine, gated on SecurityUnit + Security access.</summary>
    public bool TryClearWantedFrom(Entity<NewscasterComponent> ent, EntityUid user)
    {
        if (!ent.Comp.SecurityUnit || !UserHasAccess(user, "Security"))
            return false;
        if (!_feed.TryGetNetwork(ent.Owner, out _, out var station))
            return false;

        _feed.ClearWanted(station);
        return true;
    }

    /// <summary>Print a newspaper holding a deep-copied snapshot of the non-censored feed + active wanted. Returns false (no spawn, no decrement) when out of paper. vg13 print_paper.</summary>
    public bool TryPrintNewspaperFrom(Entity<NewscasterComponent> ent, EntityUid actor)
    {
        if (ent.Comp.PaperRemaining <= 0)
            return false;

        var channels = new List<FeedChannel>();
        WantedIssue? wanted = null;
        if (_feed.TryGetNetwork(ent.Owner, out var network, out _) && network is not null)
        {
            foreach (var channel in network.Channels)
            {
                if (channel.Censored)
                    continue;
                channels.Add(_serialization.CreateCopy(channel, notNullableOverride: true));
            }
            if (network.Wanted is { Active: true } w)
                wanted = _serialization.CreateCopy(w, notNullableOverride: true);
        }

        var paper = SpawnNextToOrDrop(ent.Comp.NewspaperPrototype, ent.Owner);
        var paperComp = EnsureComp<NewspaperComponent>(paper);
        paperComp.Channels = channels;
        paperComp.Wanted = wanted;

        ent.Comp.PaperRemaining--;
        return true;
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>
    /// If the actor's active hand holds a photograph, return its description markup + caption text;
    /// otherwise return (null, null).
    /// </summary>
    private (string? Description, string? Caption) GetHeldPhotoText(EntityUid actor)
    {
        if (!_hands.TryGetActiveItem(actor, out var heldItem))
            return (null, null);

        if (!TryComp<PhotographComponent>(heldItem, out var photo))
            return (null, null);

        var desc = photo.Description?.ToMarkup();
        var caption = photo.NameText;
        return (desc, caption);
    }

    /// <summary>Re-push state for the acting user to all open viewers of this caster.</summary>
    public void UpdateUi(Entity<NewscasterComponent> ent, EntityUid actor)
    {
        if (!_ui.HasUi(ent.Owner, NewscasterUiKey.Key))
            return;
        _ui.SetUiState(ent.Owner, NewscasterUiKey.Key, BuildState(ent, actor));
    }

    /// <summary>Build the BUI state: the station's channels plus the opening user's capabilities.</summary>
    public NewscasterBoundUserInterfaceState BuildState(Entity<NewscasterComponent> ent, EntityUid user)
    {
        StationFeedNetworkComponent? network = null;
        var channels = _feed.TryGetNetwork(ent.Owner, out network, out _)
            ? network!.Channels.ToArray()
            : System.Array.Empty<FeedChannel>();

        var canCensor = UserHasAccess(user, "Command");
        var canDNotice = canCensor;
        var canWanted = ent.Comp.SecurityUnit && UserHasAccess(user, "Security");

        return new NewscasterBoundUserInterfaceState(channels, canCensor, canDNotice, canWanted,
            ent.Comp.SecurityUnit, ent.Comp.PaperRemaining,
            network?.Wanted is { Active: true } ? network.Wanted : null);
    }

    /// <summary>
    /// Whether the user carries the given access level (e.g. via ID card).
    /// Uses <see cref="AccessReaderSystem.FindAccessTags"/> which returns
    /// <see cref="ICollection{ProtoId{AccessLevelPrototype}}"/>; <see cref="ProtoId{T}"/>
    /// has an implicit conversion from string so equality comparison is straightforward.
    /// vg13 access gating (newscaster.dm:148-161).
    /// </summary>
    public bool UserHasAccess(EntityUid user, string accessLevel)
    {
        return _access.FindAccessTags(user).Any(t => t.Id == accessLevel);
    }
}
