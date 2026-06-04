#nullable enable
using System.Collections.Generic;
using Content.Shared._vg.Power.TriChannelApc;
using Content.Shared.GameTicking;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Test-only listener that records every <see cref="TriChannelPowerChangedEvent"/>
/// the tri-channel APC port raises, so a test can assert the vg13
/// <c>power_change()</c> callback (<c>areas.dm:382-387</c>) fired the right
/// number of times with the right payload. Subscriptions must be set up at
/// init time (the directed event bus is locked afterwards), so this lives as a
/// real system rather than a runtime handler. It only ever fires on entities
/// carrying <see cref="TriChannelApcComponent"/> — added solely by this
/// fixture — so it is inert in every other integration test.
/// </summary>
public sealed class TriChannelApcListenerSystem : EntitySystem
{
    public readonly List<TriChannelPowerChangedEvent> Changes = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TriChannelApcComponent, TriChannelPowerChangedEvent>(OnPowerChanged);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    private void OnPowerChanged(EntityUid uid, TriChannelApcComponent comp, ref TriChannelPowerChangedEvent ev)
    {
        Changes.Add(ev);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        Changes.Clear();
    }
}
