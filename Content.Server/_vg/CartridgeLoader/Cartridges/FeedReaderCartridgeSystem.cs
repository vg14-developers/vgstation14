using System.Linq;
using Content.Server._vg.MassMedia;
using Content.Server.CartridgeLoader;
using Content.Shared.CartridgeLoader;
using Content.Shared._vg.CartridgeLoader.Cartridges;
using Content.Shared._vg.MassMedia;

namespace Content.Server._vg.CartridgeLoader.Cartridges;

/// <summary>Server logic for the read-only feed-reader PDA cartridge (browse + new-story notify).</summary>
public sealed partial class FeedReaderCartridgeSystem : EntitySystem
{
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private FeedNetworkSystem _feed = default!;

    // Test seam: the event bus is locked after engine startup, so tests assert on this counter
    // rather than subscribing to FeedStoryPostedEvent at test time (same pattern as FeedNetworkSystem._storyPostedEventCount).
    internal int NotificationsSent;

    public override void Initialize()
    {
        base.Initialize();

        // Handler signatures match upstream NewsSystem reader subscriptions (Entity<T>, ref TEvent).
        SubscribeLocalEvent<FeedReaderCartridgeComponent, CartridgeUiReadyEvent>(OnUiReady);
        SubscribeLocalEvent<FeedReaderCartridgeComponent, CartridgeActivatedEvent>(OnActivated);
        SubscribeLocalEvent<FeedReaderCartridgeComponent, CartridgeMessageEvent>(OnUiMessage);
        SubscribeLocalEvent<FeedStoryPostedEvent>(OnStoryPosted);
    }

    private void OnUiReady(Entity<FeedReaderCartridgeComponent> ent, ref CartridgeUiReadyEvent args)
        => UpdateUi(ent, args.Loader);

    private void OnActivated(Entity<FeedReaderCartridgeComponent> ent, ref CartridgeActivatedEvent args)
        => UpdateUi(ent, args.Loader);

    private void OnUiMessage(Entity<FeedReaderCartridgeComponent> ent, ref CartridgeMessageEvent args)
    {
        if (args is not FeedReaderCartridgeMessageEvent msg)
            return;
        if (Comp<CartridgeComponent>(ent).LoaderUid is not { } loaderUid)
            return;

        switch (msg.Action)
        {
            case FeedReaderCartridgeUiAction.SelectChannel:
                ent.Comp.SelectedChannel = msg.ChannelIndex;
                break;
            case FeedReaderCartridgeUiAction.NotificationSwitch:
                ent.Comp.NotificationOn = !ent.Comp.NotificationOn;
                break;
        }

        UpdateUi(ent, loaderUid);
    }

    /// <summary>Build the read-only BUI state from the cartridge's owning-station feed network. Public for tests.</summary>
    public BoundUserInterfaceState BuildState(Entity<FeedReaderCartridgeComponent> ent)
    {
        if (!_feed.TryGetNetwork(ent, out var network, out _) || network is null)
            return new FeedReaderCartridgeEmptyBoundUserInterfaceState(ent.Comp.NotificationOn);

        var channels = network.Channels.ToArray();
        var selected = Math.Clamp(ent.Comp.SelectedChannel, 0, Math.Max(0, channels.Length - 1));
        if (channels.Length == 0)
            return new FeedReaderCartridgeEmptyBoundUserInterfaceState(ent.Comp.NotificationOn);

        return new FeedReaderCartridgeBoundUserInterfaceState(channels, selected, ent.Comp.NotificationOn);
    }

    private void UpdateUi(Entity<FeedReaderCartridgeComponent> ent, EntityUid loaderUid)
        => _cartridgeLoader.UpdateCartridgeUiState(loaderUid, BuildState(ent));

    private void OnStoryPosted(ref FeedStoryPostedEvent ev)
    {
        var query = EntityQueryEnumerator<FeedReaderCartridgeComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!TryComp<CartridgeComponent>(uid, out var cartComp) || cartComp.LoaderUid is not { } loaderUid)
                continue;

            // Station-scope: only notify cartridges whose owning station is the posting station.
            if (!_feed.TryGetNetwork(uid, out _, out var station) || station != ev.Station)
                continue;

            UpdateUi((uid, comp), loaderUid);

            if (!comp.NotificationOn)
                continue;

            var header = Loc.GetString("feed-reader-cartridge-notification-header");
            _cartridgeLoader.SendNotification(loaderUid, header, ev.Message.Headline);
            NotificationsSent++;
        }
    }
}
