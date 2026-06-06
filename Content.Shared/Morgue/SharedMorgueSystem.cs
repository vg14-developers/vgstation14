using Content.Shared.Ghost;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Storage.Components;
using Content.Shared.Examine;
using Content.Shared.Morgue.Components;
using Robust.Shared.Player;

namespace Content.Shared.Morgue;

public abstract partial class SharedMorgueSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private ISharedPlayerManager _player = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MorgueComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<MorgueComponent, StorageAfterCloseEvent>(OnClosed);
        SubscribeLocalEvent<MorgueComponent, StorageAfterOpenEvent>(OnOpened);
    }

    /// <summary>
    /// Handles the examination text for looking at a morgue.
    /// </summary>
    private void OnExamine(Entity<MorgueComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        _appearance.TryGetData<MorgueContents>(ent.Owner, MorgueVisuals.Contents, out var contents);

        var text = contents switch
        {
            MorgueContents.HasSoul => "morgue-entity-storage-component-on-examine-details-body-has-soul",
            MorgueContents.HasRevivable => "morgue-entity-storage-component-on-examine-details-body-revivable",
            MorgueContents.HasContents => "morgue-entity-storage-component-on-examine-details-has-contents",
            MorgueContents.HasMob => "morgue-entity-storage-component-on-examine-details-body-has-no-soul",
            _ => "morgue-entity-storage-component-on-examine-details-empty"
        };

        args.PushMarkup(Loc.GetString(text));
    }

    private void OnClosed(Entity<MorgueComponent> ent, ref StorageAfterCloseEvent args)
    {
        CheckContents(ent.Owner, ent.Comp);
    }

    private void OnOpened(Entity<MorgueComponent> ent, ref StorageAfterOpenEvent args)
    {
        CheckContents(ent.Owner, ent.Comp);
    }

    /// <summary>
    /// Updates data in case something died/got deleted in the morgue.
    /// </summary>
    public void CheckContents(EntityUid uid, MorgueComponent? morgue = null, EntityStorageComponent? storage = null, AppearanceComponent? app = null)
    {
        if (!Resolve(uid, ref morgue, ref storage, ref app))
            return;

        if (storage.Contents.ContainedEntities.Count == 0)
        {
            _appearance.SetData(uid, MorgueVisuals.Contents, MorgueContents.Empty, app);
            return;
        }

        var hasMob = false;
        var hasRevivable = false;

        foreach (var ent in storage.Contents.ContainedEntities)
        {
            if (!hasMob && HasComp<MobStateComponent>(ent))
                hasMob = true;

            // vgstation13 morgue4: the player is present in the body. morgue.dm:43-45
            if (HasComp<ActorComponent>(ent))
            {
                _appearance.SetData(uid, MorgueVisuals.Contents, MorgueContents.HasSoul, app);
                return;
            }

            // vgstation13 morgue5: dead body with no client, but the player is online as a
            // ghost and can still re-enter the corpse ("potential clone candidate"). morgue.dm:46-55
            if (!hasRevivable && IsRevivable(ent))
                hasRevivable = true;
        }

        var contents = hasRevivable
            ? MorgueContents.HasRevivable
            : hasMob
                ? MorgueContents.HasMob
                : MorgueContents.HasContents;

        _appearance.SetData(uid, MorgueVisuals.Contents, contents, app);
    }

    /// <summary>
    /// Mirrors vgstation13's <c>mind_can_reenter</c> (mind.dm:709) as used by the morgue's morgue5
    /// state: the body's player is online but has ghosted out, and that ghost can still return to
    /// the corpse. Such a body is shown as a revivable clone candidate.
    /// </summary>
    private bool IsRevivable(EntityUid body)
    {
        // Must have a mind whose player is currently connected (vg13: ghost has a client).
        if (!TryComp<MindContainerComponent>(body, out var container) || container.Mind is not { } mindId)
            return false;

        if (!TryComp<MindComponent>(mindId, out var mind) || mind.UserId is not { } userId)
            return false;

        if (!_player.TryGetSessionById(userId, out var session))
            return false;

        // The player must currently be a ghost (otherwise they would be in the body and counted as
        // HasSoul above) and that ghost must be allowed to re-enter the corpse — vg13 can_reenter_corpse.
        if (session.AttachedEntity is not { } attached || !TryComp<GhostComponent>(attached, out var ghost))
            return false;

        return ghost.CanReturnToBody && mind.OwnedEntity == body;
    }
}
