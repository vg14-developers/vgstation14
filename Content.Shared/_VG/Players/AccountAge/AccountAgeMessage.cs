using Robust.Shared.Serialization;

namespace Content.Shared._VG.Players.AccountAge;

/// <summary>
/// _VG: sent server -> client to inform the client how old its account is (time
/// since first-seen). Drives the client-side <see cref="Roles.AccountAgeRequirement"/>
/// lobby gate. Account age is authoritative on the server; this is UI only.
/// </summary>
[Serializable, NetSerializable]
public sealed class AccountAgeMessage : EntityEventArgs
{
    public TimeSpan AccountAge;
}
