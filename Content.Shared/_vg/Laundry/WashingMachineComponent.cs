using Content.Shared.Whitelist;
using Robust.Shared.GameStates;

namespace Content.Shared._vg.Laundry;

/// <summary>
/// A washing machine you load dirty clothing into and run a wash cycle on.
/// At the end of the cycle the loaded contents are cleaned of blood, mirroring
/// vg13's <c>/obj/machinery/washing_machine</c> core loop
/// (<c>code/game/machinery/washing_machine.dm:1</c>): load valid items
/// (<c>:65</c> whitelist), start a timed cycle (<c>:91</c>), then
/// <c>clean_blood()</c> every item in <c>contents</c> (<c>:106</c>).
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class WashingMachineComponent : Component
{
    /// <summary>
    /// Default storage container the laundry is loaded into — the standard
    /// <c>Storage</c> container id, so the normal storage UI does the loading.
    /// </summary>
    public const string ContainerDefault = "storagebase";

    /// <summary>
    /// Name of the storage container the laundry is loaded into.
    /// </summary>
    [DataField]
    public string Container = ContainerDefault;

    /// <summary>
    /// How long a wash cycle takes, in seconds. vg13 sleeps
    /// <c>20 SECONDS * speed_coefficient</c> (<c>washing_machine.dm:99</c>); the
    /// <c>SECONDS</c> macro is <c>* 10</c> deciseconds (<c>code/__HELPERS/time.dm:2</c>),
    /// so the default coefficient-1 cycle is 200ds = 20s.
    /// </summary>
    [DataField]
    public TimeSpan WashDuration = TimeSpan.FromSeconds(20);

    /// <summary>
    /// What the drum will accept. vg13's whitelist is jumpsuits, masks, headgear,
    /// gloves, shoes, suits, bedsheets, cable coils and hairless hide
    /// (<c>washing_machine.dm:34</c>); the leather/cable/dye-only loads are
    /// surfaced as scope candidates, so this slice ships the wearable-clothing set.
    /// </summary>
    [DataField]
    public EntityWhitelist? Whitelist;

    /// <summary>
    /// Game time the current wash cycle finishes, or null when idle. While set the
    /// drum is locked (no loading/unloading, no second cycle) and the sprite shows
    /// the running animation, mirroring vg13's busy <c>wash_state == 5</c>
    /// (<c>washing_machine.dm:96</c>). vg13 runs the cycle as a <c>sleep</c> on the
    /// machine, so the player is free to walk away once it starts (<c>:99</c>).
    /// </summary>
    [DataField]
    public TimeSpan? CycleEndsAt;
}
