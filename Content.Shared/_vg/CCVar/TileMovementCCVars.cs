using Robust.Shared.Configuration;

namespace Content.Shared._vg.CCVar;

/// <summary>
/// _vg: server-authoritative toggles for /vg/13-style tile-locked movement (issue #80). Both are
/// <see cref="CVar.SERVER"/> | <see cref="CVar.REPLICATED"/> so the server owns the value and
/// clients predict against the same setting.
/// </summary>
/// <remarks>
/// Read directly by the tile-movement partial of
/// <see cref="Content.Shared.Movement.Systems.SharedMoverController"/>. Forks add their own CVars
/// in a separate <c>[CVarDefs]</c> file; see the notice at the top of
/// <c>Content.Shared/CCVar/CCVars.cs</c>.
/// </remarks>
[CVarDefs]
public sealed class TileMovementCCVars
{
    /// <summary>
    /// Master switch for tile-locked movement. When <c>false</c>, every mob (players and NPCs)
    /// reverts to upstream free movement regardless of whether it carries a
    /// <c>TileMovementComponent</c>.
    /// </summary>
    public static readonly CVarDef<bool> TileMovement =
        CVarDef.Create("game.tile_movement", true, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Whether players may slide diagonally under tile-locked movement. When <c>false</c>, player
    /// diagonal input collapses to a single cardinal axis (horizontal priority). NPC tile slides,
    /// which are seeded server-side through <c>TryQueueTileSlide</c>, are unaffected.
    /// </summary>
    public static readonly CVarDef<bool> TileMovementDiagonal =
        CVarDef.Create("game.tile_movement_diagonal", true, CVar.SERVER | CVar.REPLICATED);
}
