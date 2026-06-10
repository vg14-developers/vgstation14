using Robust.Shared.Serialization;

namespace Content.Shared._vg.Power.TriChannelApc;

/// <summary>
/// The three power channels a vg13 area distributes power across, plus the
/// query-only "total" / "static" pseudo-channels used by <c>/area/proc/usage</c>.
/// Numeric values mirror the vg13 power-channel defines exactly so a faithful
/// port reads identically.
/// </summary>
/// <remarks>
/// vg13: <c>__DEFINES/setup.dm:544-550</c>
/// (<c>EQUIP 1</c>, <c>LIGHT 2</c>, <c>ENVIRON 3</c>, <c>TOTAL 4</c>,
/// <c>STATIC_EQUIP 5</c>, <c>STATIC_LIGHT 6</c>, <c>STATIC_ENVIRON 7</c>).
/// </remarks>
[Serializable, NetSerializable]
public enum PowerChannel : byte
{
    Equip = 1,
    Light = 2,
    Environ = 3,

    /// <summary>Query-only: sum of all used_* channels. vg13 <c>usage(TOTAL)</c>.</summary>
    Total = 4,

    StaticEquip = 5,
    StaticLight = 6,
    StaticEnviron = 7,
}

/// <summary>
/// Per-channel status an APC sets on its area. Mirrors the vg13 APC channel
/// status defines exactly: a channel powers its area only when its status is
/// strictly greater than 1 (<c>On</c> or <c>AutoOn</c>).
/// </summary>
/// <remarks>
/// vg13: <c>code/modules/power/apc.dm:36-39</c>
/// (<c>OFF 0</c>, <c>AUTO_OFF 1</c>, <c>ON 2</c>, <c>AUTO_ON 3</c>) and the
/// area-drive expression <c>this_area.power_equip = (equipment > 1)</c> at
/// <c>apc.dm:907-909</c>.
/// </remarks>
[Serializable, NetSerializable]
public enum ApcChannelStatus : byte
{
    Off = 0,
    AutoOff = 1,
    On = 2,
    AutoOn = 3,
}
