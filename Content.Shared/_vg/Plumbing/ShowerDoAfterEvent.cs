using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._vg.Plumbing;

/// <summary>
/// Raised when the wrench valve-adjust do-after on a shower completes.
/// vg13 do_after(user, src, 50) → cycle watertemp (watercloset.dm:413-422).
/// </summary>
[Serializable, NetSerializable]
public sealed partial class ShowerValveDoAfterEvent : SimpleDoAfterEvent
{
}
