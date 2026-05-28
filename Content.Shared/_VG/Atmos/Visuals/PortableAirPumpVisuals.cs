using Robust.Shared.Serialization;

namespace Content.Shared._VG.Atmos.Visuals;

[Serializable, NetSerializable]
public enum PortableAirPumpVisuals : byte
{
    IsFull,
    IsRunning,
    IsDraining,
}
