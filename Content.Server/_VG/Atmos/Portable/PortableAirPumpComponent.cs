using Content.Shared.Atmos;
using Content.Shared.Guidebook;

namespace Content.Server._VG.Atmos.Portable;

/// <summary>
/// A powered, wheeled atmos device that pumps gas between the tile environment
/// and an internal reservoir. Mirrors vg13
/// /obj/machinery/portable_atmospherics/powered/pump.
/// </summary>
[RegisterComponent]
public sealed partial class PortableAirPumpComponent : Component
{
    /// <summary>The internal gas reservoir.</summary>
    [DataField("gasMixture"), ViewVariables(VVAccess.ReadWrite)]
    public GasMixture Air { get; private set; } = new();

    /// <summary>NodeContainer key for the floor-connector port.</summary>
    [DataField("port"), ViewVariables(VVAccess.ReadWrite)]
    public string PortName { get; set; } = "port";

    /// <summary>Whether the pump is currently moving gas.</summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public bool Enabled = true;

    /// <summary>Pump direction. Releasing pushes internal → environment; Siphoning pulls environment → internal.</summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public PortableAirPumpDirection Direction = PortableAirPumpDirection.Releasing;

    /// <summary>
    /// Stop pressurizing when the tile reaches this pressure (kPa), or stop siphoning
    /// when the tile drops to it. Defaults to one atmosphere.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float TargetPressure = Atmospherics.OneAtmosphere;

    /// <summary>
    /// Hard ceiling on the internal reservoir's pressure when siphoning. Above this the
    /// pump refuses to take more gas, mirroring the portable scrubber's MaxPressure.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float MaxPressure = Atmospherics.MaxOutputPressure;

    /// <summary>kPa/sec the pump tries to move toward <see cref="TargetPressure"/> each device tick.</summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float TargetPressureChange = 200f;

    #region GuidebookData

    [GuidebookData]
    public float Volume => Air.Volume;

    #endregion
}

/// <summary>Which way the portable air pump is currently moving gas.</summary>
public enum PortableAirPumpDirection : byte
{
    /// <summary>Internal reservoir → tile environment (pressurizing the room).</summary>
    Releasing = 0,

    /// <summary>Tile environment → internal reservoir (depressurizing the room).</summary>
    Siphoning = 1,
}
