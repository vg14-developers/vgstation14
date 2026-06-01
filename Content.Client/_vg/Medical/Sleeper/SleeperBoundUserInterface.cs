using Content.Shared._vg.Medical.Sleeper;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client._vg.Medical.Sleeper;

[UsedImplicitly]
public sealed class SleeperBoundUserInterface : BoundUserInterface
{
    private SleeperWindow? _window;

    public SleeperBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindowCenteredLeft<SleeperWindow>();
        _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
        _window.OnEjectPressed += () => SendMessage(new SleeperEjectMessage());
        _window.OnWakePressed += () => SendMessage(new SleeperWakeMessage());
        _window.OnInjectPressed += OnInjectPressed;
    }

    private void OnInjectPressed(ProtoId<ReagentPrototype> reagent, FixedPoint2 quantity)
    {
        SendMessage(new SleeperInjectMessage(reagent, quantity));
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        if (_window != null && message is SleeperUserMessage state)
            _window.Populate(state);
    }
}
