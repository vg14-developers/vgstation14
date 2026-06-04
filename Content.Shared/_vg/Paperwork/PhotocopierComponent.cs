using Content.Shared.Containers.ItemSlots;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._vg.Paperwork;

/// <summary>
/// A machine that duplicates an inserted piece of paper, consuming toner per copy.
/// Port of vg13 /obj/machinery/photocopier
/// (code/modules/paperwork/photocopier.dm:3, vg13_sha 8f05182163946c4133aa829e5e4ea96c1abc3d37).
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class PhotocopierComponent : Component
{
    /// <summary>
    /// Item slot holding the paper to be copied. vg13 holds a single
    /// /obj/item/weapon/paper in <c>copy</c> (photocopier.dm:13).
    /// </summary>
    [DataField(required: true)]
    public ItemSlot PaperSlot = new();

    /// <summary>
    /// Remaining toner charges. One charge is spent per copied page.
    /// vg13 starts at 30 (photocopier.dm:16).
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Toner = 30;

    /// <summary>
    /// Toner level a fresh cartridge refills the machine to.
    /// vg13 sets toner = 40 on cartridge insertion (photocopier.dm:339).
    /// </summary>
    [DataField]
    public int MaxToner = 40;

    /// <summary>
    /// How many copies the machine will print on the next Copy press.
    /// vg13 <c>copies</c> defaults to 1 (photocopier.dm:17).
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Copies = 1;

    /// <summary>
    /// Maximum copies that can be queued in a single job.
    /// vg13 <c>maxcopies</c> = 10 and <c>copies</c> is clamped to 0..10
    /// (photocopier.dm:18, :49).
    /// </summary>
    [DataField]
    public int MaxCopies = 10;

    /// <summary>
    /// Real-time delay between each printed page.
    /// vg13 <c>sleep(15)</c> = 15 deciseconds = 1.5 s (photocopier.dm:71).
    /// </summary>
    [DataField]
    public TimeSpan CopyDelay = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// True while a copy job is running. vg13 <c>copying</c> (photocopier.dm:20).
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Copying;

    /// <summary>
    /// Pages still to print in the current job.
    /// </summary>
    [DataField]
    public int RemainingCopies;

    /// <summary>
    /// When the next page in the active job should be printed.
    /// </summary>
    [DataField]
    public TimeSpan NextCopyTime;

    /// <summary>
    /// Prototype used as a fallback when the inserted paper has no prototype id.
    /// </summary>
    [DataField]
    public EntProtoId FallbackPaperProto = "Paper";

    /// <summary>
    /// Sound played as each page prints.
    /// </summary>
    [DataField]
    public SoundSpecifier PrintSound = new SoundPathSpecifier("/Audio/Machines/printer.ogg");

    [Serializable, NetSerializable]
    public enum PhotocopierUiKey : byte
    {
        Key
    }

    [Serializable, NetSerializable]
    public enum PhotocopierVisuals : byte
    {
        Copying
    }
}

/// <summary>
/// UI state for the photocopier window.
/// </summary>
[Serializable, NetSerializable]
public sealed class PhotocopierUiState : BoundUserInterfaceState
{
    public readonly int Toner;
    public readonly int Copies;
    public readonly int MaxCopies;
    public readonly bool PaperInserted;
    public readonly bool Copying;

    public PhotocopierUiState(int toner, int copies, int maxCopies, bool paperInserted, bool copying)
    {
        Toner = toner;
        Copies = copies;
        MaxCopies = maxCopies;
        PaperInserted = paperInserted;
        Copying = copying;
    }
}

/// <summary>Press: start a copy job.</summary>
[Serializable, NetSerializable]
public sealed class PhotocopierCopyMessage : BoundUserInterfaceMessage;

/// <summary>Press: stop the running copy job.</summary>
[Serializable, NetSerializable]
public sealed class PhotocopierStopMessage : BoundUserInterfaceMessage;

/// <summary>Press: increment the copy count.</summary>
[Serializable, NetSerializable]
public sealed class PhotocopierAddCopyMessage : BoundUserInterfaceMessage;

/// <summary>Press: decrement the copy count.</summary>
[Serializable, NetSerializable]
public sealed class PhotocopierRemoveCopyMessage : BoundUserInterfaceMessage;
