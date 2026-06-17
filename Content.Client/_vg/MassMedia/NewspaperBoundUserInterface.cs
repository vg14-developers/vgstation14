using Content.Shared._vg.MassMedia;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._vg.MassMedia;

[UsedImplicitly]
public sealed class NewspaperBoundUserInterface : BoundUserInterface
{
    [ViewVariables]
    private Ui.NewspaperWindow? _window;

    public NewspaperBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<Ui.NewspaperWindow>();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (_window != null && state is NewspaperBoundUserInterfaceState cast)
            _window.Populate(cast);
    }
}
