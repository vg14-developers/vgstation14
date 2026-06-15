using System;
using Robust.Shared.GameObjects;
using Robust.Shared.Serialization;

namespace Content.Shared._vg.Harness;

/// <summary>Server to client: capture a screenshot of the next frame under the
/// name <see cref="Name"/> and reply with <see cref="HarnessScreenshotAckEvent"/>.
/// The client chooses the on-disk location (its sandboxed user-data dir); the
/// launcher copies the result into the run's artifacts directory.</summary>
[Serializable, NetSerializable]
public sealed class HarnessScreenshotEvent : EntityEventArgs
{
    public string Name;
    public HarnessScreenshotEvent(string name) { Name = name; }
}

/// <summary>Client to server: a screenshot finished (or failed).</summary>
[Serializable, NetSerializable]
public sealed class HarnessScreenshotAckEvent : EntityEventArgs
{
    public string Name;
    public bool Ok;
    public string? Error;
    public HarnessScreenshotAckEvent(string name, bool ok, string? error = null)
    {
        Name = name; Ok = ok; Error = error;
    }
}

/// <summary>Server to client: shut the client down, scenario is complete.</summary>
[Serializable, NetSerializable]
public sealed class HarnessQuitEvent : EntityEventArgs
{
}
