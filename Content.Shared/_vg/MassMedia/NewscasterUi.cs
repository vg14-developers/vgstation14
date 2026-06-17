using Robust.Shared.GameObjects;
using Robust.Shared.Serialization;

namespace Content.Shared._vg.MassMedia;

[Serializable, NetSerializable]
public enum NewscasterUiKey : byte { Key }

/// <summary>State pushed to a newscaster/console BUI: the whole channel set plus the
/// opening user's capability flags. vg13 newscaster screen model (newscaster.dm:5-26).</summary>
[Serializable, NetSerializable]
public sealed class NewscasterBoundUserInterfaceState : BoundUserInterfaceState
{
    public readonly FeedChannel[] Channels;
    public readonly bool CanCensor;
    public readonly bool CanDNotice;
    public readonly bool CanWanted;
    public readonly bool SecurityUnit;
    public readonly int PaperRemaining;
    public readonly WantedIssue? Wanted;

    public NewscasterBoundUserInterfaceState(FeedChannel[] channels, bool canCensor, bool canDNotice,
        bool canWanted, bool securityUnit, int paperRemaining, WantedIssue? wanted)
    {
        Channels = channels;
        CanCensor = canCensor;
        CanDNotice = canDNotice;
        CanWanted = canWanted;
        SecurityUnit = securityUnit;
        PaperRemaining = paperRemaining;
        Wanted = wanted;
    }
}

[Serializable, NetSerializable]
public sealed class NewscasterCreateChannelMessage : BoundUserInterfaceMessage
{
    public readonly string Name;
    public readonly bool Locked;
    public readonly bool Anonymous;

    public NewscasterCreateChannelMessage(string name, bool locked, bool anonymous)
    {
        Name = name;
        Locked = locked;
        Anonymous = anonymous;
    }
}

[Serializable, NetSerializable]
public sealed class NewscasterPostStoryMessage : BoundUserInterfaceMessage
{
    public readonly string ChannelName;
    public readonly string Headline;
    public readonly string Body;
    public readonly bool Anonymous;
    public readonly bool AttachPhoto;

    public NewscasterPostStoryMessage(string channelName, string headline, string body, bool anonymous, bool attachPhoto)
    {
        ChannelName = channelName;
        Headline = headline;
        Body = body;
        Anonymous = anonymous;
        AttachPhoto = attachPhoto;
    }
}

[Serializable, NetSerializable]
public sealed class NewscasterCensorMessageMessage : BoundUserInterfaceMessage
{
    public readonly string ChannelName;
    public readonly int MessageIndex;

    public NewscasterCensorMessageMessage(string channelName, int messageIndex)
    {
        ChannelName = channelName;
        MessageIndex = messageIndex;
    }
}

[Serializable, NetSerializable]
public sealed class NewscasterCensorChannelMessage : BoundUserInterfaceMessage
{
    public readonly string ChannelName;
    public readonly bool Censor;

    public NewscasterCensorChannelMessage(string channelName, bool censor)
    {
        ChannelName = channelName;
        Censor = censor;
    }
}

[Serializable, NetSerializable]
public sealed class NewscasterDNoticeMessage : BoundUserInterfaceMessage
{
    public readonly string ChannelName;
    public readonly bool DNotice;

    public NewscasterDNoticeMessage(string channelName, bool dNotice)
    {
        ChannelName = channelName;
        DNotice = dNotice;
    }
}

[Serializable, NetSerializable]
public sealed class NewscasterWantedMessage : BoundUserInterfaceMessage
{
    public readonly string Criminal;
    public readonly string Description;
    public readonly bool AttachPhoto;

    public NewscasterWantedMessage(string criminal, string description, bool attachPhoto)
    {
        Criminal = criminal;
        Description = description;
        AttachPhoto = attachPhoto;
    }
}

[Serializable, NetSerializable]
public sealed class NewscasterClearWantedMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class NewscasterPrintNewspaperMessage : BoundUserInterfaceMessage
{
}

/// <summary>Raised broadcast when a story is posted, so casters flash an alert and PDA
/// cartridges notify. vg13 newsAlert (newscaster.dm:751-757).</summary>
[ByRefEvent]
public readonly record struct FeedStoryPostedEvent(EntityUid Station, FeedChannel Channel, FeedMessage Message);

/// <summary>Raised broadcast when a wanted issue is set, so security casters flash the wanted
/// visual. vg13 wanted-issue alert (newscaster.dm:751-757).</summary>
[ByRefEvent]
public readonly record struct FeedWantedIssuedEvent(EntityUid Station, WantedIssue Issue);
