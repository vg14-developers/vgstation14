using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared._VG.CCVar;
using Content.Shared._VG.Roles;
using Content.Shared.Roles;
using Robust.Shared.Configuration;

namespace Content.IntegrationTests.Tests._VG;

/// <summary>
/// Regression guard for issue #110 — /vg/station13 gates roles by server-side
/// account age (days), not playtime. This test asserts:
/// (1) jobs with no vg13 gate have no Requirements,
/// (2) each gated role uses exactly one AccountAgeRequirement pointing at the
///     correct CCVar,
/// (3) the CCVar defaults match the vg13 day values, and
/// (4) no JobPrototype anywhere carries a playtime gate
///     (OverallPlaytime/Department/Role) — vg13 has none.
/// If an upstream sync re-introduces a playtime gate or breaks the curated
/// account-age values, this test fails loudly.
/// </summary>
[TestFixture]
[TestOf(typeof(JobPrototype))]
public sealed class JobTimeRequirementsTest : GameTest
{
    /// <summary>
    /// Jobs that vg13 leaves fully open — no account-age gate, no playtime gate.
    /// </summary>
    private static readonly string[] UngatedJobs =
    {
        "Quartermaster", "SalvageSpecialist",
        "Bartender", "Chef", "Lawyer", "Mime", "ServiceWorker",
        "AtmosphericTechnician", "StationEngineer", "TechnicalAssistant",
        "Chemist", "MedicalDoctor", "MedicalIntern", "Paramedic",
        "ResearchAssistant", "Scientist",
        "SecurityCadet",
    };

    /// <summary>
    /// Per-role account-age gates from /vg/station13. Each entry maps the job ID
    /// to the CCVar name carrying its day count and the expected /vg/ default.
    /// </summary>
    private static readonly (string JobId, CVarDef<int> Cvar, int Days)[] GatedJobs =
    {
        ("HeadOfSecurity", AccountAgeCCVars.RoleAccountAgeHeadOfSecurity, 30),
        ("Captain", AccountAgeCCVars.RoleAccountAgeCaptain, 30),
        ("StationAi", AccountAgeCCVars.RoleAccountAgeStationAi, 30),
        ("ChiefEngineer", AccountAgeCCVars.RoleAccountAgeChiefEngineer, 20),
        ("ChiefMedicalOfficer", AccountAgeCCVars.RoleAccountAgeChiefMedicalOfficer, 20),
        ("ResearchDirector", AccountAgeCCVars.RoleAccountAgeResearchDirector, 20),
        ("HeadOfPersonnel", AccountAgeCCVars.RoleAccountAgeHeadOfPersonnel, 20),
        ("Borg", AccountAgeCCVars.RoleAccountAgeBorg, 10),
        ("Warden", AccountAgeCCVars.RoleAccountAgeWarden, 7),
        ("Detective", AccountAgeCCVars.RoleAccountAgeDetective, 7),
        ("SecurityOfficer", AccountAgeCCVars.RoleAccountAgeSecurityOfficer, 7),
    };

    [Test]
    public async Task UngatedJobsHaveNoRequirements()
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
                    $"Update UngatedJobs in this test to match.");
                var reqs = roleSystem.GetRoleRequirements(job!);
                if (reqs is { Count: > 0 })
                    gated.Add(id);
            }

            Assert.That(gated, Is.Empty,
                $"vg13 leaves these jobs ungated, but these still carry requirements: " +
                $"{string.Join(", ", gated)}. An upstream sync may have re-added them.");
        });
    }

    [Test]
    public async Task GatedJobsUseAccountAgeRequirementPointingAtCorrectCvar()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var roleSystem = Server.EntMan.System<SharedRoleSystem>();

            foreach (var (jobId, cvar, _) in GatedJobs)
            {
                Assert.That(Server.ProtoMan.TryIndex<JobPrototype>(jobId, out var job), Is.True,
                    $"Curated gated job ID '{jobId}' is missing — upstream sync may have " +
                    $"renamed or removed it. Update GatedJobs in this test to match.");
                var reqs = roleSystem.GetRoleRequirements(job!);

                Assert.That(reqs, Is.Not.Null.And.Count.EqualTo(1),
                    $"Gated job '{jobId}' must have exactly one AccountAgeRequirement.");

                var req = reqs!.Single();
                Assert.That(req, Is.TypeOf<AccountAgeRequirement>(),
                    $"Gated job '{jobId}' must use AccountAgeRequirement, not playtime. " +
                    $"Got {req.GetType().Name}.");

                Assert.That(((AccountAgeRequirement)req).Cvar, Is.EqualTo(cvar.Name),
                    $"Gated job '{jobId}' must reference cvar '{cvar.Name}'.");
            }
        });
    }

    [Test]
    public async Task AccountAgeCvarsMatchCuratedDefaults()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            foreach (var (jobId, cvar, expectedDays) in GatedJobs)
            {
                Assert.That(Server.CfgMan.GetCVar(cvar), Is.EqualTo(expectedDays),
                    $"vg13 default for '{jobId}' must be {expectedDays} days (cvar '{cvar.Name}'). " +
                    $"Check the default in Content.Shared/_VG/CCVar/AccountAgeCCVars.cs.");
            }
        });
    }

    [Test]
    public async Task NoJobCarriesAPlaytimeGate()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var roleSystem = Server.EntMan.System<SharedRoleSystem>();
            var offenders = new List<string>();

            foreach (var job in Server.ProtoMan.EnumeratePrototypes<JobPrototype>())
            {
                var reqs = roleSystem.GetRoleRequirements(job);
                if (reqs == null)
                    continue;

                foreach (var req in reqs)
                {
                    if (req is OverallPlaytimeRequirement
                        || req is DepartmentTimeRequirement
                        || req is RoleTimeRequirement)
                    {
                        offenders.Add($"{job.ID} ({req.GetType().Name})");
                        break;
                    }
                }
            }

            Assert.That(offenders, Is.Empty,
                $"vg13 has no playtime gates, but these jobs still carry one: " +
                $"{string.Join(", ", offenders)}. An upstream sync re-introduced a playtime " +
                $"gate — replace with AccountAgeRequirement or remove per issue #110.");
        });
    }
}
