using Robust.Shared.Serialization;

namespace Content.Shared._vg.Disposal;

/// <summary>
/// Appearance keys for the disposal inlet / outlet grate animations.
/// Mirrors vg13's <c>flick("intake-closing", src)</c> / <c>flick("outlet-open", src)</c>.
/// </summary>
[Serializable, NetSerializable]
public enum DisposalInletOutletVisuals : byte
{
    /// <summary>
    /// Game time of the most recent intake (inlet) or eject (outlet). The server
    /// bumps this on every activation; the client fires a one-shot grate flick
    /// whenever it sees a fresh value.
    /// </summary>
    LastActivation,
}
