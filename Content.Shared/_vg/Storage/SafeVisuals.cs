using Robust.Shared.Serialization;

namespace Content.Shared._vg.Storage;

/// <summary>
/// Appearance keys for the dial safe. vg13 swaps between the <c>safe</c> and
/// <c>safe-open</c> icon states (<c>safe.dm:106-110</c>).
/// </summary>
[Serializable, NetSerializable]
public enum SafeVisuals : byte
{
    Open,
}

[Serializable, NetSerializable]
public enum SafeVisualLayers : byte
{
    Base,
}
