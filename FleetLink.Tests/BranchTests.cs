using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FleetLink.Tests;

[Collection("FleetLinkDatabase")]
public sealed class BranchTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private readonly BranchService branchService = new();
    private readonly LookupService lookupService = new();

    public Task InitializeAsync() => fixture.ResetAndSeedAsync();

    public Task DisposeAsync()
    {
        SessionHelper.Clear();
        return Task.CompletedTask;
    }

    [Fact]
    [Trait("TestId", "C1")]
    public async Task C1_DuplicateBranchCodeRejected()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            branchService.CreateAsync(new BranchRequest("br2", "Duplicate Branch", "Somewhere")));

        Assert.Contains("BranchCode already exists", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "C2")]
    public async Task C2_BranchCodeCannotBeEdited()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            branchService.UpdateAsync(fixture.Br2Id, new BranchRequest("BR9", "Cebu Branch", "Cebu City")));

        Assert.Contains("cannot be changed", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "C3")]
    public async Task C3_HoBranchCannotBeDeactivated()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);
        var branches = await branchService.GetBranchesAsync(includeInactive: true);
        var ho = branches.Single(b => b.BranchCode == "HO");

        var result = await branchService.DeactivateAsync(ho.BranchId, allowActiveUsers: true);

        Assert.False(result.Success);
        Assert.Contains("Head Office", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);

        await using var db = DbContextFactory.Create();
        Assert.True((await db.Branches.SingleAsync(b => b.BranchId == ho.BranchId)).IsActive);
    }

    [Fact]
    [Trait("TestId", "C4")]
    public async Task C4_BranchCannotBeDeactivatedWithActiveVehiclesDriversOrUnfinishedTrips()
    {
        // Use BR2 (non-HO branch) since BR1 has BranchCode "HO" in FleetLinkDB_Test.
        await SessionHelper.LoginAsAsync("disp.br2@test.com", "Test@1234");
        var tripService = new TripService();
        var now = DateTime.Now;
        var tripRes = await tripService.CreateAsync(new TripRequest(
            fixture.Br2Id,
            fixture.Ceb4004Id,
            fixture.DriverBr2Id,
            "Cebu",
            "Mandaue",
            null,
            now.AddHours(2),
            now.AddHours(5),
            50m));
        Assert.True(tripRes.Success, tripRes.ErrorMessage);

        await SessionHelper.LoginAsAsync(Role.Administrator);
        var result = await branchService.DeactivateAsync(fixture.Br2Id, allowActiveUsers: true);

        Assert.False(result.Success);
        Assert.NotNull(result.DeactivationCheck);
        Assert.True(result.DeactivationCheck!.HasBlockingRecords);
        Assert.True(result.DeactivationCheck.ActiveVehicles > 0);
        Assert.True(result.DeactivationCheck.ActiveDrivers > 0);
        Assert.True(result.DeactivationCheck.UnfinishedTrips > 0);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("vehicle", result.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("driver", result.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("trip", result.ErrorMessage!, StringComparison.OrdinalIgnoreCase);

        await using var db = DbContextFactory.Create();
        Assert.True((await db.Branches.SingleAsync(b => b.BranchId == fixture.Br2Id)).IsActive);
    }

    [Fact]
    [Trait("TestId", "C5")]
    public async Task C5_EmptyBranchCanBeDeactivated()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);
        var emptyId = await branchService.CreateAsync(new BranchRequest("MNL", "Manila Branch", "Manila"));

        var result = await branchService.DeactivateAsync(emptyId, allowActiveUsers: false);

        Assert.True(result.Success);
        await using var db = DbContextFactory.Create();
        Assert.False((await db.Branches.SingleAsync(b => b.BranchId == emptyId)).IsActive);
    }

    [Fact]
    [Trait("TestId", "C6")]
    public async Task C6_InactiveBranchesAreNotReturnedByLookups()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);
        var emptyId = await branchService.CreateAsync(new BranchRequest("ILO", "Iloilo Branch", "Iloilo"));
        var deactivated = await branchService.DeactivateAsync(emptyId, allowActiveUsers: true);
        Assert.True(deactivated.Success);

        var activeBranches = await branchService.GetActiveBranchesAsync();
        var filterOptions = await BranchFilterService.GetOptionsAsync(Module.Users);
        Assert.DoesNotContain(activeBranches, b => b.BranchId == emptyId);
        Assert.DoesNotContain(filterOptions, b => b.BranchId == emptyId);

        await SessionHelper.LoginAsAsync("fm.ho@test.com", "Test@1234");
        var fmFilterOptions = await BranchFilterService.GetOptionsAsync(Module.Vehicles);
        Assert.DoesNotContain(fmFilterOptions, b => b.BranchId == emptyId);

        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var dispatcherBranches = await lookupService.GetActiveBranchesAsync();
        Assert.DoesNotContain(dispatcherBranches, b => b.BranchId == emptyId);
    }
}
