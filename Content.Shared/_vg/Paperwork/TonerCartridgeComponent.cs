using Robust.Shared.GameStates;

namespace Content.Shared._vg.Paperwork;

/// <summary>
/// A replacement toner cartridge for the photocopier. Inserting one into an empty
/// photocopier refills it and consumes the cartridge.
/// Port of vg13 /obj/item/device/toner (code/modules/paperwork/photocopier.dm:465,
/// vg13_sha 8f05182163946c4133aa829e5e4ea96c1abc3d37).
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class TonerCartridgeComponent : Component;
