using System;
using Content.Shared._vg.Harness;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.Server._vg.Harness;

/// <summary>
/// Executes the authoritative (server-side) scenario ops: spawning, picking up,
/// interacting, ingesting, attacking, teleporting. Visual ops
/// (frameCamera/screenshot) and waits are handled by the harness system, not here,
/// so this class is deterministic and integration-testable.
/// </summary>
public sealed class HarnessStepExecutor
{
    private readonly IEntityManager _ent;
    private readonly SharedHandsSystem _hands;
    private readonly SharedInteractionSystem _interaction;
    private readonly IngestionSystem _ingestion;
    private readonly SharedTransformSystem _xform;

    public HarnessStepExecutor(IEntityManager ent)
    {
        _ent = ent;
        _hands = ent.System<SharedHandsSystem>();
        _interaction = ent.System<SharedInteractionSystem>();
        _ingestion = ent.System<IngestionSystem>();
        _xform = ent.System<SharedTransformSystem>();
    }

    private EntityUid Resolve(string? name, HarnessRunState state)
    {
        if (string.IsNullOrEmpty(name) || name == "player" || name == "user")
            return state.User;
        if (state.Named.TryGetValue(name, out var uid))
            return uid;
        throw new ArgumentException($"unknown entity reference '{name}'");
    }

    private EntityCoordinates CoordsOf(EntityUid uid)
        => _ent.GetComponent<TransformComponent>(uid).Coordinates;

    /// <summary>Run one authoritative op. Throws on failure; caller records the result.</summary>
    public void Execute(HarnessStep step, HarnessRunState state)
    {
        switch (step.Op)
        {
            case "spawn":
            {
                if (string.IsNullOrEmpty(step.Proto))
                    throw new ArgumentException("spawn requires 'proto'");
                var uid = _ent.SpawnAtPosition(step.Proto, state.SpawnCoords);
                if (!string.IsNullOrEmpty(step.As))
                    state.Named[step.As] = uid;
                break;
            }
            case "giveToPlayer":
            case "pickup":
            {
                var target = Resolve(step.Target, state);
                if (!_hands.TryPickupAnyHand(state.User, target))
                    throw new Exception("TryPickupAnyHand returned false");
                break;
            }
            case "interact":
            {
                var verb = step.Verb ?? "InteractUsing";
                var target = Resolve(step.Target, state);
                switch (verb)
                {
                    case "InteractUsing":
                    {
                        var used = Resolve(step.Using, state);
                        if (!_interaction.InteractUsing(state.User, used, target, CoordsOf(target)))
                            throw new Exception("InteractUsing returned false");
                        break;
                    }
                    case "Activate":
                        if (!_interaction.InteractionActivate(state.User, target))
                            throw new Exception("InteractionActivate returned false");
                        break;
                    case "Attack":
                    {
                        var weapon = Resolve(step.Using, state);
                        var ev = new LightAttackEvent(
                            _ent.GetNetEntity(target),
                            _ent.GetNetEntity(weapon),
                            _ent.GetNetCoordinates(CoordsOf(target)));
                        _ent.EventBus.RaiseLocalEvent(state.User, ev);
                        break;
                    }
                    default:
                        throw new ArgumentException($"unknown verb '{verb}'");
                }
                break;
            }
            case "drink":
            {
                var ingested = Resolve(step.Target ?? step.Using, state);
                if (!_ingestion.TryIngest(state.User, ingested))
                    throw new Exception("TryIngest returned false");
                break;
            }
            case "teleportPlayer":
            {
                var target = Resolve(step.Target, state);
                _xform.SetCoordinates(state.User, CoordsOf(target));
                break;
            }
            default:
                throw new ArgumentException($"executor cannot handle op '{step.Op}'");
        }
    }
}
