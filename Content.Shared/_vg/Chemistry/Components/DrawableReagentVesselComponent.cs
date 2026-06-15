using Robust.Shared.GameStates;

namespace Content.Shared._vg.Chemistry.Components;

/// <summary>
/// Adds an alt-click "Draw" <see cref="Content.Shared.Verbs.AlternativeVerb"/> to a reagent
/// vessel that is both refillable and drainable (e.g. the vg13 cauldron and barrels).
/// </summary>
/// <remarks>
/// When a vessel carries both Refillable and Drainable solutions, SolutionTransferSystem's
/// normal click always pours a held container IN (held-into-target takes priority), so
/// drawing OUT with a non-empty container is unreachable. vg13 disambiguated this with
/// a_intent (help poured in, other intents drained out); SS14 has no intent system, so this
/// component exposes the drain direction as an alternative interaction instead.
/// </remarks>
[RegisterComponent, NetworkedComponent]
public sealed partial class DrawableReagentVesselComponent : Component
{
}
