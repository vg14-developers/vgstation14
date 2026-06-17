using Content.Shared._vg.MassMedia;
using Content.Shared.CartridgeLoader;
using Robust.Shared.Serialization;

namespace Content.Shared._vg.CartridgeLoader.Cartridges;

/// <summary>
/// State for the read-only feed-reader PDA cartridge. Carries the whole station feed network
/// (read-only snapshot) plus which channel the user has selected and whether new-story PDA
/// notifications are on. Mirrors upstream <c>NewsReaderBoundUserInterfaceState</c> but channel-based.
/// </summary>
[Serializable, NetSerializable]
public sealed class FeedReaderCartridgeBoundUserInterfaceState : BoundUserInterfaceState
{
    public readonly FeedChannel[] Channels;
    public readonly int SelectedChannel;
    public readonly bool NotificationOn;

    public FeedReaderCartridgeBoundUserInterfaceState(FeedChannel[] channels, int selectedChannel, bool notificationOn)
    {
        Channels = channels;
        SelectedChannel = selectedChannel;
        NotificationOn = notificationOn;
    }
}

/// <summary>State shown when the cartridge's PDA is not on a station with a feed network.</summary>
[Serializable, NetSerializable]
public sealed class FeedReaderCartridgeEmptyBoundUserInterfaceState : BoundUserInterfaceState
{
    public readonly bool NotificationOn;

    public FeedReaderCartridgeEmptyBoundUserInterfaceState(bool notificationOn)
    {
        NotificationOn = notificationOn;
    }
}

/// <summary>Client → server cartridge action. <see cref="ChannelIndex"/> is only meaningful for <see cref="FeedReaderCartridgeUiAction.SelectChannel"/>.</summary>
[Serializable, NetSerializable]
public sealed class FeedReaderCartridgeMessageEvent : CartridgeMessageEvent
{
    public readonly FeedReaderCartridgeUiAction Action;
    public readonly int ChannelIndex;

    public FeedReaderCartridgeMessageEvent(FeedReaderCartridgeUiAction action, int channelIndex)
    {
        Action = action;
        ChannelIndex = channelIndex;
    }
}

[Serializable, NetSerializable]
public enum FeedReaderCartridgeUiAction : byte
{
    SelectChannel,
    NotificationSwitch,
}
