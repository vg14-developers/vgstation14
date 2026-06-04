using Robust.Shared.Serialization;

namespace Content.Shared._vg.Power.Generation;

/// <summary>
/// Appearance keys for the treadmill generator. The server flags
/// <see cref="TreadmillVisuals.Running"/> while a runner is actively producing power
/// so the client can swap to the animated running sprite, mirroring vg13's
/// per-step <c>flick("treadmill-running", src)</c> (code/modules/power/treadmill.dm:70).
/// </summary>
[Serializable, NetSerializable]
public enum TreadmillVisuals : byte
{
    Running,
}

[Serializable, NetSerializable]
public enum TreadmillVisualLayers : byte
{
    Base,
}
