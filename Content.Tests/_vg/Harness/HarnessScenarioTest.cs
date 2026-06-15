using System.Text.Json;
using Content.Shared._vg.Harness;
using NUnit.Framework;

namespace Content.Tests._vg.Harness;

[TestFixture]
public sealed class HarnessScenarioTest
{
    private const string Json = """
    {
      "name": "demo",
      "artifactsDir": null,
      "environment": { "tiles": "FloorSteel", "size": 7, "light": true },
      "steps": [
        { "op": "spawn", "proto": "Crowbar", "as": "bar" },
        { "op": "giveToPlayer", "target": "bar" },
        { "op": "wait", "ticks": 5 },
        { "op": "screenshot", "name": "01" },
        { "op": "dumpState", "target": "bar", "components": ["Item"], "name": "bar" }
      ]
    }
    """;

    [Test]
    public void DeserializesScenario()
    {
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var scn = JsonSerializer.Deserialize<HarnessScenario>(Json, opts);

        Assert.That(scn, Is.Not.Null);
        Assert.That(scn!.Name, Is.EqualTo("demo"));
        Assert.That(scn.ArtifactsDir, Is.Null);
        Assert.That(scn.Environment!.Tiles, Is.EqualTo("FloorSteel"));
        Assert.That(scn.Environment.Size, Is.EqualTo(7));
        Assert.That(scn.Steps, Has.Count.EqualTo(5));
        Assert.That(scn.Steps[0].Op, Is.EqualTo("spawn"));
        Assert.That(scn.Steps[0].Proto, Is.EqualTo("Crowbar"));
        Assert.That(scn.Steps[0].As, Is.EqualTo("bar"));
        Assert.That(scn.Steps[2].Ticks, Is.EqualTo(5));
        Assert.That(scn.Steps[4].Components, Is.EquivalentTo(new[] { "Item" }));
    }

    [Test]
    public void DefaultsApplyWhenEnvironmentOmitted()
    {
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var scn = JsonSerializer.Deserialize<HarnessScenario>("""{"name":"minimal","steps":[]}""", opts);

        Assert.That(scn, Is.Not.Null);
        Assert.That(scn!.Environment, Is.Null);
        Assert.That(scn.Steps, Is.Empty);
    }

    [Test]
    public void EnvironmentDefaultsApplyWhenFieldsOmitted()
    {
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var scn = JsonSerializer.Deserialize<HarnessScenario>("""{"name":"e","environment":{"tiles":"Plating"},"steps":[]}""", opts);

        Assert.That(scn, Is.Not.Null);
        Assert.That(scn!.Environment, Is.Not.Null);
        Assert.That(scn.Environment!.Tiles, Is.EqualTo("Plating"));
        Assert.That(scn.Environment.Size, Is.EqualTo(7));
        Assert.That(scn.Environment.Light, Is.True);
    }
}
