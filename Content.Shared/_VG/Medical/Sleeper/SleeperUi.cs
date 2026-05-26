using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.MedicalScanner;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._VG.Medical.Sleeper;

[Serializable, NetSerializable]
public enum SleeperUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum SleeperVisuals : byte
{
    ContainsEntity,
    IsOn,
}

[Serializable, NetSerializable]
public enum SleeperVisualLayers : byte
{
    Base,
}

/// <summary>
/// Server → client state for the sleeper UI: who's inside, the available drug
/// list, and how much of each drug the occupant already has on board so the
/// client can disable inject buttons once the cap is reached.
/// </summary>
[Serializable, NetSerializable]
public sealed class SleeperUserMessage : BoundUserInterfaceMessage
{
    public HealthAnalyzerUiState Health;
    public bool HasOccupant;
    public bool Emagged;
    public FixedPoint2 OverdoseCap;
    public List<ProtoId<ReagentPrototype>> AvailableReagents;
    public Dictionary<string, FixedPoint2> BloodstreamReagents;

    public SleeperUserMessage(
        HealthAnalyzerUiState health,
        bool hasOccupant,
        bool emagged,
        FixedPoint2 overdoseCap,
        List<ProtoId<ReagentPrototype>> availableReagents,
        Dictionary<string, FixedPoint2> bloodstreamReagents)
    {
        Health = health;
        HasOccupant = hasOccupant;
        Emagged = emagged;
        OverdoseCap = overdoseCap;
        AvailableReagents = availableReagents;
        BloodstreamReagents = bloodstreamReagents;
    }
}

[Serializable, NetSerializable]
public sealed class SleeperInjectMessage : BoundUserInterfaceMessage
{
    public readonly ProtoId<ReagentPrototype> Reagent;
    public readonly FixedPoint2 Quantity;

    public SleeperInjectMessage(ProtoId<ReagentPrototype> reagent, FixedPoint2 quantity)
    {
        Reagent = reagent;
        Quantity = quantity;
    }
}

[Serializable, NetSerializable]
public sealed class SleeperEjectMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class SleeperWakeMessage : BoundUserInterfaceMessage
{
}
