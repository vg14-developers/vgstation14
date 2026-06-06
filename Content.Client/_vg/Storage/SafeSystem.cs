using Content.Shared._vg.Storage;

namespace Content.Client._vg.Storage;

/// <summary>
/// Client half of the dial-combination safe. The shared system drives prediction; this
/// concrete subclass is what the client registers.
/// </summary>
public sealed class SafeSystem : SharedSafeSystem;
