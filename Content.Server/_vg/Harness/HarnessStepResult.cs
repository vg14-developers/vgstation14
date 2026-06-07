using System.Collections.Generic;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.Server._vg.Harness;

/// <summary>Outcome of a single executed scenario step, serialized into results.json.</summary>
public sealed class HarnessStepResult
{
    public int Index { get; set; }
    public string Op { get; set; } = string.Empty;
    public bool Ok { get; set; }
    public string? Message { get; set; }
}

/// <summary>Mutable state threaded through the executor for one scenario run.</summary>
public sealed class HarnessRunState
{
    public EntityUid User;
    public EntityCoordinates SpawnCoords;
    public readonly Dictionary<string, EntityUid> Named = new();
}
