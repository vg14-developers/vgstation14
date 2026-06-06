using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._vg.Plumbing;

/// <summary>
/// A wrench-adjustable shower that, while running, washes mobs/items standing
/// under it and nudges a standing carbon's body temperature toward a target
/// determined by its water-temperature setting.
///
/// Ports vg13 /obj/machinery/shower
/// (code/game/objects/structures/watercloset.dm:330).
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ShowerComponent : Component
{
    /// <summary>
    /// Whether the shower is currently running. Toggled by hand/E.
    /// vg13 var/on (watercloset.dm:336), toggled at watercloset.dm:389.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool On;

    /// <summary>
    /// Current water-temperature setting. Cycles cool → cold → hot → cool when
    /// the temperature valve is wrenched with the maintenance panel open.
    /// vg13 var/watertemp (watercloset.dm:339), cycle at watercloset.dm:415-422.
    /// </summary>
    [DataField, AutoNetworkedField]
    public ShowerWaterTemp WaterTemp = ShowerWaterTemp.Cool;

    /// <summary>
    /// Solution the shower draws its wash/reaction water from.
    /// vg13 watersource.reagents (watercloset.dm:340).
    /// </summary>
    [DataField]
    public string SolutionName = "tank";

    /// <summary>
    /// Seconds between shower process ticks. vg13 SSmachines process() runs on a
    /// 2 s tick (watercloset.dm:548); the per-tick ±1 °C body-temperature nudge
    /// at watercloset.dm:567 is "every second", so we tick every 1 s and apply
    /// the per-second amount each tick.
    /// </summary>
    [DataField]
    public float UpdateInterval = 1f;

    /// <summary>
    /// Accumulator for the process tick.
    /// </summary>
    [DataField]
    public float Accumulator;

    /// <summary>
    /// Body-temperature change, in kelvin, applied per process tick to a standing
    /// carbon mob (clamped to the setting's target). vg13 ±1 °C/second
    /// (watercloset.dm:570/573).
    /// </summary>
    [DataField]
    public float TempStep = 1f;

    /// <summary>
    /// Cool-setting target body temperature in kelvin.
    /// vg13 "perfect" body temperature T0C + 37.5 (watercloset.dm:578),
    /// K = round(37.5 + 273.15) = 311.
    /// </summary>
    [DataField]
    public float CoolTargetTemp = 311f;

    /// <summary>
    /// Freezing-cold-setting floor body temperature in kelvin.
    /// vg13 coldtemp = -137 °C, applied as T0C + coldtemp (watercloset.dm:347/570),
    /// K = round(-137 + 273.15) = 136.
    /// </summary>
    [DataField]
    public float ColdTargetTemp = 136f;

    /// <summary>
    /// Searing-hot-setting ceiling body temperature in kelvin.
    /// vg13 hottemp = 60 °C, applied as T0C + hottemp (watercloset.dm:348/573),
    /// K = round(60 + 273.15) = 333.
    /// </summary>
    [DataField]
    public float HotTargetTemp = 333f;

    /// <summary>
    /// How long the wrench valve-adjust do-after takes, in seconds.
    /// vg13 do_after(user, src, 50) deciseconds (watercloset.dm:413), ÷10 = 5 s.
    /// </summary>
    [DataField]
    public float ValveAdjustDelay = 5f;

    /// <summary>
    /// Tool quality required to adjust the water-temperature valve.
    /// vg13 I.is_wrench(user) (watercloset.dm:412).
    /// </summary>
    [DataField]
    public string ValveTool = "Anchoring";

    /// <summary>
    /// Sound played when the shower is toggled on/off.
    /// </summary>
    [DataField]
    public SoundSpecifier ToggleSound = new SoundPathSpecifier("/Audio/Effects/Fluids/splash.ogg");
}

[Serializable, NetSerializable]
public enum ShowerWaterTemp : byte
{
    /// vg13 "cool" (watercloset.dm:339).
    Cool,

    /// vg13 "freezing cold" (watercloset.dm:417).
    FreezingCold,

    /// vg13 "searing hot" (watercloset.dm:419).
    SearingHot,
}

[Serializable, NetSerializable]
public enum ShowerVisuals : byte
{
    /// True while the shower is running (drives the falling-water overlay).
    Running,
}

[Serializable, NetSerializable]
public enum ShowerVisualLayers : byte
{
    /// The falling-water overlay shown while the shower is running.
    Water,
}
