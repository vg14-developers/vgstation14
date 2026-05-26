using Content.Shared.FixedPoint;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.Server._VG.Medical;

/// <summary>
/// Server-side component for the VG IV drip machine.
/// Holds a reagent container in a ContainerSlot, attaches to a patient entity,
/// and on each ~2 s tick either injects reagents into the patient's bloodstream
/// or draws blood from it into the container.
/// No power requirement — operates purely on tick timing.
/// </summary>
[RegisterComponent]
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
