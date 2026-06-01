using Content.Shared._vg.Atmos.Portable;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._vg.Atmos.UI;

/// <summary>
/// Drives the <see cref="PortableAirPumpWindow"/> and relays its controls back to the
/// server. All render data arrives in <see cref="PortableAirPumpBoundUserInterfaceState"/>,
/// since the pump component is server-only.
/// </summary>
[UsedImplicitly]
public sealed class PortableAirPumpBoundUserInterface : BoundUserInterface
{
    [ViewVariables]
    private PortableAirPumpWindow? _window;

    public PortableAirPumpBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<PortableAirPumpWindow>();

        _window.PowerToggled += enabled => SendMessage(new PortableAirPumpToggleEnabledMessage(enabled));
        _window.DirectionToggled += releasing => SendMessage(new PortableAirPumpToggleDirectionMessage(releasing));
        _window.TargetPressureSet += pressure => SendMessage(new PortableAirPumpChangeTargetPressureMessage(pressure));
        _window.TankEjectPressed += () => SendMessage(new PortableAirPumpEjectTankMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (_window == null || state is not PortableAirPumpBoundUserInterfaceState cast)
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
