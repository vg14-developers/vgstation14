using Robust.Shared.GameStates;

namespace Content.Shared._vg.Power.TriChannelApc;

/// <summary>
/// Ports the vg13 per-area tri-channel power model onto an SS14 APC entity.
/// vg13 keeps these fields on <c>/area</c> (<c>code/game/area/areas.dm:7</c>);
/// SS14 has no first-class area object, so the model is attached additively to
/// the APC that powers the area instead. Tracks the equip / light / environ
/// channels, each with a live "used" accumulator, an "old" snapshot, and a
/// "static" baseline, exactly as vg13 does.
/// </summary>
/// <remarks>
/// All vars below are the vg13 <c>/area</c> vars of the same name
/// (<c>areas.dm:7</c>). The procs that read/write them — <c>powered</c>,
/// <c>usage</c>, <c>use_power</c>, <c>addStaticPower</c>, <c>clear_usage</c>,
/// <c>power_change</c> — are ported in <see cref="TriChannelApcSystem"/>.
/// </remarks>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class TriChannelApcComponent : Component
{
    // --- Power state per channel (vg13 power_equip / power_light / power_environ) ---
    // These are runtime state the APC charge ladder writes each tick, not authored
    // config, so they are NOT [DataField]s (a datafield would be re-serialized by
    // the map-save test the moment the driver flips a channel on MapInit). They
    // stay AutoNetworkedField so the client mirrors the live channel state.

    /// <summary>vg13 <c>power_equip</c> (default 1) — equip channel currently powered.</summary>
    [AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public bool PowerEquip = true;

    /// <summary>vg13 <c>power_light</c> (default 1) — light channel currently powered.</summary>
    [AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public bool PowerLight = true;

    /// <summary>vg13 <c>power_environ</c> (default 1) — environ channel currently powered.</summary>
    [AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public bool PowerEnviron = true;

    // --- Previous-state snapshots (vg13 old_power_* — used by the power-failure event) ---

    /// <summary>vg13 <c>old_power_equip</c> (default 1).</summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool OldPowerEquip = true;

    /// <summary>vg13 <c>old_power_light</c> (default 1).</summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool OldPowerLight = true;

    /// <summary>vg13 <c>old_power_environ</c> (default 1).</summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool OldPowerEnviron = true;

    // --- Live usage accumulators (vg13 used_equip / used_light / used_environ) ---

    /// <summary>vg13 <c>used_equip</c> (default 0).</summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float UsedEquip;

    /// <summary>vg13 <c>used_light</c> (default 0).</summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float UsedLight;

    /// <summary>vg13 <c>used_environ</c> (default 0).</summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float UsedEnviron;

    // --- Static (constant draw) baselines (vg13 static_equip / static_light / static_environ) ---

    /// <summary>vg13 <c>static_equip</c>.</summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float StaticEquip;

    /// <summary>vg13 <c>static_light</c>.</summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float StaticLight;

    /// <summary>vg13 <c>static_environ</c>.</summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float StaticEnviron;

    // --- Area-power gating (vg13 /area requires_power / always_unpowered) ---

    /// <summary>
    /// vg13 <c>requires_power</c> (default 1). When false, <c>powered()</c> is
    /// always true regardless of channel state (areas.dm:367-368).
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public bool RequiresPower = true;

    /// <summary>
    /// vg13 <c>always_unpowered</c> (default 0). When true, <c>powered()</c> is
    /// always false (areas.dm:369-370).
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public bool AlwaysUnpowered;

    // --- Player-set per-channel mode (vg13 APC equipment/lighting/environ status,
    // apc.dm:36-39 OFF/AUTO_OFF/ON/AUTO_ON). The player's choice and the source of
    // truth the driver applies: AUTO channels follow the charge ladder, manual On/Off
    // are sticky. These ARE authored config (a mapper may pre-set them), so unlike the
    // live power_* booleans they stay [DataField]. The driver only READS them (it writes
    // the non-datafield PowerEquip/Light/Environ outputs), so a freshly-mapped APC keeps
    // its authored setting through MapInit and the map-save test stays clean. ---

    /// <summary>vg13 APC <c>equipment</c> channel status (apc.dm:36-39). Default AUTO_ON.</summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public ApcChannelStatus EquipSetting = ApcChannelStatus.AutoOn;

    /// <summary>vg13 APC <c>lighting</c> channel status (apc.dm:36-39). Default AUTO_ON.</summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public ApcChannelStatus LightSetting = ApcChannelStatus.AutoOn;

    /// <summary>vg13 APC <c>environ</c> channel status (apc.dm:36-39). Default AUTO_ON.</summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public ApcChannelStatus EnvironSetting = ApcChannelStatus.AutoOn;
}
