using Content.Server.Power.NodeGroups;
using Content.Server.Power.Pow3r;
using Content.Shared.Power.Components;

namespace Content.Server.Power.Components
{
    /// <summary>
    ///     Attempts to link with a nearby <see cref="ApcPowerProviderComponent"/>s
    ///     so that it can receive power from a <see cref="IApcNet"/>.
    /// </summary>
    [RegisterComponent]
    public sealed partial class ApcPowerReceiverComponent : SharedApcPowerReceiverComponent
    {
        /// <summary>
        ///     Amount of charge this needs from an APC per second to function.
        /// </summary>
        [DataField("powerLoad")]
        public override float Load
        {
            get => NetworkLoad.DesiredPower;
            set => NetworkLoad.DesiredPower = value;
        }

        public ApcPowerProviderComponent? Provider = null;

        /// <summary>
        ///     When false, causes this to appear powered even if not receiving power from an Apc.
        /// </summary>
        [ViewVariables(VVAccess.ReadWrite)]
        public override bool NeedsPower
        {
            get => _needsPower;
            set
            {
                _needsPower = value;
            }
        }

        [DataField("needsPower")]
        private bool _needsPower = true;

        /// <summary>
        ///     When true, the device's own power switch (or e.g. cut power wires) holds
        ///     it off. Composes with <see cref="ChannelSuppressed"/>: the load is enabled
        ///     only when neither holds it off.
        /// </summary>
        [DataField("powerDisabled")]
        public override bool PowerDisabled
        {
            get => _powerDisabled;
            set
            {
                _powerDisabled = value;
                UpdateNetworkEnabled();
            }
        }

        private bool _powerDisabled;

        /// <summary>
        ///     vg13 per-area channel gate: when true, the area APC has cut this device's
        ///     power channel (<c>area.powered(power_channel)</c> false, areas.dm:363-379).
        ///     Server-only; composes with <see cref="PowerDisabled"/> so a channel cut and
        ///     the device's own off-switch never clobber each other. The resulting
        ///     <see cref="Content.Shared.Power.Components.SharedApcPowerReceiverComponent.Powered"/>
        ///     is recomputed by the power net and networked to clients, so no client state
        ///     is needed here.
        /// </summary>
        [ViewVariables(VVAccess.ReadWrite)]
        public bool ChannelSuppressed
        {
            get => _channelSuppressed;
            set
            {
                _channelSuppressed = value;
                UpdateNetworkEnabled();
            }
        }

        private bool _channelSuppressed;

        private void UpdateNetworkEnabled()
        {
            NetworkLoad.Enabled = !_powerDisabled && !_channelSuppressed;
        }

        [ViewVariables]
        public PowerState.Load NetworkLoad { get; } = new PowerState.Load
        {
            DesiredPower = 5
        };

        public float PowerReceived => NetworkLoad.ReceivingPower;
    }
}
