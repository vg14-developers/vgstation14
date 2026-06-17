using Robust.Shared.Serialization;

namespace Content.Shared._vg.MassMedia;

[Serializable, NetSerializable]
public enum NewscasterVisuals : byte { State }

[Serializable, NetSerializable]
public enum NewscasterVisualState : byte { Normal, Alert, Wanted, Off }
