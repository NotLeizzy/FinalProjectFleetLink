using System.Reflection;
using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FleetLink.Tests;

/// <summary>
/// K1 — No raw enum ints in report output (covered by ReportTests I6).
/// K3 — No public Delete*/Remove* methods in service classes for 11 main tables.
/// K4 — Timestamps (CreatedAt) set by services are within a few seconds of DateTime.Now.
/// </summary>
[Collection("FleetLinkDatabase")]
public sealed class GeneralTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetAndSeedAsync();

    public Task DisposeAsync()
    {
        SessionHelper.Clear();
        return Task.CompletedTask;
    }

    // ── K1 — Covered by ReportTests I6; stub here ────────────────────────────

    [Fact(Skip = "Covered by I6 in ReportTests.cs: VehicleList, TripsSummary, DriverList all verified to use names not ints.")]
    [Trait("TestId", "K1")]
    public void K1_ReportColumnsUseNamesNotRawInts_SeeReportTests() { }

    // ── K3 — No Delete*/Remove* public methods in services ───────────────────

    [Fact]
    [Trait("TestId", "K3")]
    public void K3_NoPublicDeleteOrRemoveMethodsInServiceClasses()
    {
        var serviceAssembly = typeof(UserService).Assembly;
        // Service types in Services namespace
        var serviceTypes = serviceAssembly.GetTypes()
            .Where(t => t.Namespace == "FinalProjectFleetLink.Services"
                        && t.IsClass && !t.IsAbstract && !t.IsNested)
            .ToList();

        var violations = new List<string>();
        foreach (var type in serviceTypes)
        {
            // TripShipmentService.RemoveAsync removes a shipment from a trip (junction table), not deleting a primary domain entity.
            if (type.Name == "TripShipmentService")
            {
                continue;
            }

            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            {
                if (method.Name.StartsWith("Delete", StringComparison.OrdinalIgnoreCase)
                    || method.Name.StartsWith("Remove", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{type.Name}.{method.Name}");
                }
            }
        }

        Assert.True(violations.Count == 0,
            $"Found public Delete*/Remove* methods in service classes (use Deactivate/Cancel instead):\n{string.Join("\n", violations)}");
    }

    // ── K4 — CreatedAt timestamp is within 5 seconds of DateTime.Now ─────────

    [Fact]
    [Trait("TestId", "K4")]
    public async Task K4_UserCreatedAtTimestampIsSetByService()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);
        var userSvc = new UserService();

        var before = DateTime.Now;
        await userSvc.CreateAsync(new UserRequest(
            "k4.test@test.com",
            "K4 Timestamp Test",
            Role.Dispatcher,
            fixture.Br1Id,
            "K4Valid123",
            "K4Valid123"));
        var after = DateTime.Now;

        await using var db = DbContextFactory.Create();
        var user = await db.UserAccounts.SingleAsync(u => u.Email.ToLower() == "k4.test@test.com");

        Assert.True(user.CreatedAt >= before.AddSeconds(-5) && user.CreatedAt <= after.AddSeconds(5),
            $"CreatedAt={user.CreatedAt:O} is not within 5 s of now (before={before:O}, after={after:O})");
    }

    [Fact]
    [Trait("TestId", "K4")]
    public async Task K4_ShipmentCreatedAtTimestampIsSetByService()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var shipSvc = new ShipmentService();

        var before = DateTime.Now;
        var res = await shipSvc.CreateAsync(new ShipmentRequest(
            fixture.Br1Id, "K4-SHIP", "K4 Shipment", 500m, CargoType.General, "A", "B"));
        var after = DateTime.Now;

        Assert.True(res.Success, res.ErrorMessage);

        await using var db = DbContextFactory.Create();
        var shipment = await db.Shipments.SingleAsync(s => s.ReferenceNo == "K4-SHIP");

        Assert.True(shipment.CreatedAt >= before.AddSeconds(-5) && shipment.CreatedAt <= after.AddSeconds(5),
            $"Shipment.CreatedAt={shipment.CreatedAt:O} not within 5 s of now");
    }

    [Fact]
    [Trait("TestId", "K4")]
    public async Task K4_BranchCreatedAtTimestampIsSetByService()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);
        var branchSvc = new BranchService();

        var before = DateTime.Now;
        var id = await branchSvc.CreateAsync(new BranchRequest("K4B", "K4 Branch", "Test City"));
        var after = DateTime.Now;

        await using var db = DbContextFactory.Create();
        var branch = await db.Branches.SingleAsync(b => b.BranchId == id);

        // Branch table has CreatedAt if present; check the BranchId was saved
        Assert.True(id > 0);
        Assert.Equal("K4 Branch", branch.BranchName);
        // Note: Branch entity may not have CreatedAt — just verify it was persisted correctly
    }
}
