using Content.Shared.Atmos;
using Content.Shared.Guidebook;

namespace Content.Server._VG.Atmos.Portable;

/// <summary>
/// Portable air pump — pressurises or depressurises a tile using an internal
/// gas tank. Mirrors the vgstation13 portable air pump (atmos machinery).
/// </summary>
[RegisterComponent]
public sealed partial class PortableAirPumpComponent : Component
{
    /// <summary>
    /// The internal gas reservoir.
    /// </summary>
    [DataField("gasMixture"), ViewVariables(VVAccess.ReadWrite)]
    public GasMixture Air { get; private set; } = new();

    /// <summary>
    /// Pipe node that lets the pump tie into a fixed atmos network when
    /// anchored over a <c>GasPort</c>.
    /// </summary>
    [DataField("port"), ViewVariables(VVAccess.ReadWrite)]
    public string PortName { get; set; } = "port";

    [ViewVariables(VVAccess.ReadWrite)]
    public bool Enabled = true;

    /// <summary>
    /// Direction the pump moves gas. Releasing pushes the internal tank into
    /// the tile up to <see cref="TargetPressure"/>; siphoning sucks the tile
    /// into the internal tank up to <see cref="MaxPressure"/>.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public PortableAirPumpDirection Direction = PortableAirPumpDirection.Releasing;

    /// <summary>
    /// Pressure the pump tries to reach on the tile when releasing, or the
    /// pressure it tries to leave on the tile when siphoning.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float TargetPressure = Atmospherics.OneAtmosphere;

    /// <summary>
    /// Maximum pressure the internal tank can hold while siphoning. Once
    /// reached the pump stalls until pressure drops.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float MaxPressure = 9000f;

    #region GuidebookData

    [GuidebookData]
    public float Volume => Air.Volume;

    #endregion
}

public enum PortableAirPumpDirection : byte
{
    Releasing,
    Siphoning,
}
