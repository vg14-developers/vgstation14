using Robust.Shared.Configuration;

namespace Content.Shared._vg.CCVar;

/// <summary>
/// _vg: per-role minimum account age, in days since the server first saw the
/// account, before a player may select that role. Values mirror /vg/station13's
/// per-job <c>minimal_player_age</c>. <c>0</c> disables the gate for a role.
/// </summary>
/// <remarks>
/// Read both by <see cref="Content.Shared._vg.Roles.AccountAgeRequirement"/> (client
/// lobby UI) and by the server-side account-age system that enforces the gate
/// authoritatively. Forks add their own CVars in a separate <c>[CVarDefs]</c> file;
/// see the notice at the top of <c>Content.Shared/CCVar/CCVars.cs</c>.
/// </remarks>
[CVarDefs]
public sealed class AccountAgeCCVars
{
    public static readonly CVarDef<int> RoleAccountAgeHeadOfSecurity =
        CVarDef.Create("game.role_account_age.head_of_security", 30, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> RoleAccountAgeCaptain =
        CVarDef.Create("game.role_account_age.captain", 30, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> RoleAccountAgeStationAi =
        CVarDef.Create("game.role_account_age.station_ai", 30, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> RoleAccountAgeChiefEngineer =
        CVarDef.Create("game.role_account_age.chief_engineer", 20, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> RoleAccountAgeChiefMedicalOfficer =
        CVarDef.Create("game.role_account_age.chief_medical_officer", 20, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> RoleAccountAgeResearchDirector =
        CVarDef.Create("game.role_account_age.research_director", 20, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> RoleAccountAgeHeadOfPersonnel =
        CVarDef.Create("game.role_account_age.head_of_personnel", 20, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> RoleAccountAgeBorg =
        CVarDef.Create("game.role_account_age.borg", 10, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> RoleAccountAgeWarden =
        CVarDef.Create("game.role_account_age.warden", 7, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> RoleAccountAgeDetective =
        CVarDef.Create("game.role_account_age.detective", 7, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> RoleAccountAgeSecurityOfficer =
        CVarDef.Create("game.role_account_age.security_officer", 7, CVar.SERVER | CVar.REPLICATED);
}
