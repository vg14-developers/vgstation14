using Robust.Shared.Serialization;

namespace Content.Shared._vg.Atmos.Portable;

/// <summary>
/// Key for the portable air pump's bound user interface.
/// </summary>
[Serializable, NetSerializable]
public enum PortableAirPumpUiKey : byte
{
    Key,
}

/// <summary>
/// Snapshot of a portable air pump pushed to its open UI. The pump component lives
/// server-side, so everything the window needs to render travels in this state.
/// Mirrors the data block in vg13's <c>portpump.tmpl</c>.
/// </summary>
[Serializable, NetSerializable]
public sealed class PortableAirPumpBoundUserInterfaceState : BoundUserInterfaceState
{
    /// <summary>Pressure of the pump's internal reservoir (kPa).</summary>
    public float ReservoirPressure;

    /// <summary>True when anchored over a connector port mixing with the pipe net.</summary>
    public bool PortConnected;

    /// <summary>Whether the pump is switched on.</summary>
    public bool Enabled;

    /// <summary>True when pressurizing (internal → environment); false when depressurizing.</summary>
    public bool Releasing;

    /// <summary>Pressure the pump drives the environment toward (kPa).</summary>
    public float TargetPressure;

    public float MinPressure;
    public float MaxPressure;

    /// <summary>Display name of the held gas tank, or null if the slot is empty.</summary>
    public string? TankLabel;

    /// <summary>Pressure of the held gas tank (kPa); 0 when no tank is held.</summary>
    public float TankPressure;

    /// <summary>Whether a power cell is installed in the pump's cell slot.</summary>
    public bool HasCell;

    /// <summary>Installed cell's remaining charge as a percentage (0–100); 0 when no cell is installed.</summary>
    public float ChargePercent;

    public PortableAirPumpBoundUserInterfaceState(
        float reservoirPressure,
        bool portConnected,
        bool enabled,
        bool releasing,
        float targetPressure,
        float minPressure,
        float maxPressure,
        string? tankLabel,
        float tankPressure,
        bool hasCell,
        float chargePercent)
    {
        ReservoirPressure = reservoirPressure;
        PortConnected = portConnected;
        Enabled = enabled;
        Releasing = releasing;
        TargetPressure = targetPressure;
        MinPressure = minPressure;
        MaxPressure = maxPressure;
        TankLabel = tankLabel;
        TankPressure = tankPressure;
        HasCell = hasCell;
        ChargePercent = chargePercent;
    }
}

/// <summary>Toggle the pump's power from the UI.</summary>
[Serializable, NetSerializable]
public sealed class PortableAirPumpToggleEnabledMessage : BoundUserInterfaceMessage
{
    public bool Enabled;

    public PortableAirPumpToggleEnabledMessage(bool enabled)
    {
        Enabled = enabled;
    }
}

/// <summary>Switch between pressurize and depressurize from the UI.</summary>
[Serializable, NetSerializable]
public sealed class PortableAirPumpToggleDirectionMessage : BoundUserInterfaceMessage
{
    public bool Releasing;

    public PortableAirPumpToggleDirectionMessage(bool releasing)
    {
        Releasing = releasing;
    }
}

/// <summary>Set the target pressure from the UI slider/spinbox.</summary>
[Serializable, NetSerializable]
public sealed class PortableAirPumpChangeTargetPressureMessage : BoundUserInterfaceMessage
{
    public float Pressure;

    public PortableAirPumpChangeTargetPressureMessage(float pressure)
    {
        Pressure = pressure;
    }
}

/// <summary>Eject the held gas tank from the UI.</summary>
[Serializable, NetSerializable]
public sealed class PortableAirPumpEjectTankMessage : BoundUserInterfaceMessage
{
}
