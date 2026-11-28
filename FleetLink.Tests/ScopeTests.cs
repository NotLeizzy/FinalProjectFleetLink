using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FleetLink.Tests;

/// <summary>
/// B1-B5 — Permissions matrix tests (no DB needed).
/// B6-B9, K5 — Role guards: write methods throw UnauthorizedAccessException for wrong roles.
/// H1-H7 — Branch scoping on list/lookup/dashboard queries.
/// D18 — Head-office Fleet Manager sees all branches.
/// </summary>
[Collection("FleetLinkDatabase")]
public sealed class ScopeTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetAndSeedAsync();

    public Task DisposeAsync()
    {
        SessionHelper.Clear();
        return Task.CompletedTask;
    }

    // B1–B9, K5 moved to PermissionTests.cs

    // ══════════════════════════════════════════════════════════════════════════
    // H1-H7  Branch scoping
    // ══════════════════════════════════════════════════════════════════════════

    [Fact]
    [Trait("TestId", "H1")]
    public async Task H1_BranchUserSeesOnlyOwnBranchVehicles()
    {
        // The real Fleet Manager is Br1; DAV 1001/2002/3003 are Br1; CEB 4004 is Br2
        await SessionHelper.LoginAsAsync(Role.FleetManager);
        var fuelSvc = new FuelMonitorService();
        var options = await fuelSvc.GetVehicleOptionsAsync(fixture.Br1Id);
        // Should see Br1 vehicles only (DAV 1001, 2002, 3003 — not CEB 4004 which is Br2)
        Assert.DoesNotContain(options, o => o.VehicleId == fixture.Ceb4004Id);
        Assert.Contains(options, o => o.VehicleId == fixture.Dav1001Id);
    }

    [Fact]
    [Trait("TestId", "H2")]
    public async Task H2_HeadOfficeUserSeesAllBranchVehicles()
    {
        // Real Clerk is HO (BranchId=null)
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var fuelSvc = new FuelMonitorService();
        var options = await fuelSvc.GetVehicleOptionsAsync(null);
        // HO sees all vehicles from all branches
        Assert.Contains(options, o => o.VehicleId == fixture.Dav1001Id);
        Assert.Contains(options, o => o.VehicleId == fixture.Ceb4004Id);
    }

    [Fact]
    [Trait("TestId", "H3")]
    public async Task H3_BranchUserSeesOnlyOwnBranchFuelLogs()
    {
        // Add a fuel log for DAV 1001 (Br1) as HO Clerk (sees all)
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var fuelSvc = new FuelMonitorService();
        await fuelSvc.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, DateTime.Now.AddHours(-1), 40m, 2000m, 14200), confirmWarnings: true);
        await fuelSvc.AddAsync(new FuelLogRequest(fixture.Ceb4004Id, null, DateTime.Now.AddHours(-1), 30m, 1500m, 3100), confirmWarnings: true);

        // Log in as branch clerk (Br1) — only sees Br1 vehicles
        await SessionHelper.LoginAsAsync("clerk.br1@test.com", "Test@1234");
        var branchView = await fuelSvc.GetAsync(fixture.Br1Id, null, null, null, abnormalOnly: false);
        // Should NOT see CEB 4004 log (Br2)
        Assert.DoesNotContain(branchView.Rows, r => r.VehicleId == fixture.Ceb4004Id);
        // Should see Dav1001 log (Br1)
        Assert.Contains(branchView.Rows, r => r.VehicleId == fixture.Dav1001Id);
    }

    [Fact]
    [Trait("TestId", "H4")]
    public async Task H4_BranchDispatcherSeesOnlyOwnBranchShipments()
    {
        // Real Dispatcher is Br1
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var shipSvc = new ShipmentService();
        var shipments = await shipSvc.GetShipmentsAsync(null, null, null, fixture.Br1Id, null, null);

        // All returned shipments should be Br1
        Assert.All(shipments, s => Assert.Equal(fixture.Br1Id, s.BranchId));
        // No BR2 shipments (none seeded in BR2 by default, so just verify count)
        Assert.True(shipments.Count >= 4); // S1-S4 seeded
    }

    [Fact]
    [Trait("TestId", "H5")]
    public async Task H5_BranchUserCannotScopeOutsideOwnBranch()
    {
        // The real Clerk is HO so use the branch clerk test account
        await SessionHelper.LoginAsAsync("clerk.br1@test.com", "Test@1234");
        var fuelSvc = new FuelMonitorService();

        // Requesting a Br2-scoped query should throw UnauthorizedAccessException
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            fuelSvc.GetAsync(fixture.Br2Id, null, null, null, false));
    }

    [Fact]
    [Trait("TestId", "H6")]
    public async Task H6_HeadOfficeDashboardSeesAllBranches()
    {
        // Add fuel logs in both branches so the HO dashboard has something to aggregate
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk); // HO clerk
        var fuelSvc = new FuelMonitorService();
        await fuelSvc.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, DateTime.Now.AddHours(-1), 40m, 2000m, 14200), confirmWarnings: true);
        await fuelSvc.AddAsync(new FuelLogRequest(fixture.Ceb4004Id, null, DateTime.Now.AddHours(-1), 30m, 1500m, 3100), confirmWarnings: true);

        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var dashSvc = new FuelDashboardService();
        var snap = await dashSvc.GetSnapshotAsync(null);

        // Recent entries must include both Br1 and Br2 vehicles
        Assert.Contains(snap.RecentEntries, e => e.PlateNo == "DAV 1001");
        Assert.Contains(snap.RecentEntries, e => e.PlateNo == "CEB 4004");
    }

    [Fact]
    [Trait("TestId", "H7")]
    public async Task H7_AdminDashboardBranchFilterSeesOnlyThatBranch()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);
        var dashSvc = new DashboardService();

        // Br1 filter
        var snapBr1 = await dashSvc.GetSnapshotAsync(fixture.Br1Id);
        Assert.Equal(3, snapBr1.Kpis.TotalVehicles); // DAV 1001, 2002, 3003

        // Br2 filter
        var snapBr2 = await dashSvc.GetSnapshotAsync(fixture.Br2Id);
        Assert.Equal(1, snapBr2.Kpis.TotalVehicles); // CEB 4004 only
    }

    // ══════════════════════════════════════════════════════════════════════════
    // D18  Head-office Fleet Manager sees all branches
    // ══════════════════════════════════════════════════════════════════════════

    [Fact]
    [Trait("TestId", "D18")]
    public async Task D18_HeadOfficeFleetManagerSeesAllBranchVehicles()
    {
        // fm.ho@test.com has BranchId=null (head office)
        await SessionHelper.LoginAsAsync("fm.ho@test.com", "Test@1234");
        var fuelSvc = new FuelMonitorService();
        var options = await fuelSvc.GetVehicleOptionsAsync(null);
        // Should see vehicles from both Br1 and Br2
        Assert.Contains(options, o => o.VehicleId == fixture.Dav1001Id);
        Assert.Contains(options, o => o.VehicleId == fixture.Ceb4004Id);
    }
}
