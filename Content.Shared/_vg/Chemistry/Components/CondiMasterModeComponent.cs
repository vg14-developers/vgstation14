using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared._vg.Chemistry.Components;

/// <summary>
/// Marks a ChemMaster machine as the CondiMaster variant, which exposes the
/// condiment-packet output row in the ChemMaster UI (parity with vg13's
/// <c>/obj/machinery/chem_master/condimaster</c>).
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CondiMasterModeComponent : Component
{
}
