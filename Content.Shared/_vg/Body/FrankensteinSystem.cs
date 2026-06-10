using Content.Shared.Body;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared._vg.Body;

/// <summary>
/// Turns a <see cref="FrankensteinComponent"/> body into a patchwork of donor species.
///
/// vg13's frankenstein (code/modules/mob/living/carbon/human/human.dm:107) gives every
/// external organ its own random species' sprite. SS14 renders a living humanoid from
/// its organ entities (each external organ carries its own <c>VisualOrgan</c> sprite),
/// so we reproduce that by re-rolling the entity's <see cref="InitialBodyComponent"/>
/// organ map per external category. We run <b>before</b> <see cref="InitialBodySystem"/>
/// so it spawns the randomized organs, and the appearance pipeline
/// (<c>SharedVisualBodySystem</c>, which itself runs after <see cref="InitialBodySystem"/>)
/// colours each limb normally.
///
/// The roll is authoritative on the server; the spawned organs are then networked, so
/// the client renders the same patchwork without re-rolling.
/// </summary>
public sealed partial class FrankensteinSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IComponentFactory _compFactory = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FrankensteinComponent, MapInitEvent>(OnMapInit,
            before: new[] { typeof(InitialBodySystem) });
    }

    private void OnMapInit(Entity<FrankensteinComponent> ent, ref MapInitEvent args)
    {
        // The randomized organ set must be identical for every observer, so only the
        // server rolls it; the resulting organs are networked. (MapInit only fires
        // server-side for networked spawns anyway — this is belt-and-suspenders.)
        if (_net.IsClient)
            return;

        if (ent.Comp.SpeciesPool.Count == 0)
            return;

        // The base body (inherited InitialBody) is the fallback: any category whose
        // rolled donor lacks an organ simply keeps whatever it was already going to be.
        if (!TryComp<InitialBodyComponent>(ent, out var body))
            return;

        foreach (var category in ent.Comp.Categories)
        {
            // Each external organ rolls its own donor, independently of the others.
            var donors = new List<EntProtoId>(ent.Comp.SpeciesPool);
            _random.Shuffle(donors);

            foreach (var donor in donors)
            {
                if (!_proto.TryIndex<EntityPrototype>(donor.Id, out var donorProto))
                    continue;

                if (!donorProto.TryGetComponent<InitialBodyComponent>(out var donorBody, _compFactory))
                    continue;

                if (!donorBody.Organs.TryGetValue(category, out var organ))
                    continue;

                body.Organs[category] = organ;
                break;
            }
        }
    }
}
