namespace Content.Client._VG.Atmos.Visualizers.Components;

/// <summary>
/// Two pairs of RSI states: an idle/running pair for the animation layer and a
/// ready/full pair for the indicator light.
/// </summary>
[RegisterComponent]
public sealed partial class PortableAirPumpVisualsComponent : Component
{
    [DataField("idleState", required: true)]
    public string IdleState = default!;

    [DataField("runningState", required: true)]
    public string RunningState = default!;

    /// Powered and not full.
    [DataField("readyState", required: true)]
    public string ReadyState = default!;

    /// Powered and full.
    [DataField("fullState", required: true)]
    public string FullState = default!;
}
