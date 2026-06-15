using Content.Shared._vg.Paperwork;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._vg.Paperwork;

/// <summary>
/// Drives the <see cref="PhotocopierWindow"/> and relays its controls back to the
/// server. All render data arrives in <see cref="PhotocopierUiState"/>, since the
/// photocopier component's copy logic is server-only.
/// </summary>
[UsedImplicitly]
public sealed class PhotocopierBoundUserInterface : BoundUserInterface
{
    [ViewVariables]
    private PhotocopierWindow? _window;

    public PhotocopierBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<PhotocopierWindow>();

        _window.CopyPressed += () => SendMessage(new PhotocopierCopyMessage());
        _window.StopPressed += () => SendMessage(new PhotocopierStopMessage());
        _window.AddCopyPressed += () => SendMessage(new PhotocopierAddCopyMessage());
        _window.RemoveCopyPressed += () => SendMessage(new PhotocopierRemoveCopyMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (_window == null || state is not PhotocopierUiState cast)
            return;

        _window.UpdateState(cast);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
            return;
        _window?.Dispose();
    }
}
