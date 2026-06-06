using Content.Shared._vg.Storage;

namespace Content.Server._vg.Storage;

/// <summary>
/// Server half of the dial-combination safe. All behaviour lives in
/// <see cref="SharedSafeSystem"/>; this exists so the server has a concrete system to
/// register and so the randomized tumbler rolls run server-authoritatively.
/// </summary>
public sealed class SafeSystem : SharedSafeSystem;
