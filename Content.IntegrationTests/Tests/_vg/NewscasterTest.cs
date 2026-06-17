using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._vg.MassMedia;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._vg;

[TestFixture]
[TestOf(typeof(NewscasterSystem))]
public sealed class NewscasterTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly NewscasterSystem _newscaster = default!;

    /// <summary>State built for an unprivileged user grants no command/security powers and reports the paper budget.
    /// (Channel passthrough is trivial and station-scoped seeding is covered by FeedNetworkTest.)</summary>
    [Test]
    public async Task BuildStateGrantsNoPowersAndReportsPaperForPlainUser()
    {
        await Server.WaitAssertion(() =>
        {
            // A bare entity has no owning station; the test asserts the no-station path is graceful
            // and the privileged flags are false. (Station-scoped seeding is covered in FeedNetworkTest.)
            var caster = SEntMan.Spawn();
            var comp = SEntMan.EnsureComponent<NewscasterComponent>(caster);
            var user = SEntMan.Spawn();

            var state = _newscaster.BuildState((caster, comp), user);

            Assert.That(state.CanCensor, Is.False);
            Assert.That(state.CanDNotice, Is.False);
            Assert.That(state.CanWanted, Is.False);
            Assert.That(state.PaperRemaining, Is.EqualTo(15));

            SEntMan.DeleteEntity(caster);
            SEntMan.DeleteEntity(user);
        });
    }
}
