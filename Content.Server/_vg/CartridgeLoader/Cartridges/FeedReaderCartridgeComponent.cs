namespace Content.Server._vg.CartridgeLoader.Cartridges;

/// <summary>
/// Read-only PDA cartridge that browses the station feed network and notifies on new stories.
/// Additive parallel to upstream <c>NewsReaderCartridgeComponent</c>; does not touch the flat
/// station-news the upstream reader uses.
/// </summary>
[RegisterComponent]
public sealed partial class FeedReaderCartridgeComponent : Component
{
    /// <summary>Index into the station network's channel list the user is currently viewing.</summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public int SelectedChannel;

    /// <summary>When true, posting a story to this cartridge's station pops a PDA notification. vg13 caster newsAlert.</summary>
    [ViewVariables(VVAccess.ReadWrite), DataField]
    public bool NotificationOn = true;
}
