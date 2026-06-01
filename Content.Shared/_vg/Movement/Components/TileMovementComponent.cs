using System.Numerics;
using Content.Shared.Movement.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Map;

namespace Content.Shared._vg.Movement.Components;

/// <summary>
/// Attaching this to an entity with an <see cref="Content.Shared.Movement.Components.InputMoverComponent"/>
/// switches it to /vg/13-style tile-locked movement. The mob slides one tile at a time toward
/// a queued destination instead of free-floating between tile centres.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class TileMovementComponent : Component
{
    [AutoNetworkedField]
    public bool SlideActive;

    /// <summary>
    /// Wall-clock time at which the current tile slide began. ShouldEndSlide compares against
    /// this to enforce a per-tile minimum-hold budget — until that elapses, a key release alone
    /// won't end the slide (preventing tap-and-release stutter). Reset per slide; not
    /// accumulated across consecutive tiles.
    /// </summary>
    [AutoNetworkedField]
    public TimeSpan? MovementKeyInitialDownTime;

    /// <summary>
    /// Coordinates from which the current slide first began.
    /// </summary>
    [AutoNetworkedField]
    public EntityCoordinates Origin;

    /// <summary>
    /// Local-grid coordinates of the destination tile centre.
    /// </summary>
    [AutoNetworkedField]
    public Vector2 Destination;

    /// <summary>
    /// Move buttons that were active at the moment this slide started. Used to detect a key
    /// release that should end the slide.
    /// </summary>
    [AutoNetworkedField]
    public MoveButtons CurrentSlideMoveButtons;

    /// <summary>
    /// Local position at the end of the previous tick. Used by the no-progress detector that
    /// terminates a slide when the entity has been pinned against a wall.
    /// </summary>
    [AutoNetworkedField]
    public Vector2? LastTickLocalCoordinates;

    /// <summary>
    /// Latches true the first tick a slide is detected as making no progress (pinned against
    /// geometry). Lets the key-release path end the slide on the same tick the player lifts the
    /// button — otherwise the slide stays active until noProgress trips a second time, and the
    /// deferred snap-to-tile cancels any doAfter (e.g. climbing the obstacle they just bumped
    /// into) that started in the meantime.
    /// </summary>
    [AutoNetworkedField]
    public bool BlockedThisSlide;

    /// <summary>
    /// Slide speed used by the kinematic body while a tile slide is in progress. Set at slide
    /// start from <see cref="MovementSpeedModifierComponent"/> (walk or sprint depending on
    /// which the held input maps to), so the per-tile time and downstream physics consumers
    /// (slip-trigger, friction events) see the same magnitude they would for free movement.
    /// </summary>
    [AutoNetworkedField]
    public float CurrentSlideSpeed;

    /// <summary>
    /// Per-tile distance tolerance for declaring the slide complete.
    /// </summary>
    [DataField]
    public float DestinationTolerance = 0.05f;

    /// <summary>
    /// Hard upper bound on how long a single tile slide may run before being force-ended,
    /// expressed as a multiplier on the expected slide duration. Prevents runaway loops where
    /// the mob is wedged on geometry that physics keeps un-clipping.
    /// </summary>
    [DataField]
    public float HardDurationLimitMultiplier = 3f;
}
