using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;
using Content.Shared.Wires;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Utility;

namespace Content.Shared._vg.Plumbing;

/// <summary>
/// Shared shower logic: toggling the water on/off, cycling the wrench-adjustable
/// water-temperature valve (gated behind an open maintenance panel), examine
/// strings, and the on/off visual state.
///
/// The per-tick wash + body-temperature effect runs server-side in
/// <c>Content.Server._vg.Plumbing.ShowerSystem</c>.
///
/// Ports vg13 /obj/machinery/shower (code/game/objects/structures/watercloset.dm:330).
/// </summary>
public abstract partial class SharedShowerSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private SharedWiresSystem _wires = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ShowerComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<ShowerComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<ShowerComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<ShowerComponent, ShowerValveDoAfterEvent>(OnValveDoAfter);
        SubscribeLocalEvent<ShowerComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<ShowerComponent, ComponentStartup>(OnStartup);
    }

    private void OnStartup(Entity<ShowerComponent> ent, ref ComponentStartup args)
    {
        UpdateVisuals(ent);
    }

    private void OnActivate(Entity<ShowerComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;
        Toggle(ent, args.User);
    }

    private void OnGetVerbs(Entity<ShowerComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        var user = args.User;
        AlternativeVerb verb = new()
        {
            Act = () => Toggle(ent, user),
            Text = ent.Comp.On
                ? Loc.GetString("shower-verb-turn-off")
                : Loc.GetString("shower-verb-turn-on"),
            Icon = new SpriteSpecifier.Texture(
                new ResPath("/Textures/Interface/VerbIcons/zap.svg.192dpi.png")),
        };
        args.Verbs.Add(verb);
    }

    /// <summary>
    /// Toggles the shower's water on/off. vg13 on = !on (watercloset.dm:389).
    /// </summary>
    public void Toggle(Entity<ShowerComponent> ent, EntityUid? user = null)
    {
        ent.Comp.On = !ent.Comp.On;
        ent.Comp.Accumulator = 0f;
        Dirty(ent);

        _audio.PlayPredicted(ent.Comp.ToggleSound, ent, user);
        UpdateVisuals(ent);

        var msg = ent.Comp.On ? "shower-turned-on" : "shower-turned-off";
        if (user != null)
            _popup.PopupClient(Loc.GetString(msg, ("shower", ent.Owner)), ent, user.Value);
    }

    private void OnInteractUsing(Entity<ShowerComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        // vg13 gates the wrench valve-adjust behind the open maintenance panel
        // (panel_open, watercloset.dm:411). The SS14 equivalent is the wires
        // panel — screwdriver to open, then wrench the valve.
        if (!_tool.HasQuality(args.Used, ent.Comp.ValveTool))
            return;

        if (!_wires.IsPanelOpen(ent.Owner))
        {
            _popup.PopupClient(Loc.GetString("shower-panel-closed", ("shower", ent.Owner)), ent, args.User);
            args.Handled = true;
            return;
        }

        // vg13 do_after(user, src, 50) (watercloset.dm:413).
        args.Handled = _tool.UseTool(
            args.Used,
            args.User,
            ent.Owner,
            ent.Comp.ValveAdjustDelay,
            ent.Comp.ValveTool,
            new ShowerValveDoAfterEvent());
    }

    private void OnValveDoAfter(Entity<ShowerComponent> ent, ref ShowerValveDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        CycleWaterTemp(ent);

        _popup.PopupClient(
            Loc.GetString("shower-valve-adjusted", ("temp", Loc.GetString(TempLoc(ent.Comp.WaterTemp)))),
            ent,
            args.User);

        args.Handled = true;
    }

    /// <summary>
    /// Advances the water-temperature valve one step: cool → freezing cold →
    /// searing hot → cool. vg13 watertemp switch (watercloset.dm:415-422).
    /// </summary>
    public void CycleWaterTemp(Entity<ShowerComponent> ent)
    {
        ent.Comp.WaterTemp = ent.Comp.WaterTemp switch
        {
            ShowerWaterTemp.Cool => ShowerWaterTemp.FreezingCold,
            ShowerWaterTemp.FreezingCold => ShowerWaterTemp.SearingHot,
            ShowerWaterTemp.SearingHot => ShowerWaterTemp.Cool,
            _ => ShowerWaterTemp.Cool,
        };
        Dirty(ent);
    }

    private void OnExamined(Entity<ShowerComponent> ent, ref ExaminedEvent args)
    {
        // vg13 analyzer reports "The water's temperature seems to be [watertemp]"
        // (watercloset.dm:406).
        args.PushMarkup(Loc.GetString("shower-examine-temp",
            ("temp", Loc.GetString(TempLoc(ent.Comp.WaterTemp)))));
    }

    /// <summary>
    /// Localization key for a water-temperature setting's display name.
    /// vg13 watertemp strings (watercloset.dm:339/417/419).
    /// </summary>
    protected static string TempLoc(ShowerWaterTemp temp) => temp switch
    {
        ShowerWaterTemp.Cool => "shower-temp-cool",
        ShowerWaterTemp.FreezingCold => "shower-temp-freezing-cold",
        ShowerWaterTemp.SearingHot => "shower-temp-searing-hot",
        _ => "shower-temp-cool",
    };

    private void UpdateVisuals(Entity<ShowerComponent> ent)
    {
        _appearance.SetData(ent.Owner, ShowerVisuals.Running, ent.Comp.On);
    }
}
