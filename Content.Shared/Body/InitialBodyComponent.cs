using Robust.Shared.Prototypes;

namespace Content.Shared.Body;

/// <summary>
/// On map initialization, spawns the given organs into the body.
/// Liable to change as the body becomes more complex.
/// </summary>
[RegisterComponent]
// _vg: FrankensteinSystem re-rolls the organ map to a patchwork of donor species
// before InitialBodySystem spawns it (see Content.Shared._vg.Body.FrankensteinSystem).
[Access(typeof(InitialBodySystem), typeof(_vg.Body.FrankensteinSystem))]
public sealed partial class InitialBodyComponent : Component
{
    /// <summary>
    /// The organs to spawn based on their category.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<ProtoId<OrganCategoryPrototype>, EntProtoId<OrganComponent>> Organs;
}
