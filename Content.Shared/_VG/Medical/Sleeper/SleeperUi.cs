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
/// list, every reagent in the occupant's bloodstream (so the medic can see
/// existing meds before deciding what to inject), wake-cycle progress, and
/// whether the patient is currently asleep / dead (gating the Wake button).
/// </summary>
[Serializable, NetSerializable]
public sealed class SleeperUserMessage : BoundUserInterfaceMessage
{
    public readonly HealthAnalyzerUiState Health;
    public readonly bool HasOccupant;
    public readonly bool IsAsleep;
    public readonly bool IsDead;
    public readonly bool Emagged;
    public readonly FixedPoint2 OverdoseCap;
    public readonly List<ProtoId<ReagentPrototype>> AvailableReagents;
    public readonly Dictionary<string, string> ReagentCategories;
    public readonly Dictionary<string, FixedPoint2> BloodstreamReagents;
    public readonly TimeSpan? WakeCycleEndsAt;
    public readonly float WakeCycleDuration;

    public SleeperUserMessage(
        HealthAnalyzerUiState health,
        bool hasOccupant,
        bool isAsleep,
        bool isDead,
        bool emagged,
        FixedPoint2 overdoseCap,
        List<ProtoId<ReagentPrototype>> availableReagents,
        Dictionary<string, string> reagentCategories,
        Dictionary<string, FixedPoint2> bloodstreamReagents,
        TimeSpan? wakeCycleEndsAt,
        float wakeCycleDuration)
    {
        Health = health;
        HasOccupant = hasOccupant;
        IsAsleep = isAsleep;
        IsDead = isDead;
        Emagged = emagged;
        OverdoseCap = overdoseCap;
        AvailableReagents = availableReagents;
        ReagentCategories = reagentCategories;
        BloodstreamReagents = bloodstreamReagents;
        WakeCycleEndsAt = wakeCycleEndsAt;
        WakeCycleDuration = wakeCycleDuration;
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
