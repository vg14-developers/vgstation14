using System.Linq;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Popups;
using Content.Shared.Tools;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared._vg.Storage;

/// <summary>
/// Drives the two-tumbler dial-combination safe. Ports vg13
/// <c>/obj/structure/safe</c> (<c>code/game/objects/structures/safe.dm</c>):
///
///   - <see cref="RandomizeTumblers"/> rolls the open positions at spawn, avoiding the
///     uncrackable ±36 alignment (<c>safe.dm:39</c>).
///   - <see cref="Store"/> resets the dial, scrambles the current positions and sucks
///     nearby floor items in up to the capacity cap (<c>safe.dm:50</c>).
///   - <see cref="TurnDial"/> rotates the dial one notch and carries any tumbler the
///     dial passes; carrying tumbler 1 past tumbler 2's ±36 point drags tumbler 2 too
///     (<c>safe.dm:124</c>).
///   - <see cref="CheckUnlocked"/> opens the safe and dumps its contents when both
///     tumblers sit on their open positions (<c>safe.dm:50</c> / <c>check_unlocked</c>).
///
/// The dial logic is deterministic and lives entirely in shared so it can be unit-tested
/// and predicted; only the randomized open positions are server-rolled.
/// </summary>
public abstract partial class SharedSafeSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedToolSystem _tools = default!;

    private static readonly ProtoId<ToolQualityPrototype> ScrewingQuality = "Screwing";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SafeComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<SafeComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<SafeComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<SafeComponent, GetVerbsEvent<AlternativeVerb>>(OnGetAltVerbs);
        SubscribeLocalEvent<SafeComponent, ExaminedEvent>(OnExamined);
    }

    private void OnMapInit(Entity<SafeComponent> ent, ref MapInitEvent args)
    {
        _container.EnsureContainer<Container>(ent, SafeComponent.ContainerId);
        // vg13 New() -> initialize() -> randomize_tumblers() then store(). safe.dm:34-37
        RandomizeTumblers(ent);
        Store(ent);
        UpdateAppearance(ent);
    }

    /// <summary>
    /// Rolls the two tumblers' open positions, avoiding the ±36 alignment that vg13
    /// guards against (a safe where the tumblers are exactly half a turn apart can never
    /// be opened, since turning the dial always carries both at once). vg13
    /// <c>randomize_tumblers</c> (<c>safe.dm:39</c>).
    /// </summary>
    public void RandomizeTumblers(Entity<SafeComponent> ent)
    {
        // Only the server rolls; the result networks down via field deltas.
        if (_net.IsClient)
            return;

        var comp = ent.Comp;
        var half = comp.Notches / 2;

        comp.Tumbler1Open = _random.Next(0, comp.Notches);
        comp.Tumbler2Open = _random.Next(0, comp.Notches);
        while (comp.Tumbler2Open == comp.Tumbler1Open + half || comp.Tumbler2Open == comp.Tumbler1Open - half)
            comp.Tumbler2Open = _random.Next(0, comp.Notches);

        Dirty(ent);
    }

    /// <summary>
    /// Closes/locks the safe: resets the dial to 0, scrambles the live tumbler positions,
    /// and sucks up to <see cref="SafeComponent.StorageCapacity"/> loose items off the
    /// safe's tile into the container. vg13 <c>store</c> (<c>safe.dm:50</c>).
    /// </summary>
    public void Store(Entity<SafeComponent> ent)
    {
        var comp = ent.Comp;
        comp.Open = false;
        comp.Dial = 0;

        if (!_net.IsClient)
        {
            comp.Tumbler1Pos = _random.Next(0, comp.Notches);
            comp.Tumbler2Pos = _random.Next(0, comp.Notches);

            // Suck up loose floor items on our tile (vg13 iterates obj/item in loc). safe.dm:43-48
            if (_container.TryGetContainer(ent, SafeComponent.ContainerId, out var container))
            {
                var coords = Transform(ent).Coordinates;
                var itemQuery = GetEntityQuery<ItemComponent>();
                var nearby = _lookup.GetEntitiesInRange(coords, 0.4f, LookupFlags.Uncontained);

                foreach (var item in nearby)
                {
                    if (container.ContainedEntities.Count >= comp.StorageCapacity)
                        break;
                    if (item == ent.Owner || !itemQuery.HasComponent(item))
                        continue;
                    _container.Insert(item, container);
                }
            }
        }

        Dirty(ent);
        UpdateAppearance(ent);
    }

    /// <summary>
    /// Rotates the dial one notch in the given direction and carries any tumbler it lands on.
    /// vg13 <c>turn_dial</c> (<c>safe.dm:124</c>): when the dial reaches tumbler 1's position
    /// it drags tumbler 1 along; if tumbler 1 then sits ±36 from tumbler 2, tumbler 2 is
    /// dragged too. After moving, the safe checks whether it is now unlocked.
    /// </summary>
    public void TurnDial(Entity<SafeComponent> ent, bool clockwise, EntityUid? user = null)
    {
        var comp = ent.Comp;
        if (comp.Open)
            return;

        AdvanceDial(comp.Notches, clockwise, ref comp.Dial, ref comp.Tumbler1Pos, ref comp.Tumbler2Pos);

        _audio.PlayPredicted(comp.DialSound, ent, user);
        Dirty(ent);

        CheckUnlocked(ent, user);
    }

    /// <summary>
    /// Pure dial-step + tumbler-carry math, mirroring vg13 <c>turn_dial</c> (<c>safe.dm:124</c>):
    /// advance the dial one notch; if it now sits on tumbler 1 drag tumbler 1 along, and if
    /// tumbler 1 then sits exactly half a turn from tumbler 2 drag tumbler 2 too. Extracted as a
    /// static so the carry logic can be unit-tested without booting the game.
    /// </summary>
    public static void AdvanceDial(int notches, bool clockwise, ref int dial, ref int tumbler1, ref int tumbler2)
    {
        var half = notches / 2;
        dial = Step(dial, clockwise, notches);

        if (dial != tumbler1)
            return;

        tumbler1 = Step(tumbler1, clockwise, notches);

        if (tumbler1 == tumbler2 - half || tumbler1 == tumbler2 + half)
            tumbler2 = Step(tumbler2, clockwise, notches);
    }

    /// <summary>
    /// Opens the safe and dumps its contents onto the floor when both tumblers are on their
    /// open positions. vg13 <c>check_unlocked</c> (<c>safe.dm:50</c>): plays the spring sound,
    /// ejects every stored atom to the safe's turf and swaps to the open icon.
    /// </summary>
    public bool CheckUnlocked(Entity<SafeComponent> ent, EntityUid? user = null)
    {
        var comp = ent.Comp;
        if (comp.Tumbler1Pos != comp.Tumbler1Open || comp.Tumbler2Pos != comp.Tumbler2Open)
            return false;

        comp.Open = true;
        _audio.PlayPredicted(comp.OpenSound, ent, user);

        if (!_net.IsClient && _container.TryGetContainer(ent, SafeComponent.ContainerId, out var container))
        {
            foreach (var item in container.ContainedEntities.ToArray())
                _container.Remove(item, container);
        }

        if (user != null)
            _popup.PopupClient(Loc.GetString("safe-popup-spring"), ent, user.Value);

        Dirty(ent);
        UpdateAppearance(ent);
        return true;
    }

    /// <summary>
    /// One-notch step with wraparound. vg13 <c>increment</c>/<c>decrement</c>
    /// (<c>safe.dm:69</c> / <c>safe.dm:63</c>).
    /// </summary>
    private static int Step(int num, bool clockwise, int notches)
    {
        if (clockwise)
        {
            num += 1;
            if (num > notches - 1)
                num = 0;
        }
        else
        {
            num -= 1;
            if (num < 0)
                num = notches - 1;
        }

        return num;
    }

    private void OnActivate(Entity<SafeComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled)
            return;

        // vg13 attack_hand: an open safe prompts to close + reset; otherwise the dial is used
        // (which we expose as the rotate verbs instead of a radial menu). safe.dm:113-122.
        if (ent.Comp.Open)
        {
            Store(ent);
            _audio.PlayPredicted(ent.Comp.OpenSound, ent, args.User);
            args.Handled = true;
        }
    }

    private void OnInteractUsing(Entity<SafeComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        // vg13: while open, a screwdriver re-randomizes the tumblers; any other item is
        // dropped onto the tile (handled by default item placement) and stored on close.
        // safe.dm:200-209.
        if (ent.Comp.Open && _tools.HasQuality(args.Used, ScrewingQuality))
        {
            RandomizeTumblers(ent);
            _audio.PlayPredicted(ent.Comp.DialSound, ent, args.User);
            _popup.PopupClient(Loc.GetString("safe-popup-randomized"), ent, args.User);
            args.Handled = true;
        }
    }

    private void OnGetAltVerbs(Entity<SafeComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || ent.Comp.Open)
            return;

        var user = args.User;

        // vg13 dial radial menu: Rotate Clockwise / Rotate Counter-Clockwise. safe.dm:27-30.
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("safe-verb-dial-clockwise"),
            Act = () => TurnDial(ent, clockwise: true, user),
            Priority = 1,
        });
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("safe-verb-dial-counterclockwise"),
            Act = () => TurnDial(ent, clockwise: false, user),
            Priority = 0,
        });
    }

    private void OnExamined(Entity<SafeComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        // vg13 reports the dial reading as dial * 5 degrees. safe.dm:139.
        var degrees = ent.Comp.Dial * ent.Comp.DegreesPerNotch;
        args.PushMarkup(Loc.GetString(ent.Comp.Open ? "safe-examine-open" : "safe-examine-dial",
            ("degrees", degrees)));
    }

    private void UpdateAppearance(Entity<SafeComponent> ent)
    {
        _appearance.SetData(ent, SafeVisuals.Open, ent.Comp.Open);
    }
}
