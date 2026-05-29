namespace Content.Shared._VG.Players.AccountAge;

/// <summary>
/// _VG: shared base exposing the local player's account age to shared code
/// (specifically <see cref="Roles.AccountAgeRequirement"/>, which runs on both
/// sides). The client subclass fills this from <see cref="MsgAccountAge"/>; the
/// server has no meaningful "local" player, so it stays <see cref="TimeSpan.Zero"/>
/// and the requirement defers to the server's authoritative event-based gate.
/// </summary>
public abstract class SharedAccountAgeSystem : EntitySystem
{
    /// <summary>
    /// Time since the local player's account was first seen by the server, or
    /// <see cref="TimeSpan.Zero"/> if unknown / not the client.
    /// </summary>
    public virtual TimeSpan LocalAccountAge => TimeSpan.Zero;
}
