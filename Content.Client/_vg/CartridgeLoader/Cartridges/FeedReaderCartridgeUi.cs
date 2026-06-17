using Content.Client.UserInterface.Fragments;
using Content.Shared._vg.CartridgeLoader.Cartridges;
using Content.Shared.CartridgeLoader;
using Robust.Client.UserInterface;

namespace Content.Client._vg.CartridgeLoader.Cartridges;

/// <summary>
/// UIFragment glue for the read-only PDA feed-reader cartridge.
/// Mirrors <c>NewsReaderUi</c> but channel-based.
/// </summary>
public sealed partial class FeedReaderCartridgeUi : UIFragment
{
    private FeedReaderCartridgeUiFragment? _fragment;

    public override Control GetUIFragmentRoot()
    {
        return _fragment!;
    }

    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        _fragment = new FeedReaderCartridgeUiFragment();

        _fragment.OnChannelSelected += index =>
        {
            SendFeedReaderMessage(FeedReaderCartridgeUiAction.SelectChannel, index, userInterface);
        };

        _fragment.OnNotificationToggled += () =>
        {
            SendFeedReaderMessage(FeedReaderCartridgeUiAction.NotificationSwitch, 0, userInterface);
        };
    }

    public override void UpdateState(BoundUserInterfaceState state)
    {
        switch (state)
        {
            case FeedReaderCartridgeBoundUserInterfaceState cast:
                _fragment?.UpdateState(cast.Channels, cast.SelectedChannel, cast.NotificationOn);
                break;
            case FeedReaderCartridgeEmptyBoundUserInterfaceState empty:
                _fragment?.UpdateEmptyState(empty.NotificationOn);
                break;
        }
    }

    private static void SendFeedReaderMessage(
        FeedReaderCartridgeUiAction action,
        int channelIndex,
        BoundUserInterface userInterface)
    {
        var feedMessage = new FeedReaderCartridgeMessageEvent(action, channelIndex);
        var message = new CartridgeUiMessage(feedMessage);
        userInterface.SendMessage(message);
    }
}
