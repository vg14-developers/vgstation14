using Robust.Shared.Serialization;

namespace Content.Shared._vg.Medical;

/// <summary>
/// Net-serialisable visual keys for the IV drip machine's GenericVisualizer.
/// Must live in Content.Shared so the client-side visualizer can resolve it.
/// </summary>
[Serializable, NetSerializable]
public enum IVDripVisuals : byte
{
    /// <summary>Visual state key — value is an <see cref="IVDripVisualState"/>.</summary>
    State,
}

/// <summary>
/// Combined visual state for the IV drip machine.
/// Encodes both the hooked/unhooked and inject/draw dimensions so
/// <c>GenericVisualizer</c> can drive all four sprite states from a single key.
/// </summary>
[Serializable, NetSerializable]
public enum IVDripVisualState : byte
{
    UnhookedInject,
    UnhookedDraw,
    HookedInject,
    HookedDraw,
}
