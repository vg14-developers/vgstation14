using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._vg.Storage;

/// <summary>
/// A two-tumbler dial-combination safe. Ports vg13 <c>/obj/structure/safe</c>
/// (<c>code/game/objects/structures/safe.dm:8</c>): a heavy combination safe that
/// holds items behind a randomized two-tumbler dial. The player rotates the dial
/// one notch at a time; when the dial passes a tumbler's position it drags that
/// tumbler along, and when both tumblers reach their (randomized) open positions
/// the safe springs open and dumps its contents onto the floor. Closing it sucks
/// nearby floor items back in and re-scrambles the tumblers and dial.
///
/// vg13 dial/tumbler positions run 0-71 (72 notches; the safe displays the dial
/// as <c>dial * 5</c> degrees, <c>safe.dm:139</c>). The open positions are rolled
/// at map-init by <c>randomize_tumblers</c> (<c>safe.dm:39</c>), avoiding values
/// where the two tumblers are exactly 36 notches apart (which would make the safe
/// uncrackable, since rotating one would always carry the other).
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
public sealed partial class SafeComponent : Component
{
    /// <summary>Number of notches on the dial. vg13 uses 0-71 inclusive (<c>safe.dm:40</c>).</summary>
    [DataField]
    public int Notches = 72;

    /// <summary>
    /// Degrees displayed per notch when reporting the dial reading. vg13 prints
    /// <c>dial * 5</c> (<c>safe.dm:139</c>), i.e. 72 notches map to a 360° dial.
    /// </summary>
    [DataField]
    public int DegreesPerNotch = 5;

    /// <summary>Container all stored items live in.</summary>
    public const string ContainerId = "safe";

    /// <summary>
    /// Maximum number of items the safe sucks in when closed. vg13
    /// <c>storage_capacity = 30</c> (<c>safe.dm:25</c>, <c>safe.dm:64</c>).
    /// </summary>
    [DataField]
    public int StorageCapacity = 30;

    /// <summary>Is the safe currently open? vg13 <c>var/open</c> (<c>safe.dm:18</c>).</summary>
    [DataField, AutoNetworkedField]
    public bool Open;

    /// <summary>Current dial position (0..Notches-1). vg13 <c>var/dial</c> (<c>safe.dm:23</c>).</summary>
    [DataField, AutoNetworkedField]
    public int Dial;

    /// <summary>First tumbler's current position. vg13 <c>tumbler_1_pos</c> (<c>safe.dm:19</c>).</summary>
    [DataField]
    public int Tumbler1Pos;

    /// <summary>First tumbler's open position. vg13 <c>tumbler_1_open</c> (<c>safe.dm:19</c>).</summary>
    [DataField]
    public int Tumbler1Open;

    /// <summary>Second tumbler's current position. vg13 <c>tumbler_2_pos</c> (<c>safe.dm:21</c>).</summary>
    [DataField]
    public int Tumbler2Pos;

    /// <summary>Second tumbler's open position. vg13 <c>tumbler_2_open</c> (<c>safe.dm:21</c>).</summary>
    [DataField]
    public int Tumbler2Open;

    /// <summary>
    /// Played when the safe springs open. vg13 plays <c>Deconstruct.ogg</c>
    /// (<c>safe.dm:60</c>).
    /// </summary>
    [DataField]
    public SoundSpecifier OpenSound = new SoundPathSpecifier("/Audio/Items/deconstruct.ogg");

    /// <summary>
    /// Played each notch the dial is turned. vg13 plays <c>dial_tick.ogg</c>
    /// (<c>safe.dm:130</c>, <c>safe.dm:159</c>).
    /// </summary>
    [DataField]
    public SoundSpecifier DialSound = new SoundPathSpecifier("/Audio/Machines/button.ogg");

    /// <summary>
    /// Played when a tumbler clicks into its open position. vg13 plays
    /// <c>dial_tick_alt.ogg</c> for an on-target tumbler (<c>safe.dm:137</c>).
    /// </summary>
    [DataField]
    public SoundSpecifier TumblerSound = new SoundPathSpecifier("/Audio/Machines/button.ogg");
}
