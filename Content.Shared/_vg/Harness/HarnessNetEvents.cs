using System;
using Robust.Shared.GameObjects;
using Robust.Shared.Serialization;

namespace Content.Shared._vg.Harness;

/// <summary>Server to client: point the main viewport at <see cref="Target"/>.</summary>
[Serializable, NetSerializable]
public sealed class HarnessFrameCameraEvent : EntityEventArgs
{
    public NetEntity Target;
    public HarnessFrameCameraEvent(NetEntity target) => Target = target;
}

/// <summary>Server to client: capture a screenshot of the next frame to
/// <see cref="Path"/> and reply with <see cref="HarnessScreenshotAckEvent"/>.</summary>
[Serializable, NetSerializable]
public sealed class HarnessScreenshotEvent : EntityEventArgs
{
    public string Path;
    public string Name;
    public HarnessScreenshotEvent(string path, string name) { Path = path; Name = name; }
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
