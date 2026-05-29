using Content.Shared.FixedPoint;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;

namespace Content.Shared._VG.Medical;

/// <summary>
/// Component for the IV drip machine.
/// Holds a reagent container in a ContainerSlot, attaches to a patient entity,
/// and on each ~2 s tick either injects reagents into the patient's bloodstream
/// or draws blood from it into the container.
/// No power requirement — operates purely on tick timing.
/// </summary>
/// <remarks>
/// Lives in Content.Shared so the client can resolve drag-drop validity
/// (<see cref="Content.Shared.DragDrop.CanDropDraggedEvent"/>) when the drip
/// is dragged onto a mob. All gameplay logic still runs server-side via IVDripSystem.
/// </remarks>
[RegisterComponent, NetworkedComponent]
public sealed partial class IVDripComponent : Component
{
    /// <summary>
    /// The container slot name used for the inserted reagent container.
    /// Must match the ContainerContainer entry in the YAML.
    /// </summary>
    public const string ContainerSlotName = "iv-drip-container";

    /// <summary>
    /// The actual ContainerSlot instance, initialised by IVDripSystem.OnInit.
    /// </summary>
    [ViewVariables]
    public ContainerSlot ContainerSlot = default!;

    /// <summary>
    /// The patient entity currently attached to this IV drip.
    /// Null when nobody is hooked up.
    /// </summary>
    [ViewVariables]
    public EntityUid? AttachedPatient;

    /// <summary>
    /// Whether the machine is in draw mode (pulls blood out of patient)
    /// or inject mode (pushes reagents into patient).
    /// Default: inject.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public bool DrawMode = false;

    /// <summary>
    /// How many units to transfer per tick (inject or draw).
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public FixedPoint2 TransferAmount = 1.5f;

    /// <summary>
    /// How many seconds between each tick transfer.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float TickInterval = 2f;

    /// <summary>
    /// Accumulated time since the last tick.
    /// </summary>
    [ViewVariables]
    public float TickAccumulator;

    /// <summary>
    /// Maximum distance (in tiles) before auto-detach triggers.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float MaxRange = 1.5f;

    /// <summary>
    /// Brute damage dealt to the patient's arm when the IV is yanked out by moving too far.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float YankDamage = 5f;
}

/// <summary>
/// Marker component attached to a reagent container while it is inserted in an IV drip.
/// Lets the IV drip system listen for solution changes on the contained entity so the
/// drip's reagent overlay can refresh as the container fills or drains.
/// </summary>
[RegisterComponent]
public sealed partial class InsideIVDripComponent : Component
{
}
