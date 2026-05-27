using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Roles;

namespace Content.IntegrationTests.Tests._VG;

/// <summary>
/// Regression guard for issue #110 — non-head, non-silicon jobs must have no
/// playtime gating, head-of-staff roles must be capped at a single 2h
/// OverallPlaytimeRequirement, and the silicon roles (Borg, StationAi) keep
/// their existing gates. If an upstream sync re-introduces playtime
/// requirements on a curated /vg/ job, this test fails loudly.
/// </summary>
[TestFixture]
[TestOf(typeof(JobPrototype))]
public sealed class JobTimeRequirementsTest : GameTest
{
    private static readonly string[] UngatedJobs =
    {
        "Quartermaster", "SalvageSpecialist",
        "Bartender", "Chef", "Lawyer", "Mime", "ServiceWorker",
        "AtmosphericTechnician", "StationEngineer", "TechnicalAssistant",
        "Chemist", "MedicalDoctor", "MedicalIntern", "Paramedic",
        "ResearchAssistant", "Scientist",
        "Detective", "SecurityCadet", "SecurityOfficer", "Warden",
    };

    private static readonly string[] HeadOfStaffJobs =
    {
        "Captain", "HeadOfPersonnel", "ChiefEngineer",
        "ChiefMedicalOfficer", "ResearchDirector", "HeadOfSecurity",
    };

    /// <summary>
    /// Jobs that intentionally retain a playtime gate (silicon roles).
    /// All other prototype jobs must either be in <see cref="HeadOfStaffJobs"/>
    /// (capped at 2h) or be fully ungated.
    /// </summary>
    private static readonly HashSet<string> GatedSiliconJobs = new()
    {
        "Borg", "StationAi",
    };

    private static readonly TimeSpan HeadOfStaffPlaytime = TimeSpan.FromHours(2);

    [Test]
    public async Task NonHeadNonSiliconJobsHaveNoRequirements()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var roleSystem = Server.EntMan.System<SharedRoleSystem>();

            var gated = new List<string>();
            foreach (var id in UngatedJobs)
            {
                Assert.That(Server.ProtoMan.TryIndex<JobPrototype>(id, out var job), Is.True,
                    $"Curated job ID '{id}' is missing — upstream sync may have renamed or removed it. " +
                    $"Update the UngatedJobs list in this test to match.");
                var reqs = roleSystem.GetRoleRequirements(job!);
                if (reqs is { Count: > 0 })
                    gated.Add(id);
            }

            Assert.That(gated, Is.Empty,
                $"Non-head non-silicon jobs must have no playtime gate, but these still do: " +
                $"{string.Join(", ", gated)}. An upstream sync may have re-added them.");
        });
    }

    [Test]
    public async Task HeadOfStaffJobsHaveSingleTwoHourOverallRequirement()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var roleSystem = Server.EntMan.System<SharedRoleSystem>();

            foreach (var id in HeadOfStaffJobs)
            {
                Assert.That(Server.ProtoMan.TryIndex<JobPrototype>(id, out var job), Is.True,
                    $"Curated head-of-staff job ID '{id}' is missing — upstream sync may have " +
                    $"renamed or removed it. Update HeadOfStaffJobs in this test to match.");
                var reqs = roleSystem.GetRoleRequirements(job!);

                Assert.That(reqs, Is.Not.Null.And.Count.EqualTo(1),
                    $"Head-of-staff job '{id}' must have exactly one requirement.");

                var req = reqs!.Single();
                Assert.That(req, Is.TypeOf<OverallPlaytimeRequirement>(),
                    $"Head-of-staff job '{id}' must use OverallPlaytimeRequirement, not " +
                    $"department/role time. Got {req.GetType().Name}.");

                Assert.That(((OverallPlaytimeRequirement)req).Time, Is.EqualTo(HeadOfStaffPlaytime),
                    $"Head-of-staff job '{id}' must require 2h overall playtime.");
            }
        });
    }

    [Test]
    public async Task SiliconJobsKeepTheirGate()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var roleSystem = Server.EntMan.System<SharedRoleSystem>();

            foreach (var id in GatedSiliconJobs)
            {
                Assert.That(Server.ProtoMan.TryIndex<JobPrototype>(id, out var job), Is.True,
                    $"Silicon job ID '{id}' is missing — upstream sync may have renamed it.");
                var reqs = roleSystem.GetRoleRequirements(job!);
                Assert.That(reqs, Is.Not.Null.And.Count.GreaterThan(0),
                    $"Silicon job '{id}' playtime gate was removed. The /vg/ curation " +
                    $"deliberately keeps a gate on silicon roles — see issue #110.");
            }
        });
    }

    [Test]
    public async Task NoUnexpectedJobCarriesAPlaytimeGate()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var roleSystem = Server.EntMan.System<SharedRoleSystem>();
            var allowedGated = new HashSet<string>(HeadOfStaffJobs);
            allowedGated.UnionWith(GatedSiliconJobs);

            var unexpected = new List<string>();
            foreach (var job in Server.ProtoMan.EnumeratePrototypes<JobPrototype>())
            {
                if (allowedGated.Contains(job.ID))
                    continue;

                var reqs = roleSystem.GetRoleRequirements(job);
                if (reqs is { Count: > 0 })
                    unexpected.Add(job.ID);
            }

            Assert.That(unexpected, Is.Empty,
                $"The following jobs carry a playtime gate but are not on the curated " +
                $"allow-list ({string.Join(", ", allowedGated)}): " +
                $"{string.Join(", ", unexpected)}. If a new job was added that needs a gate, " +
                $"add it to GatedSiliconJobs or HeadOfStaffJobs in this test and the spec. " +
                $"Otherwise an upstream sync re-introduced a playtime gate the /vg/ curation " +
                $"removes — see issue #110.");
        });
    }
}
