using System.Numerics;
using Content.Shared._vg.CCVar;
using Content.Shared._vg.Movement.Components;
using Content.Shared.Maps;
using Content.Shared.Movement.Components;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;

namespace Content.Shared.Movement.Systems;

// /vg/13-style tile-locked movement (port of vgstation13.5 #16/#17 prior art). Lives in _vg/
// as an additive partial of the upstream SharedMoverController. The upstream file calls into
// HandleTileMovement once per HandleMobMovement tick when the entity carries a
// TileMovementComponent.
public abstract partial class SharedMoverController
{
    // Step length used by NPC slide seeding before snap. Just under one full tile so the floor()
    // in SnapCoordinatesToTile lands on the adjacent tile centre regardless of float jitter.
    private const float TileSlideSeedStep = 0.97f;

    // Floor on CurrentSlideSpeed for the safeSpeed divisor in ShouldEndSlide. Prevents a divide
    // explosion if a speed modifier ever drops below zero or exactly to zero mid-slide.
    private const float TileSlideMinSafeSpeed = 0.01f;

    // Padding factor on the expected slide duration before key release can early-terminate.
    // 1.05x gives a sub-tick grace so a tap-and-hold doesn't terminate before any visible motion.
    private const float TileSlideMinPressedTimePadding = 1.05f;

    // Absolute upper bound on minPressedTime (seconds). Guards against pathological tiny speeds
    // producing huge time budgets — beyond 20s, no human is "still holding the key from earlier".
    private const float TileSlideMinPressedTimeCap = 20f;

    // No-progress tolerance is a fraction of DestinationTolerance — the body must move less than
    // a third of the snap-tolerance distance per tick to be considered wedged.
    private const float TileSlideNoProgressDivisor = 3f;

    [Dependency] protected EntityQuery<TileMovementComponent> TileMovementQuery = default!;

    /// <summary>
    /// Snaps a local-grid position to the centre of the tile it occupies. Public so NPC steering
    /// can pre-compute destination tiles.
    /// </summary>
    public static Vector2 SnapCoordinatesToTile(Vector2 input)
    {
        return new Vector2(MathF.Floor(input.X) + 0.5f, MathF.Floor(input.Y) + 0.5f);
    }

    /// <summary>
    /// Collapses a movement direction to a single cardinal axis, dropping the vertical component
    /// when both axes are non-zero (horizontal priority — the same rule
    /// <see cref="DirVecForButtons"/> uses when diagonal movement is globally disabled). Cardinal
    /// and zero inputs are returned unchanged. Used to forbid diagonal tile slides for players
    /// when the <c>game.tile_movement_diagonal</c> CVar is off.
    /// </summary>
    public static Vector2 CollapseToCardinal(Vector2 direction)
    {
        if (direction.X != 0f && direction.Y != 0f)
            return new Vector2(MathF.Sign(direction.X), 0f);
        return direction;
    }

    /// <summary>
    /// Runs one tick of tile-locked movement. Returns true if the entity is tile-movement-controlled
    /// and the upstream free-movement branch should be skipped for this tick.
    /// </summary>
    protected bool HandleTileMovement(
        EntityUid uid,
        InputMoverComponent mover,
        TransformComponent xform,
        PhysicsComponent physics,
        ContentTileDefinition? tileDef,
        MovementRelayTargetComponent? relayTarget)
    {
        if (!TileMovementQuery.TryGetComponent(uid, out var tileMovement))
            return false;

        // _vg: master switch. When tile movement is disabled server-side, end any in-progress
        // slide cleanly (snap to centre + zero velocity) and fall through to upstream free
        // movement for every mob, players and NPCs alike.
        if (!_configManager.GetCVar(TileMovementCCVars.TileMovement))
        {
            if (tileMovement.SlideActive)
                EndSlide(uid, tileMovement, mover);
            return false;
        }

        // Tile slides need a grid parent — a non-grid parent (locker, map root) has no tile
        // coordinate system. Fall through to the upstream branch in that case.
        if (xform.GridUid == null)
            return false;

        // If we've changed parent (e.g. cross-grid traversal) while sliding, the stored Origin
        // and Destination are in the OLD parent's frame and would drive the body to garbage
        // coordinates. Drop the slide so the next tick starts fresh.
        if (tileMovement.SlideActive && tileMovement.Origin.EntityId != xform.ParentUid)
        {
            EndSlide(uid, tileMovement, mover);
        }

        // Read intent directly from currently-held buttons rather than GetVelocityInput. Sub-tick
        // accumulators can briefly carry the *previous* direction into the tick where a key was
        // released — fine for upstream free movement (it just nudges velocity for one tick), but
        // catastrophic here because a fractional sub-tick value commits us to a full-tile slide.
        // Especially relevant on the tick we transition from buckled-and-can't-move back to
        // mobile, when an East key-release accumulator was queued while CanMove was still false.
        var immediateDir = DirVecForButtons(mover.HeldMoveButtons);

        // _vg: forbid diagonal tile slides for players when disabled server-side. NPC slides are
        // seeded through TryQueueTileSlide (HeldMoveButtons == None there, so immediateDir is
        // zero), so collapsing here only ever shapes player input — NPCs keep their diagonals.
        if (!_configManager.GetCVar(TileMovementCCVars.TileMovementDiagonal))
            immediateDir = CollapseToCardinal(immediateDir);

        var moveSpeedComponent = ModifierQuery.CompOrNull(uid);
        var walkSpeed = moveSpeedComponent?.CurrentWalkSpeed ?? MovementSpeedModifierComponent.DefaultBaseWalkSpeed;
        var sprintSpeed = moveSpeedComponent?.CurrentSprintSpeed ?? MovementSpeedModifierComponent.DefaultBaseSprintSpeed;
        var movementSpeed = mover.Sprinting ? sprintSpeed : walkSpeed;
        var total = immediateDir * movementSpeed;

        // Keep WishDir in sync so external consumers (conveyors, etc.) see the right intent.
        SetWishDir((uid, mover), total);

        // Nothing to do when the mob is stationary and not mid-slide. Match upstream's friction
        // pass by clearing residual velocity — otherwise a body that exited a slide (or had
        // velocity from before tile movement took over, e.g. just after unbuckling) keeps
        // drifting since we skip the upstream Friction call by returning early.
        if (total == Vector2.Zero && !tileMovement.SlideActive)
        {
            if (physics.LinearVelocity != Vector2.Zero)
                PhysicsSystem.SetLinearVelocity(uid, Vector2.Zero, body: physics);
            if (physics.AngularVelocity != 0f)
                PhysicsSystem.SetAngularVelocity(uid, 0f, body: physics);
            return true;
        }

        UpdateRotation(uid, mover, xform, tileMovement, total);

        if (tileMovement.SlideActive)
        {
            if (ShouldEndSlide(mover.HeldMoveButtons, xform, tileMovement))
            {
                EndSlide(uid, tileMovement, mover);
                if (total != Vector2.Zero)
                {
                    StartSlide(uid, tileMovement, mover, total, movementSpeed);
                    PlayTileFootstep(uid, mover, xform, tileDef, relayTarget);
                }
            }
            else
            {
                ApplySlideVelocity(uid, physics, tileMovement, xform);
            }
        }
        else if (total != Vector2.Zero)
        {
            StartSlide(uid, tileMovement, mover, total, movementSpeed);
            ApplySlideVelocity(uid, physics, tileMovement, xform);
            PlayTileFootstep(uid, mover, xform, tileDef, relayTarget);
        }

        tileMovement.LastTickLocalCoordinates = xform.LocalPosition;
        Dirty(uid, tileMovement);
        return true;
    }

    /// <summary>
    /// Emits one footstep per started slide. Free movement plays footsteps based on accumulated
    /// distance; tile-locked movement has natural per-tile cadence so we just trigger once on
    /// each slide start.
    /// </summary>
    private void PlayTileFootstep(
        EntityUid uid,
        InputMoverComponent mover,
        TransformComponent xform,
        ContentTileDefinition? tileDef,
        MovementRelayTargetComponent? relayTarget)
    {
        if (!MobMoverQuery.TryGetComponent(uid, out var mobMover))
            return;
        if (!TryGetSound(false, uid, mover, mobMover, xform, out var sound, tileDef: tileDef))
            return;

        var soundModifier = mover.Sprinting
            ? InputMoverComponent.SprintingSoundModifier
            : InputMoverComponent.WalkingSoundModifier;
        var audioParams = sound.Params
            .WithVolume(sound.Params.Volume + soundModifier)
            .WithVariation(sound.Params.Variation ?? mobMover.FootstepVariation);
        _audio.PlayPredicted(sound, uid, relayTarget?.Source ?? uid, audioParams);
    }

    /// <summary>
    /// Snap rotation to the parent grid while idle; lerp toward the slide direction while moving.
    /// Mirrors the visual handling in upstream HandleMobMovement but works off the slide vector
    /// rather than the per-tick wish direction.
    /// </summary>
    private void UpdateRotation(
        EntityUid uid,
        InputMoverComponent mover,
        TransformComponent xform,
        TileMovementComponent tileMovement,
        Vector2 total)
    {
        if (NoRotateQuery.HasComponent(uid))
            return;

        if (!tileMovement.SlideActive)
        {
            if (total == Vector2.Zero)
                return;

            var parentRotation = GetParentGridAngle(mover);
            var worldTotal = _relativeMovement ? parentRotation.RotateVec(total) : total;
            var worldRot = _transform.GetWorldRotation(xform);
            _transform.SetLocalRotation(uid, xform.LocalRotation + worldTotal.ToWorldAngle() - worldRot, xform);
        }
        else if (TryComp(mover.RelativeEntity, out TransformComponent? rel))
        {
            var delta = tileMovement.Destination - tileMovement.Origin.Position;
            if (delta == Vector2.Zero)
                return;
            var worldRot = _transform.GetWorldRotation(rel).RotateVec(delta).ToWorldAngle();
            _transform.SetWorldRotation(uid, worldRot);
        }
    }

    /// <summary>
    /// Public hook for NPC steering: seed a tile slide toward the supplied local direction. The
    /// caller is responsible for confirming the entity is grounded and not weightless. Returns
    /// true if a new slide was queued; returns false if a slide is already active or the
    /// direction is zero.
    /// </summary>
    public bool TryQueueTileSlide(EntityUid uid, Vector2 localDirection)
    {
        if (!TileMovementQuery.TryGetComponent(uid, out var tileMovement))
            return false;
        // _vg: master switch — NPC steering falls back to upstream free movement when disabled.
        if (!_configManager.GetCVar(TileMovementCCVars.TileMovement))
            return false;
        if (tileMovement.SlideActive || localDirection == Vector2.Zero)
            return false;
        if (!XformQuery.TryGetComponent(uid, out var xform))
            return false;
        if (!xform.ParentUid.IsValid())
            return false;
        if (!MoverQuery.TryGetComponent(uid, out var mover))
            return false;

        // Step just under one unit along the requested direction; SnapCoordinatesToTile then
        // rounds down to the adjacent tile centre. Slide is then driven by HandleTileMovement
        // on the next physics tick — NPCs that go weightless mid-tick safely no-op there.
        // NPCs always slide at sprint speed.
        var moveSpeedComponent = ModifierQuery.CompOrNull(uid);
        var sprintSpeed = moveSpeedComponent?.CurrentSprintSpeed ?? MovementSpeedModifierComponent.DefaultBaseSprintSpeed;

        var targetLocation = xform.LocalPosition + localDirection.Normalized() * TileSlideSeedStep;
        tileMovement.SlideActive = true;
        tileMovement.Origin = new EntityCoordinates(xform.ParentUid, xform.LocalPosition);
        tileMovement.Destination = SnapCoordinatesToTile(targetLocation);
        tileMovement.MovementKeyInitialDownTime = Timing.CurTime;
        tileMovement.CurrentSlideMoveButtons = MoveButtons.None;
        tileMovement.LastTickLocalCoordinates = xform.LocalPosition;
        tileMovement.CurrentSlideSpeed = sprintSpeed;
        Dirty(uid, tileMovement);

        // NPCs reach this path without ever using the regular InputMover sub-tick accumulators
        // and shouldn't be driving free-movement velocity in parallel with this slide. Clear so
        // upstream HandleMobMovement (if ever re-entered before the next slide tick) sees a
        // clean tick.
        mover.CurTickWalkMovement = Vector2.Zero;
        mover.CurTickSprintMovement = Vector2.Zero;
        mover.LastInputTick = Timing.CurTick;
        mover.LastInputSubTick = ushort.MaxValue;
        return true;
    }

    private void StartSlide(
        EntityUid uid,
        TileMovementComponent tileMovement,
        InputMoverComponent mover,
        Vector2 total,
        float movementSpeed)
    {
        var xform = Transform(uid);
        var localPosition = xform.LocalPosition;
        var dir = Angle.FromWorldVec(total).GetDir();
        var offset = dir.ToIntVec();

        tileMovement.Origin = new EntityCoordinates(xform.ParentUid, localPosition);
        tileMovement.Destination = localPosition + offset;
        // Reset the min-hold timer per tile slide. /vg/13 behavior: each tile slide carries its
        // own minimum-press budget — tap-to-tap doesn't accumulate.
        tileMovement.MovementKeyInitialDownTime = Timing.CurTime;
        tileMovement.SlideActive = true;
        tileMovement.CurrentSlideMoveButtons = mover.HeldMoveButtons;
        tileMovement.LastTickLocalCoordinates = localPosition;
        tileMovement.CurrentSlideSpeed = movementSpeed;
        tileMovement.BlockedThisSlide = false;
    }

    private void ApplySlideVelocity(
        EntityUid uid,
        PhysicsComponent physics,
        TileMovementComponent tileMovement,
        TransformComponent xform)
    {
        var movementVelocity = tileMovement.Destination - xform.LocalPosition;
        if (movementVelocity == Vector2.Zero)
        {
            PhysicsSystem.SetLinearVelocity(uid, Vector2.Zero, body: physics);
            PhysicsSystem.SetAngularVelocity(uid, 0, body: physics);
            return;
        }

        var speed = tileMovement.CurrentSlideSpeed > 0f
            ? tileMovement.CurrentSlideSpeed
            : MovementSpeedModifierComponent.DefaultBaseSprintSpeed;

        // Clamp the per-tick velocity so we never overshoot the destination — at sprint speed
        // (~4.5 m/s) and 30 Hz a tick covers ~0.15 m, larger than the 0.05 tolerance. Without
        // this clamp the final slide tick can shoot past the centre, flip sign, and produce a
        // visible reverse-jitter before EqualsApprox catches up.
        var distanceRemaining = movementVelocity.Length();
        var tickSeconds = (float)Timing.TickPeriod.TotalSeconds;
        var stepThisTick = speed * tickSeconds;
        if (stepThisTick > distanceRemaining)
            speed = distanceRemaining / Math.Max(tickSeconds, 1e-6f);

        movementVelocity = movementVelocity.Normalized() * speed;
        var parentRotation = GetParentGridAngle(MoverQuery.GetComponent(uid));
        movementVelocity = parentRotation.RotateVec(movementVelocity);
        PhysicsSystem.SetLinearVelocity(uid, movementVelocity, body: physics);
        PhysicsSystem.SetAngularVelocity(uid, 0, body: physics);
    }

    private bool ShouldEndSlide(
        MoveButtons pressedButtons,
        TransformComponent xform,
        TileMovementComponent tileMovement)
    {
        var reachedDestination = xform.LocalPosition.EqualsApprox(tileMovement.Destination, tileMovement.DestinationTolerance);

        var distanceToDestination = (tileMovement.Destination - tileMovement.Origin.Position).Length();
        var safeSpeed = Math.Max(tileMovement.CurrentSlideSpeed, TileSlideMinSafeSpeed);
        var minPressedTime = Math.Min(TileSlideMinPressedTimePadding / safeSpeed * distanceToDestination, TileSlideMinPressedTimeCap);

        var stoppedPressing = pressedButtons != tileMovement.CurrentSlideMoveButtons;
        var initialDown = tileMovement.MovementKeyInitialDownTime ?? Timing.CurTime;
        var elapsed = Timing.CurTime - initialDown;
        var minDurationPassed = elapsed >= TimeSpan.FromSeconds(minPressedTime);

        // A slide's first tick has not been integrated by physics yet, so the body legitimately
        // still sits at its origin — comparing "this tick" against "last tick" then reports a
        // false no-progress and wrongly latches BlockedThisSlide on a mob that is moving freely.
        // (The same fires for NPC slides seeded via TryQueueTileSlide, which queue without
        // applying velocity.) A spurious latch defeats the per-tile minimum-press commit: a key
        // release before the tile is reached ends the slide early, and the snap-to-nearest-centre
        // then jumps the body *backward* to the origin tile — the visible rubberband. Only trust
        // the detector once the slide has had a full tick to move at least one physics step; a mob
        // genuinely wedged against a wall still latches a tick later, well inside the hard cap.
        var slideHasHadTimeToMove = elapsed > Timing.TickPeriod;
        var noProgress = slideHasHadTimeToMove &&
                         tileMovement.LastTickLocalCoordinates != null &&
                         xform.LocalPosition.EqualsApprox(tileMovement.LastTickLocalCoordinates.Value, tileMovement.DestinationTolerance / TileSlideNoProgressDivisor);
        if (noProgress)
            tileMovement.BlockedThisSlide = true;
        var hardDurationLimitPassed = elapsed >= TimeSpan.FromSeconds(minPressedTime) * tileMovement.HardDurationLimitMultiplier;

        // BlockedThisSlide latches the moment noProgress first trips. Without it, a key release
        // on the same tick the body resumes a tiny shove east (after a hardDuration-restart loop
        // against a wall) leaves the slide active for another 2-3 ticks until noProgress trips
        // *again* — and the deferred snap then jumps the mob by ~0.35 tiles, cancelling any
        // doAfter (climb, etc.) the player started immediately after bumping the obstacle.
        return reachedDestination
               || (stoppedPressing && (minDurationPassed || noProgress || tileMovement.BlockedThisSlide))
               || hardDurationLimitPassed;
    }

    private void EndSlide(
        EntityUid uid,
        TileMovementComponent tileMovement,
        InputMoverComponent mover)
    {
        tileMovement.SlideActive = false;
        tileMovement.MovementKeyInitialDownTime = null;
        tileMovement.LastTickLocalCoordinates = null;
        if (PhysicsQuery.TryComp(uid, out var physics))
        {
            PhysicsSystem.SetLinearVelocity(uid, Vector2.Zero, body: physics);
            PhysicsSystem.SetAngularVelocity(uid, 0, body: physics);
        }
        ForceSnapToTile(uid);
    }

    /// <summary>
    /// Instantly snaps an entity to the centre of the tile it stands on. Snaps via the entity's
    /// direct parent (grid or map) rather than <see cref="InputMoverComponent.RelativeEntity"/>,
    /// which is updated lazily and can briefly be null right after a grid traversal.
    /// </summary>
    private void ForceSnapToTile(EntityUid uid)
    {
        if (!XformQuery.TryGetComponent(uid, out var xform))
            return;
        if (!xform.ParentUid.IsValid())
            return;

        var snapped = SnapCoordinatesToTile(xform.LocalPosition);
        if (xform.LocalPosition.EqualsApprox(snapped))
            return;

        _transform.SetLocalPosition(uid, snapped, xform);

        if (PhysicsQuery.TryComp(uid, out var physics))
            PhysicsSystem.WakeBody(uid, body: physics);
    }
}
