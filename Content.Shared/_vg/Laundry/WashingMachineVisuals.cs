using Robust.Shared.Serialization;

namespace Content.Shared._vg.Laundry;

/// <summary>
/// Appearance keys for the washing machine sprite. vg13 drives the sprite from a
/// single <c>wash_state</c> var with the icon string <c>"wm_[wash_state][panel_open]"</c>
/// (<c>code/game/machinery/washing_machine.dm:281</c>); this collapses that to the
/// states the cleaning slice actually uses (empty / loaded / running, door open or shut).
/// </summary>
[Serializable, NetSerializable]
public enum WashingMachineVisuals : byte
{
    State,
}

/// <summary>
/// The visual states of the washing machine, matching the vg13 <c>wash_state</c>
/// values the cleaning slice ports (<c>washing_machine.dm:6</c>).
/// </summary>
[Serializable, NetSerializable]
public enum WashingMachineVisualState : byte
{
    /// <summary>Empty, door open. vg13 wash_state 1.</summary>
    OpenEmpty,

    /// <summary>Empty, door shut. vg13 wash_state 2.</summary>
    ClosedEmpty,

    /// <summary>Loaded, door open. vg13 wash_state 3.</summary>
    OpenLoaded,

    /// <summary>Loaded, door shut (ready to run). vg13 wash_state 4.</summary>
    ClosedLoaded,

    /// <summary>Cycle running. vg13 wash_state 5.</summary>
    Running,
}
