using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared._vg.Power.TriChannelApc;

namespace Content.Server._vg.Power.TriChannelApc;

/// <summary>
/// Makes the vg13 tri-channel model gate real device power. When a channel flips, the
/// model broadcasts <see cref="TriChannelMachinePowerChangedEvent"/> (the SS14 stand-in
/// for vg13's per-machine <c>power_change()</c> loop, areas.dm:383-384); this walks the
/// firing APC's <see cref="ApcPowerProviderComponent.LinkedReceivers"/> and sets each
/// receiver's server-only <see cref="ApcPowerReceiverComponent.ChannelSuppressed"/> to
/// <c>!powered</c> for its channel. vg13: a machine is powered iff
/// <c>area.powered(machine.power_channel)</c> (areas.dm:363-379, machinery.dm:399). A
/// receiver's channel is its <see cref="TriChannelPowerResponderComponent.Channel"/>, or
/// <see cref="PowerChannel.Equip"/> when it carries no responder.
/// </summary>
/// <remarks>
/// Subscribes to the BROADCAST <see cref="TriChannelMachinePowerChangedEvent"/> rather
/// than the directed <see cref="TriChannelPowerChangedEvent"/>: RobustToolbox allows only
/// one subscriber per (component, directed-event) pair, and the directed event is reserved
/// for a per-APC watcher. The broadcast variant carries the APC uid and admits many
/// subscribers, so this composes with the existing responder system.
/// </remarks>
public sealed class TriChannelApcGatingSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TriChannelMachinePowerChangedEvent>(OnChannelChanged);
        SubscribeLocalEvent<TriChannelApcComponent, ExtensionCableSystem.ReceiverConnectedEvent>(OnReceiverConnected);
    }

    private void OnChannelChanged(ref TriChannelMachinePowerChangedEvent args)
    {
        if (!TryComp(args.Apc, out ApcPowerProviderComponent? provider))
            return;

        foreach (var receiver in provider.LinkedReceivers)
        {
            ApplyChannel(receiver, args.PowerEquip, args.PowerLight, args.PowerEnviron);
        }
    }

    // A device freshly linked to this APC inherits the APC's current channel state.
    private void OnReceiverConnected(Entity<TriChannelApcComponent> ent, ref ExtensionCableSystem.ReceiverConnectedEvent args)
    {
        if (!TryComp(args.Receiver.Owner, out ApcPowerReceiverComponent? receiver))
            return;

        var c = ent.Comp;
        ApplyChannel(receiver, c.PowerEquip, c.PowerLight, c.PowerEnviron);
    }

    private void ApplyChannel(ApcPowerReceiverComponent receiver, bool equip, bool light, bool environ)
    {
        var powered = ChannelOf(receiver.Owner) switch
        {
            PowerChannel.Light => light,
            PowerChannel.Environ => environ,
            _ => equip,
        };

        receiver.ChannelSuppressed = !powered;
    }

    /// <summary>
    /// Live draw on a channel: the sum of <see cref="ApcPowerReceiverComponent.Load"/> over
    /// the provider's receivers assigned to <paramref name="channel"/> that are not channel-
    /// suppressed. A cut channel reads ~0, like vg13's <c>used_*</c> (areas.dm:389-405).
    /// </summary>
    public float GetChannelDraw(ApcPowerProviderComponent provider, PowerChannel channel)
    {
        var total = 0f;
        foreach (var receiver in provider.LinkedReceivers)
        {
            if (receiver.ChannelSuppressed)
                continue;
            if (ChannelOf(receiver.Owner) == channel)
                total += receiver.Load;
        }

        return total;
    }

    private PowerChannel ChannelOf(EntityUid uid)
    {
        return TryComp(uid, out TriChannelPowerResponderComponent? responder)
            ? responder.Channel
            : PowerChannel.Equip;
    }
}
