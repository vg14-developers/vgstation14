using Content.Server.Power.Components;
using Content.Server.Power.NodeGroups;
using Content.Shared._vg.Power.TriChannelApc;
using Content.Shared.Power;

namespace Content.Server._vg.Power.TriChannelApc;

/// <summary>
/// Makes the vg13 tri-channel model gate real device power. Every tick, for each APC
/// carrying a <see cref="TriChannelApcComponent"/>, this walks the APC's entire
/// <see cref="ApcNet"/> — not just the APC's own provider — and sets each
/// <see cref="ApcPowerReceiverComponent.ChannelSuppressed"/> to <c>!powered</c> for the
/// receiver's channel. A suppressed receiver's <see cref="PowerState.Load.Enabled"/> goes
/// false, the pow3r solver gives it zero power, and the device unpowers exactly like a
/// vg13 machine in an area whose channel is off (<c>area.powered(power_channel)</c>,
/// areas.dm:363-379; machinery.dm:399). A receiver's channel is its
/// <see cref="TriChannelPowerResponderComponent.Channel"/>, or
/// <see cref="PowerChannel.Equip"/> when it carries no responder.
/// </summary>
/// <remarks>
/// <para>
/// The "group" must be the whole net, not the APC's own
/// <see cref="ApcPowerProviderComponent.LinkedReceivers"/>. In SS14 every LV cable tile
/// (<c>CableApcExtension</c>) is itself an <see cref="ApcPowerProviderComponent"/>, and a
/// device links to the nearest in-range <c>ExtensionCableProvider</c> — almost always a
/// cable, not the APC. So the devices an APC powers are spread across every provider in
/// its <see cref="ApcNet"/> (<see cref="ApcNet.Providers"/>); the APC's own provider holds
/// only the few devices wired directly to the APC tile. Walking the net is the faithful
/// analog of a vg13 area.
/// </para>
/// <para>
/// A per-tick sweep (rather than reacting to the model's power-change event) is used
/// because cable-connected receivers raise their connect events on the cable, which has no
/// <see cref="TriChannelApcComponent"/>, so an event subscription would miss them; and
/// RobustToolbox forbids a second subscriber on the connect events the core
/// <c>PowerReceiverSystem</c> already owns. The sweep is cheap (a few bool writes per
/// receiver) and uniformly covers channel toggles, the charge ladder, and
/// connect/disconnect. Setting <see cref="ApcPowerReceiverComponent.ChannelSuppressed"/>
/// composes with the device's own <see cref="ApcPowerReceiverComponent.PowerDisabled"/>;
/// neither clobbers the other.
/// </para>
/// </remarks>
public sealed class TriChannelApcGatingSystem : EntitySystem
{
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<TriChannelApcComponent, ApcPowerProviderComponent>();
        while (query.MoveNext(out _, out var tri, out var provider))
        {
            if (provider.Net is not ApcNet net)
                continue;

            foreach (var netProvider in net.Providers)
            {
                foreach (var receiver in netProvider.LinkedReceivers)
                    ApplyChannel(receiver, tri.PowerEquip, tri.PowerLight, tri.PowerEnviron);
            }
        }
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
    /// every receiver in the APC's net assigned to <paramref name="channel"/> that is not
    /// channel-suppressed. A cut channel reads ~0, like vg13's <c>used_*</c>
    /// (areas.dm:389-405). <paramref name="provider"/> is the APC's own provider; its
    /// <see cref="ApcPowerProviderComponent.Net"/> gives the whole group.
    /// </summary>
    public float GetChannelDraw(ApcPowerProviderComponent provider, PowerChannel channel)
    {
        if (provider.Net is not ApcNet net)
            return 0f;

        var total = 0f;
        foreach (var netProvider in net.Providers)
        {
            foreach (var receiver in netProvider.LinkedReceivers)
            {
                if (receiver.ChannelSuppressed)
                    continue;
                if (ChannelOf(receiver.Owner) == channel)
                    total += receiver.Load;
            }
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
