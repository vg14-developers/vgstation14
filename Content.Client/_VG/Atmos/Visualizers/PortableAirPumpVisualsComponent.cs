namespace Content.Client._VG.Atmos.Visualizers;

/// <summary>
/// Holds the sprite states that the portable air pump visualizer system swaps
/// between: idle/running drives animation, ready/full drives the indicator light,
/// and release/siphon drives the directional accent layer.
/// </summary>
[RegisterComponent]
public sealed partial class PortableAirPumpVisualsComponent : Component
{
    [DataField(required: true)]
    public string IdleState = default!;

    [DataField(required: true)]
    public string RunningState = default!;

    /// <summary>Indicator state when powered and not full.</summary>
    [DataField(required: true)]
    public string ReadyState = default!;

    /// <summary>Indicator state when the internal reservoir is at <c>MaxPressure</c> (siphoning only).</summary>
    [DataField(required: true)]
    public string FullState = default!;
}
