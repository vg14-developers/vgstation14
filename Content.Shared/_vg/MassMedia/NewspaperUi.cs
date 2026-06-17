using Robust.Shared.Serialization;

namespace Content.Shared._vg.MassMedia;

[Serializable, NetSerializable]
public enum NewspaperUiKey : byte
{
    Key,
}

/// <summary>Read-only state for a printed newspaper: a frozen snapshot of the non-censored channels and the wanted issue at print time.</summary>
[Serializable, NetSerializable]
public sealed class NewspaperBoundUserInterfaceState : BoundUserInterfaceState
{
    public readonly FeedChannel[] Channels;
    public readonly WantedIssue? Wanted;

    public NewspaperBoundUserInterfaceState(FeedChannel[] channels, WantedIssue? wanted)
    {
        Channels = channels;
        Wanted = wanted;
    }
}
