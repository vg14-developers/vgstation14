namespace Content.Server.Atmos.Components;

[RegisterComponent]
public sealed partial class HeatExchangerComponent : Component
{
    // vg13 parity: code/game/machinery/ATMOSPHERICS/he_pipes.dm
    // /vg/ HE pipes are a single straight pipe segment (/obj/machinery/atmospherics/pipe/simple/heat_exchanging)
    // that gas flows through normally via the pipenet. They exchange heat with their surroundings only;
    // they do not pump moles between two sides, so there is one pipe node and no inlet/outlet distinction.
    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("pipe")]
    public string PipeName { get; set; } = "pipe";

    /// <summary>
    /// Thermal convection coefficient (J/degK/sec).
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("convectionCoefficient")]
    public float K { get; set; } = 8000f;

    /// <summary>
    /// Thermal radiation coefficient. Number of "effective" tiles this
    /// radiator radiates compared to superconductivity tile losses.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("radiationCoefficient")]
    public float alpha { get; set; } = 140f;
}

