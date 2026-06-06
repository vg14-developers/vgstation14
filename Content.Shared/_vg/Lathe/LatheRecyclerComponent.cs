using Content.Shared.Whitelist;
using Robust.Shared.GameStates;

namespace Content.Shared._vg.Lathe;

/// <summary>
/// Ports vg13's autolathe recycler (the <c>FAB_RECYCLER</c> research flag,
/// __DEFINES/setup.dm:1249). A machine carrying this component reclaims a
/// <em>finished item</em> handed to it: the item is destroyed and its constituent
/// raw material is banked back into the machine's own <c>MaterialStorage</c> bin,
/// so it can be re-printed.
///
/// vg13 reference: <c>/obj/machinery/r_n_d.attackby</c>
/// (code/modules/research/rdmachines.dm:303) — when an inserted object has
/// <c>O.materials</c> and the machine's <c>research_flags &amp; FAB_RECYCLER</c>:
/// <list type="bullet">
/// <item>reject if it would overflow the bin —
/// <c>O.materials.getVolume() + materials.getVolume() &gt; max_material_storage</c>
/// (rdmachines.dm:305);</item>
/// <item>if <c>allowed_materials</c> is set, reject anything not made <em>only</em> of
/// allowed materials —
/// <c>allowed_materials_volume != O.materials.getVolume()</c> (rdmachines.dm:318);</item>
/// <item>otherwise consume the item and add its materials to the bin —
/// <c>materials.removeFrom(O.materials); qdel(O)</c> (rdmachines.dm:334).</item>
/// </list>
/// In SS14 the autolathe's <c>MaterialStorage</c> already banks raw material
/// <em>stacks</em> (it requires both <c>Material</c> and <c>PhysicalComposition</c>);
/// this component is the missing half — banking the material content of items that
/// have only <c>PhysicalComposition</c> (a wrench, a beaker), which is what vg13's
/// recycler does.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class LatheRecyclerComponent : Component
{
    /// <summary>
    /// Optional opt-out: items matching this blacklist are never recycled (they fall
    /// through to the normal interaction). Mirrors vg13's per-object
    /// <c>recyclable()</c> veto (rdmachines.dm:325). Items the bin's material whitelist
    /// already rejects are skipped regardless of this list.
    /// </summary>
    [DataField]
    public EntityWhitelist? Blacklist;
}
