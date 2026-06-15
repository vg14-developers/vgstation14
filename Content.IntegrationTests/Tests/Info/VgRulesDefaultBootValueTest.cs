using Content.IntegrationTests.Fixtures;
using Content.Shared.CCVar;
using Robust.Shared.Configuration;

namespace Content.IntegrationTests.Tests.Info;

[TestFixture]
public sealed class VgRulesDefaultBootValueTest : GameTest
{
    [Test]
    public async Task DefaultsToVgStationRuleset()
    {
        var pair = Pair;
        var server = pair.Server;
        var config = server.ResolveDependency<IConfigurationManager>();

        await server.WaitAssertion(() =>
        {
            Assert.That(config.GetCVar(CCVars.RulesFile), Is.EqualTo("vgStationRuleset"));
        });
    }
}
