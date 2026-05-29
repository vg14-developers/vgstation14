using System.Diagnostics.CodeAnalysis;
using Content.Shared._VG.Players.AccountAge;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using JetBrains.Annotations;
using Robust.Shared.Configuration;
using Robust.Shared.IoC;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._VG.Roles;

/// <summary>
/// _VG: requires the player's account (server-side first-seen date) to be at least
/// <see cref="Cvar"/>-many days old, mirroring /vg/station13's per-job
/// <c>minimal_player_age</c>. The day count is read from a CCVar so the values can
/// live in <c>_VG/</c> config (see <see cref="CCVar.AccountAgeCCVars"/>) and admins
/// can retune at runtime without editing prototypes.
/// </summary>
/// <remarks>
/// This requirement only drives the <b>client</b> lobby UI (gate + reason text).
/// The server cannot resolve an arbitrary player's account age from this method's
/// arguments, so on the server it always passes; enforcement is done
/// authoritatively by the server-side account-age system, which subscribes to the
/// job-candidate events. A <see cref="Cvar"/> value &lt;= 0 disables the gate.
/// </remarks>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class AccountAgeRequirement : JobRequirement
{
    /// <summary>
    /// Name of the int CCVar holding the required day count.
    /// </summary>
    [DataField(required: true)]
    public string Cvar = string.Empty;

    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        reason = new FormattedMessage();

        var requiredDays = IoCManager.Resolve<IConfigurationManager>().GetCVar<int>(Cvar);
        if (requiredDays <= 0)
            return true;

        // The server enforces this gate authoritatively via job-candidate events;
        // Check has no session here, so it cannot evaluate an arbitrary player.
        if (IoCManager.Resolve<INetManager>().IsServer)
            return true;

        var accountAge = entManager.System<SharedAccountAgeSystem>().LocalAccountAge;
        var required = TimeSpan.FromDays(requiredDays);

        if (!Inverted)
        {
            if (accountAge >= required)
                return true;

            reason = FormattedMessage.FromMarkupPermissive(Loc.GetString(
                "role-timer-account-age-too-young",
                ("days", requiredDays)));
            return false;
        }

        if (accountAge < required)
            return true;

        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString(
            "role-timer-account-age-too-old",
            ("days", requiredDays)));
        return false;
    }
}
