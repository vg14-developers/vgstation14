namespace Content.Client._vg.Atmos.Visualizers;

/// <summary>
/// Holds the base sprite states the portable air pump visualizer swaps between:
/// idle vs. running drives the on/off animation. The holding-tank and connector
/// overlays are toggled by visibility, not state swaps.
/// </summary>
[RegisterComponent]
public sealed partial class PortableAirPumpVisualsComponent : Component
{
    [DataField(required: true)]
    public string IdleState = default!;

    [DataField(required: true)]
    public string RunningState = default!;
}
