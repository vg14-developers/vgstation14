using System.Linq;
using Content.Shared._vg.MassMedia;
using Content.Shared.Access.Systems;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;

namespace Content.Server._vg.MassMedia;

/// <summary>
/// Server-side system bridging the newscaster BUI to the station feed-network.
/// Ports vg13 newscaster screen model (newscaster.dm:5-26) and capability-gating
/// (newscaster.dm:148-161).
/// </summary>
public sealed partial class NewscasterSystem : EntitySystem
{
    [Dependency] private readonly FeedNetworkSystem _feed = default!;
    [Dependency] private readonly AccessReaderSystem _access = default!;
    [Dependency] private readonly UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        Subs.BuiEvents<NewscasterComponent>(NewscasterUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnUiOpened);
        });
    }

    private void OnUiOpened(Entity<NewscasterComponent> ent, ref BoundUIOpenedEvent args)
    {
        _ui.SetUiState(ent.Owner, NewscasterUiKey.Key, BuildState(ent, args.Actor));
    }

    /// <summary>Re-push state to all open viewers of this caster.</summary>
    public void UpdateUi(Entity<NewscasterComponent> ent)
    {
        if (!_ui.HasUi(ent.Owner, NewscasterUiKey.Key))
            return;
        // Use the entity owner as the "user" fallback for broadcast refreshes; per-actor flags are
        // recomputed on open. For simplicity re-push with no privileged flags here; message handlers
        // that need actor context call BuildState(ent, actor) directly.
        _ui.SetUiState(ent.Owner, NewscasterUiKey.Key, BuildState(ent, ent.Owner));
    }

    /// <summary>Build the BUI state: the station's channels plus the opening user's capabilities.</summary>
    public NewscasterBoundUserInterfaceState BuildState(Entity<NewscasterComponent> ent, EntityUid user)
    {
        StationFeedNetworkComponent? network = null;
        var channels = _feed.TryGetNetwork(ent.Owner, out network, out _)
            ? network!.Channels.ToArray()
            : System.Array.Empty<FeedChannel>();

        var canCensor = UserHasAccess(user, "Command");
        var canDNotice = canCensor;
        var canWanted = ent.Comp.SecurityUnit && UserHasAccess(user, "Security");

        return new NewscasterBoundUserInterfaceState(channels, canCensor, canDNotice, canWanted,
            ent.Comp.SecurityUnit, ent.Comp.PaperRemaining, network?.Wanted);
    }

    /// <summary>
    /// Whether the user carries the given access level (e.g. via ID card).
    /// Uses <see cref="AccessReaderSystem.FindAccessTags"/> which returns
    /// <see cref="ICollection{ProtoId{AccessLevelPrototype}}"/>; <see cref="ProtoId{T}"/>
    /// has an implicit conversion from string so equality comparison is straightforward.
    /// vg13 access gating (newscaster.dm:148-161).
    /// </summary>
    public bool UserHasAccess(EntityUid user, string accessLevel)
    {
        return _access.FindAccessTags(user).Any(t => t.Id == accessLevel);
    }
}
