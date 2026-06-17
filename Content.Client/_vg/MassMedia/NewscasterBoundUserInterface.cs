using System.Linq;
using Content.Client._vg.MassMedia.Ui;
using Content.Shared._vg.MassMedia;
using Content.Shared.Access.Systems;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Player;

namespace Content.Client._vg.MassMedia;

[UsedImplicitly]
public sealed class NewscasterBoundUserInterface : BoundUserInterface
{
    [ViewVariables]
    private NewscasterWindow? _window;

    public NewscasterBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<NewscasterWindow>();

        _window.CreateChannelPressed += (name, locked, anon) =>
            SendMessage(new NewscasterCreateChannelMessage(name, locked, anon));

        _window.PostStoryPressed += (channelName, headline, body, anon, attachPhoto) =>
            SendMessage(new NewscasterPostStoryMessage(channelName, headline, body, anon, attachPhoto));

        _window.CensorMessagePressed += (channelName, msgIndex) =>
            SendMessage(new NewscasterCensorMessageMessage(channelName, msgIndex));

        _window.CensorChannelPressed += (channelName, censor) =>
            SendMessage(new NewscasterCensorChannelMessage(channelName, censor));

        _window.DNoticePressed += (channelName, dNotice) =>
            SendMessage(new NewscasterDNoticeMessage(channelName, dNotice));

        _window.WantedPressed += (criminal, description, attachPhoto) =>
            SendMessage(new NewscasterWantedMessage(criminal, description, attachPhoto));

        _window.ClearWantedPressed += () =>
            SendMessage(new NewscasterClearWantedMessage());

        _window.PrintNewspaperPressed += () =>
            SendMessage(new NewscasterPrintNewspaperMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (_window == null || state is not NewscasterBoundUserInterfaceState cast)
            return;

        // Compute access flags client-side from the local player's actual access cards,
        // so that every viewer of the same caster sees the correct privileged controls
        // regardless of who last triggered a server-side UI refresh.
        bool canCensor = false;
        bool canDNotice = false;
        bool canWanted = false;

        var localEntity = PlayerManager.LocalEntity;
        if (localEntity.HasValue)
        {
            var accessSystem = EntMan.System<AccessReaderSystem>();
            var tags = accessSystem.FindAccessTags(localEntity.Value);
            canCensor = canDNotice = tags.Any(t => t.Id == "Command");
            canWanted = cast.SecurityUnit && tags.Any(t => t.Id == "Security");
        }

        _window.UpdateState(cast, canCensor, canDNotice, canWanted);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
            return;
        _window?.Dispose();
    }
}
