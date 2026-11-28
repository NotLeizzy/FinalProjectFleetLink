using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FleetLink.Tests;

[Collection("FleetLinkDatabase")]
public sealed class FleetTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private readonly AssignmentService assignmentService = new();

    public Task InitializeAsync() => fixture.ResetAndSeedAsync();

    public Task DisposeAsync()
    {
        SessionHelper.Clear();
        return Task.CompletedTask;
    }

    [Fact(Skip = "Not implemented: VehicleService does not exist yet (MainForm routes Module.Vehicles to PlaceholderControl).")]
    [Trait("TestId", "D1")]
    public void D1_DuplicatePlateRejectedAndStoredUppercase_NotImplemented() { }

    [Fact(Skip = "Not implemented: VehicleService does not exist yet (MainForm routes Module.Vehicles to PlaceholderControl).")]
    [Trait("TestId", "D2")]
    public void D2_CapacityZeroRejected_NotImplemented() { }

    [Fact(Skip = "Not implemented: VehicleService does not exist yet (MainForm routes Module.Vehicles to PlaceholderControl).")]
    [Trait("TestId", "D3")]
    public void D3_ExpectedKmPerLiterZeroRejected_NotImplemented() { }

    [Fact(Skip = "Not implemented: VehicleService does not exist yet (MainForm routes Module.Vehicles to PlaceholderControl).")]
    [Trait("TestId", "D4")]
    public void D4_OdometerCannotBeLoweredOnEdit_NotImplemented() { }

    [Fact(Skip = "Not implemented: VehicleService does not exist yet (MainForm routes Module.Vehicles to PlaceholderControl).")]
    [Trait("TestId", "D5")]
    public void D5_ExpiredRegistrationSavesWithWarning_NotImplemented() { }

    [Fact(Skip = "Not implemented: VehicleService and DriverService do not exist yet (MainForm routes Modules Vehicles/Drivers to PlaceholderControl).")]
    [Trait("TestId", "D6")]
    public void D6_OnTripCannotBeSetManuallyOnVehicleOrDriver_NotImplemented() { }

    [Fact(Skip = "Not implemented: DriverService does not exist yet (MainForm routes Module.Drivers to PlaceholderControl).")]
    [Trait("TestId", "D8")]
    public void D8_DuplicateLicenseRejected_NotImplemented() { }

    [Fact(Skip = "Not implemented: DriverService does not exist yet (MainForm routes Module.Drivers to PlaceholderControl).")]
    [Trait("TestId", "D9")]
    public void D9_ExpiredLicenseSavesWithWarning_NotImplemented() { }

    [Fact]
    [Trait("TestId", "D10")]
    public async Task D10_AssignmentCreated()
    {
        await SessionHelper.LoginAsAsync(Role.FleetManager);
        var today = DateOnly.FromDateTime(DateTime.Now);

        var result = await assignmentService.AssignAsync(
            new AssignmentRequest(fixture.Dav1001Id, fixture.DriverOneId, today),
            confirmWarnings: false);

        Assert.True(result.Success);
        var current = await assignmentService.GetCurrentAssignmentsAsync(fixture.Br1Id);
        var row = Assert.Single(current, item => item.VehicleId == fixture.Dav1001Id);
        Assert.Equal(fixture.DriverOneId, row.DriverId);
        Assert.Null(row.EndDate);
    }

    [Fact]
    [Trait("TestId", "D11")]
    public async Task D11_SecondCurrentDriverForVehicleRejected()
    {
        await SessionHelper.LoginAsAsync(Role.FleetManager);
        var today = DateOnly.FromDateTime(DateTime.Now);
        Assert.True((await assignmentService.AssignAsync(
            new AssignmentRequest(fixture.Dav1001Id, fixture.DriverOneId, today), false)).Success);

        var second = await assignmentService.AssignAsync(
            new AssignmentRequest(fixture.Dav1001Id, fixture.DriverTwoId, today), false);

        Assert.False(second.Success);
        Assert.Contains("already has a current assignment", second.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "D12")]
    public async Task D12_SecondCurrentVehicleForDriverRejected()
    {
        await SessionHelper.LoginAsAsync(Role.FleetManager);
        var today = DateOnly.FromDateTime(DateTime.Now);
        Assert.True((await assignmentService.AssignAsync(
            new AssignmentRequest(fixture.Dav1001Id, fixture.DriverOneId, today), false)).Success);

        var second = await assignmentService.AssignAsync(
            new AssignmentRequest(fixture.Dav2002Id, fixture.DriverOneId, today), false);

        Assert.False(second.Success);
        Assert.Contains("already has a current assignment", second.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "D13")]
    public async Task D13_DriverFromAnotherBranchCannotBeAssigned()
    {
        await SessionHelper.LoginAsAsync("fm.ho@test.com", "Test@1234");
        var today = DateOnly.FromDateTime(DateTime.Now);

        var result = await assignmentService.AssignAsync(
            new AssignmentRequest(fixture.Dav1001Id, fixture.DriverBr2Id, today),
            confirmWarnings: false);

        Assert.False(result.Success);
        Assert.Contains("same branch", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "D14")]
    public async Task D14_ReassignEndsOldAndCreatesNewInOneTransactionWithRollbackOnFailure()
    {
        await SessionHelper.LoginAsAsync(Role.FleetManager);
        var today = DateOnly.FromDateTime(DateTime.Now);
        Assert.True((await assignmentService.AssignAsync(
            new AssignmentRequest(fixture.Dav1001Id, fixture.DriverOneId, today.AddDays(-2)), false)).Success);

        // Simulate failure on the INSERT step (second write in ReassignAsync) via a temporary SQL trigger.
        await using (var db = DbContextFactory.Create())
        {
            await db.Database.ExecuteSqlRawAsync(@"
                CREATE OR ALTER TRIGGER TR_Test_FailVehicleAssignmentInsert
                ON VehicleAssignment
                AFTER INSERT
                AS
                BEGIN
                    RAISERROR('Simulated second-step insert failure', 16, 1);
                END");
        }

        try
        {
            await Assert.ThrowsAnyAsync<Exception>(() =>
                assignmentService.ReassignAsync(
                    new AssignmentRequest(fixture.Dav1001Id, fixture.DriverTwoId, today),
                    confirmWarnings: false));
        }
        finally
        {
            await using var cleanupDb = DbContextFactory.Create();
            await cleanupDb.Database.ExecuteSqlRawAsync("DROP TRIGGER IF EXISTS TR_Test_FailVehicleAssignmentInsert");
        }

        // First step (setting EndDate on DriverOne's row) must have rolled back.
        await using (var verifyDb = DbContextFactory.Create())
        {
            var rows = await verifyDb.VehicleAssignments
                .Where(a => a.VehicleId == fixture.Dav1001Id)
                .ToListAsync();
            var onlyRow = Assert.Single(rows);
            Assert.Equal(fixture.DriverOneId, onlyRow.DriverId);
            Assert.Null(onlyRow.EndDate);
        }

        // Now verify normal ReassignAsync succeeds atomically when no failure occurs.
        var ok = await assignmentService.ReassignAsync(
            new AssignmentRequest(fixture.Dav1001Id, fixture.DriverTwoId, today),
            confirmWarnings: false);
        Assert.True(ok.Success);

        await using (var verifyDb = DbContextFactory.Create())
        {
            var rows = await verifyDb.VehicleAssignments
                .Where(a => a.VehicleId == fixture.Dav1001Id)
                .OrderBy(a => a.AssignmentId)
                .ToListAsync();
            Assert.Equal(2, rows.Count);
            Assert.Equal(fixture.DriverOneId, rows[0].DriverId);
            Assert.NotNull(rows[0].EndDate);
            Assert.Equal(fixture.DriverTwoId, rows[1].DriverId);
            Assert.Null(rows[1].EndDate);
        }
    }

    [Fact(Skip = "Not implemented: VehicleService does not exist yet (MainForm routes Module.Vehicles to PlaceholderControl).")]
    [Trait("TestId", "D15")]
    public void D15_VehicleWithCurrentAssignmentOrUnfinishedTripCannotBeDeactivated_NotImplemented() { }
}
