using Content.Server.Power.Components;
using Content.Shared._vg.Power.Generation;
using Content.Shared.Examine;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.StepTrigger.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;

namespace Content.Server._vg.Power.Generation;

/// <summary>
/// Drives the treadmill generator. A mob running across the treadmill tile fires a
/// <see cref="StepTriggeredOffEvent"/> per step; each step burns the runner's nutrition
/// and banks a burst of power into the machine's <see cref="PowerSupplierComponent"/>.
/// The banked supply decays back to zero over the reset window, so power only flows
/// while someone keeps running. Mirrors vg13 <c>/obj/machinery/power/treadmill</c>
/// (code/modules/power/treadmill.dm:9).
/// </summary>
public sealed partial class TreadmillSystem : EntitySystem
{
    [Dependency] private HungerSystem _hunger = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    private static readonly SoundSpecifier StepSound =
        new SoundPathSpecifier("/Audio/Machines/machine_switch.ogg");

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TreadmillComponent, StepTriggeredOffEvent>(OnStep);
        SubscribeLocalEvent<TreadmillComponent, ExaminedEvent>(OnExamined);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<TreadmillComponent, PowerSupplierComponent>();
        while (query.MoveNext(out var uid, out var treadmill, out var supplier))
        {
            // Decay the banked supply toward zero so a runner who stops stops supplying.
            if (supplier.MaxSupply > 0f && treadmill.ResetInterval > 0f)
            {
                var decay = treadmill.MaxBankedPower * frameTime / treadmill.ResetInterval;
                supplier.MaxSupply = MathF.Max(0f, supplier.MaxSupply - decay);
                if (supplier.MaxSupply <= 0f)
                    SetRunning(uid, false);
            }

            // Track power produced per reset window for the examine readout.
            treadmill.WindowTimer += frameTime;
            if (treadmill.WindowTimer >= treadmill.ResetInterval)
            {
                treadmill.LastWindowPower = treadmill.WindowAccumulator;
                treadmill.WindowAccumulator = 0f;
                treadmill.WindowTimer = 0f;
            }
        }
    }

    private void OnStep(Entity<TreadmillComponent> ent, ref StepTriggeredOffEvent args)
    {
        var runner = args.Tripper;

        // Only animate, breathing mobs power the treadmill (vg13: ismob + bodytemperature).
        if (!_mobState.IsAlive(runner))
            return;

        // Burn nutrition; a runner with too little food to cover the step is "exhausted"
        // and produces nothing (vg13 burn_calories gate, treadmill.dm:67-69).
        if (TryComp<HungerComponent>(runner, out var hunger))
        {
            if (_hunger.GetHunger(hunger) <= ent.Comp.HungerCost)
            {
                _popup.PopupEntity(Loc.GetString("treadmill-exhausted"), runner, runner, PopupType.SmallCaution);
                return;
            }

            _hunger.ModifyHunger(runner, -ent.Comp.HungerCost, hunger);
        }

        // calc = StepEnergy * power_efficiency * treadmill_speed (vg13 treadmill.dm:72).
        var calc = ent.Comp.StepEnergy * ent.Comp.PowerEfficiency * GetSpeedFactor(runner);

        ent.Comp.WindowAccumulator += calc;

        if (TryComp<PowerSupplierComponent>(ent, out var supplier))
        {
            supplier.MaxSupply = MathF.Min(ent.Comp.MaxBankedPower, supplier.MaxSupply + calc);
            supplier.Enabled = true;
        }

        SetRunning(ent, true);
        _audio.PlayPvs(StepSound, ent, AudioParams.Default.WithVolume(-6f));
    }

    private void OnExamined(Entity<TreadmillComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("treadmill-examine-power",
            ("watts", (int)MathF.Round(ent.Comp.LastWindowPower))));
    }

    /// <summary>
    /// Maps the runner's movement speed to vg13's <c>treadmill_speed</c> multiplier
    /// (mob_defines.dm:123: humanoids = 1). Faster movers bank proportionally more power.
    /// </summary>
    private float GetSpeedFactor(EntityUid runner)
    {
        if (!TryComp<MovementSpeedModifierComponent>(runner, out var speed))
            return 1f;

        // Normalise against the baseline sprint speed so a default humanoid lands on 1.
        var baseline = MovementSpeedModifierComponent.DefaultBaseSprintSpeed;
        if (baseline <= 0f)
            return 1f;

        return MathF.Max(0f, speed.BaseSprintSpeed / baseline);
    }

    private void SetRunning(EntityUid uid, bool running)
    {
        _appearance.SetData(uid, TreadmillVisuals.Running, running);
    }
}
