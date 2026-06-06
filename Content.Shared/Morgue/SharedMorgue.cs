using Robust.Shared.Serialization;

namespace Content.Shared.Morgue;

[Serializable, NetSerializable]
public enum MorgueVisuals : byte
{
    Contents
}

[Serializable, NetSerializable]
public enum MorgueContents : byte
{
    Empty,
    HasMob,
    HasSoul,
    HasContents,

    /// <summary>
    /// A dead body whose player is online (ghosted out) and can still return to the corpse.
    /// Mirrors vgstation13 morgue5 ("potential clone candidate") — morgue.dm:55-60.
    /// </summary>
    HasRevivable,
}

[Serializable, NetSerializable]
public enum CrematoriumVisuals : byte
{
    Burning,
}
