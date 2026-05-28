using System.Diagnostics.CodeAnalysis;
using Content.Shared.Preferences;
using JetBrains.Annotations;
using Robust.Shared.Configuration;
using Robust.Shared.IoC;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.Roles;

/// <summary>
/// Requires the player's account (server-side first-seen date) to be at least
/// <c>Days</c> old. The day count is read from a CCVar named by <see cref="Cvar"/>
/// so vg13 day values can be overridden in <c>_VG/</c> without editing prototypes.
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class AccountAgeRequirement : JobRequirement
{
    /// <summary>
    /// Name of the int CCVar holding the required day count. A value &lt;= 0 disables the gate.
    /// </summary>
    [DataField(required: true)]
    public string Cvar = string.Empty;

    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        TimeSpan accountAge,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        reason = new FormattedMessage();

        var cfg = IoCManager.Resolve<IConfigurationManager>();
        var requiredDays = cfg.GetCVar<int>(Cvar);
        if (requiredDays <= 0)
            return true;

        var required = TimeSpan.FromDays(requiredDays);
        var remaining = required - accountAge;

        if (!Inverted)
        {
            if (remaining <= TimeSpan.Zero)
                return true;

            reason = FormattedMessage.FromMarkupPermissive(Loc.GetString(
                "role-timer-account-age-too-young",
                ("days", requiredDays)));
            return false;
        }

        if (remaining > TimeSpan.Zero)
            return true;

        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString(
            "role-timer-account-age-too-old",
            ("days", requiredDays)));
        return false;
    }
}
