using System.Threading;
using System.Threading.Tasks;
using Content.Server.Database;
using Content.Server.GameTicking.Events;
using Content.Server.Station.Events;
using Content.Shared._VG.Players.AccountAge;
using Content.Shared._VG.Roles;
using Content.Shared.CCVar;
using Content.Shared.Roles;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._VG.Players.AccountAge;

/// <summary>
/// _VG: server half of the account-age role gate. Authoritatively enforces the
/// per-role minimum account age (see <see cref="AccountAgeCCVars"/>) by subscribing
/// to the same job-candidate events upstream's whitelist/playtime gates use, and
/// pushes the local account age to the client so the lobby UI can pre-gate.
/// </summary>
/// <remarks>
/// Fully additive: it reads the gated-role mapping from each job's own
/// <see cref="AccountAgeRequirement"/> in YAML, so the curated prototypes remain the
/// single source of truth. Respects <see cref="CCVars.GameRoleTimers"/> so it
/// toggles together with upstream role timers (the client gate does the same).
/// </remarks>
public sealed class AccountAgeSystem : SharedAccountAgeSystem
{
    [Dependency] private readonly IConfigurationManager _config = default!;
    [Dependency] private readonly IServerDbManager _db = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;
    [Dependency] private readonly SharedRoleSystem _roles = default!;
    [Dependency] private readonly UserDbDataManager _userDb = default!;

    private readonly Dictionary<NetUserId, DateTimeOffset> _firstSeen = new();

    public override void Initialize()
    {
        base.Initialize();

        _userDb.AddOnLoadPlayer(OnLoadPlayer);
        _userDb.AddOnFinishLoad(OnFinishLoad);
        _userDb.AddOnPlayerDisconnect(OnDisconnect);

        SubscribeLocalEvent<StationJobsGetCandidatesEvent>(OnStationJobsGetCandidates);
        SubscribeLocalEvent<IsRoleAllowedEvent>(OnIsRoleAllowed);
        SubscribeLocalEvent<GetDisallowedJobsEvent>(OnGetDisallowedJobs);
    }

    private async Task OnLoadPlayer(ICommonSession player, CancellationToken cancel)
    {
        var record = await _db.GetPlayerRecordByUserId(player.UserId, cancel);
        cancel.ThrowIfCancellationRequested();
        // No record means we've never seen this user before — treat them as brand-new.
        _firstSeen[player.UserId] = record?.FirstSeenTime ?? DateTimeOffset.UtcNow;
    }

    private void OnFinishLoad(ICommonSession player)
    {
        RaiseNetworkEvent(new AccountAgeMessage { AccountAge = GetAccountAge(player.UserId) }, player.Channel);
    }

    private void OnDisconnect(ICommonSession player)
    {
        _firstSeen.Remove(player.UserId);
    }

    /// <summary>
    /// Time since the account was first seen by the server, or <see cref="TimeSpan.Zero"/>
    /// if it hasn't been loaded yet.
    /// </summary>
    public TimeSpan GetAccountAge(NetUserId user)
    {
        return _firstSeen.TryGetValue(user, out var firstSeen)
            ? DateTimeOffset.UtcNow - firstSeen
            : TimeSpan.Zero;
    }

    /// <summary>
    /// Returns false if the player's account is too young (or too old, if inverted)
    /// for any <see cref="AccountAgeRequirement"/> the job carries.
    /// </summary>
    private bool IsAllowed(NetUserId user, ProtoId<JobPrototype> jobId)
    {
        if (!_config.GetCVar(CCVars.GameRoleTimers))
            return true;

        if (!_prototypes.Resolve(jobId, out var job))
            return true;

        var requirements = _roles.GetRoleRequirements(job);
        if (requirements is null)
            return true;

        var accountAge = GetAccountAge(user);

        foreach (var requirement in requirements)
        {
            if (requirement is not AccountAgeRequirement ageReq)
                continue;

            var requiredDays = _config.GetCVar<int>(ageReq.Cvar);
            if (requiredDays <= 0)
                continue;

            var required = TimeSpan.FromDays(requiredDays);
            var met = ageReq.Inverted ? accountAge < required : accountAge >= required;
            if (!met)
                return false;
        }

        return true;
    }

    private void OnStationJobsGetCandidates(ref StationJobsGetCandidatesEvent ev)
    {
        for (var i = ev.Jobs.Count - 1; i >= 0; i--)
        {
            if (!IsAllowed(ev.Player, ev.Jobs[i]))
                ev.Jobs.RemoveSwap(i);
        }
    }

    private void OnIsRoleAllowed(ref IsRoleAllowedEvent ev)
    {
        if (ev.Jobs is null)
            return;

        foreach (var job in ev.Jobs)
        {
            if (!IsAllowed(ev.Player.UserId, job))
                ev.Cancelled = true;
        }
    }

    private void OnGetDisallowedJobs(ref GetDisallowedJobsEvent ev)
    {
        foreach (var job in _prototypes.EnumeratePrototypes<JobPrototype>())
        {
            if (!IsAllowed(ev.Player.UserId, job.ID))
                ev.Jobs.Add(job.ID);
        }
    }
}
