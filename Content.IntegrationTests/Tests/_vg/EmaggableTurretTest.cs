#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._vg.Turrets;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Emag.Components;
using Content.Shared.Emag.Systems;
using Content.Shared.Turrets;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the automated-turret emag port. vg13 parity:
/// <c>/obj/machinery/turret/portable/emag_act</c> + <c>assess_perp</c>
/// (<c>code/game/machinery/portable_turret.dm:226</c>, <c>:452</c>), vg13_sha
/// 8f05182163946c4133aa829e5e4ea96c1abc3d37. An emagged turret has its threat
/// assessment circuits shorted and targets everyone, ignoring the access
/// exemptions that normally protect crew.
/// </summary>
[TestFixture]
[TestOf(typeof(EmaggableTurretSystem))]
public sealed class EmaggableTurretTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly TurretTargetSettingsSystem _turretTargeting = default!;
    [SidedDependency(Side.Server)] private readonly EmagSystem _emag = default!;
    [SidedDependency(Side.Server)] private readonly SharedAccessSystem _access = default!;

    /// <summary>
    /// A security turret does not target a crewmember with Security access, but does
    /// target a crewmember without it — confirms the baseline exemption behaviour the
    /// emag is supposed to override.
    /// </summary>
    [Test]
    public async Task SecurityTurretExemptsSecurityAccess()
    {
        await Server.WaitAssertion(() =>
        {
            var turret = SSpawn("WeaponEnergyTurretSecurity");
            Assert.That(SEntMan.TryGetComponent<TurretTargetSettingsComponent>(turret, out var settings), Is.True,
                "Security turret should have a TurretTargetSettings component.");

            var secCrew = SSpawn("MobHuman");
            SEntMan.EnsureComponent<AccessComponent>(secCrew);
            _access.TrySetTags(secCrew, new ProtoId<AccessLevelPrototype>[] { "Security" });

            var civilian = SSpawn("MobHuman");

            var ent = new Entity<TurretTargetSettingsComponent>(turret, settings!);
            Assert.That(_turretTargeting.EntityIsTargetForTurret(ent, secCrew), Is.False,
                "A turret should not target crew holding an exempt (Security) access level.");
            Assert.That(_turretTargeting.EntityIsTargetForTurret(ent, civilian), Is.True,
                "A turret should target crew with no exempt access level.");
        });
    }

    /// <summary>
    /// After being emagged, the turret targets everyone, including a crewmember who
    /// holds an otherwise-exempt access level. Parity with vg13's emagged assess_perp.
    /// </summary>
    [Test]
    public async Task EmaggedTurretTargetsEveryone()
    {
        EntityUid turret = default;
        EntityUid secCrew = default;
        bool emagHandled = false;

        await Server.WaitPost(() =>
        {
            turret = SSpawn("WeaponEnergyTurretSecurity");
            secCrew = SSpawn("MobHuman");
            SEntMan.EnsureComponent<AccessComponent>(secCrew);
            _access.TrySetTags(secCrew, new ProtoId<AccessLevelPrototype>[] { "Security" });

            var user = SSpawn(null);

            // Run the full emag flow so EmaggedComponent is applied as it would be in play.
            emagHandled = _emag.TryEmagEffect((user, SEntMan.EnsureComponent<EmagComponent>(user)), user, turret);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(emagHandled, Is.True, "Emagging a turret should be handled.");
            Assert.That(SEntMan.HasComponent<EmaggedComponent>(turret), Is.True,
                "An emagged turret should carry the EmaggedComponent flag.");

            Assert.That(SEntMan.TryGetComponent<TurretTargetSettingsComponent>(turret, out var settings), Is.True);
            var ent = new Entity<TurretTargetSettingsComponent>(turret, settings!);

            Assert.That(_turretTargeting.EntityIsTargetForTurret(ent, secCrew), Is.True,
                "An emagged turret should target even crew with an otherwise-exempt access level.");
        });
    }

    /// <summary>
    /// A second emag on an already-emagged turret is not handled (no wasted charge),
    /// mirroring vg13's <c>if(!emagged)</c> guard.
    /// </summary>
    [Test]
    public async Task SecondEmagRejected()
    {
        EntityUid turret = default;
        bool secondHandled = true;

        await Server.WaitPost(() =>
        {
            turret = SSpawn("WeaponEnergyTurretSecurity");
            var user = SSpawn(null);

            var ev1 = new GotEmaggedEvent(user, EmagType.Interaction);
            SEntMan.EventBus.RaiseLocalEvent(turret, ref ev1);
            // Emulate EmagSystem applying the flag on a handled, non-repeatable emag.
            if (ev1.Handled)
                SEntMan.EnsureComponent<EmaggedComponent>(turret);

            var ev2 = new GotEmaggedEvent(user, EmagType.Interaction);
            SEntMan.EventBus.RaiseLocalEvent(turret, ref ev2);
            secondHandled = ev2.Handled;
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(secondHandled, Is.False,
                "A second emag on an already-emagged turret should not be handled.");
        });
    }
}
