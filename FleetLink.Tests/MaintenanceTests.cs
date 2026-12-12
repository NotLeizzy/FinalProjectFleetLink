using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FleetLink.Tests;

[Collection("FleetLinkDatabase")]
public sealed class MaintenanceTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private readonly MaintenanceService maintenanceService = new();
    private readonly MaintenanceWorkService workService = new();
    private readonly TripService tripService = new();
    private readonly TripShipmentService tripShipmentService = new();
    private readonly DispatchService dispatchService = new();

    public Task InitializeAsync() => fixture.ResetAndSeedAsync();

    public Task DisposeAsync()
    {
        SessionHelper.Clear();
        return Task.CompletedTask;
    }

    private async Task<int> ScheduleAsync(int vehicleId, DateOnly date, int? dueOdo = null)
    {
        var res = await maintenanceService.ScheduleAsync(new MaintenanceRequest(
            vehicleId, MaintenanceType.Preventive, date, dueOdo, "Test maintenance"));
        Assert.True(res.Success, res.ErrorMessage);
        // Pass the current user's BranchId so ValidateBranch doesn't throw for branch-scoped users.
        var branchId = FinalProjectFleetLink.Helpers.Session.CurrentUser?.BranchId;
        var list = await maintenanceService.GetMaintenanceAsync(null, null, null, branchId, null, null, false, true);
        return list.OrderByDescending(m => m.MaintenanceId).First().MaintenanceId;
    }

    [Fact]
    [Trait("TestId", "F1")]
    public async Task F1_PastScheduledDateRejected()
    {
        await SessionHelper.LoginAsAsync(Role.MaintenanceOfficer);
        var yesterday = DateOnly.FromDateTime(DateTime.Now).AddDays(-1);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            maintenanceService.ScheduleAsync(new MaintenanceRequest(
                fixture.Dav1001Id, MaintenanceType.Preventive, yesterday, null, null)));
    }

    [Fact]
    [Trait("TestId", "F2")]
    public async Task F2_DueOdometerLowerThanCurrentRejected()
    {
        await SessionHelper.LoginAsAsync(Role.MaintenanceOfficer);
        var tomorrow = DateOnly.FromDateTime(DateTime.Now).AddDays(1);

        var res = await maintenanceService.ScheduleAsync(new MaintenanceRequest(
            fixture.Dav1001Id, MaintenanceType.Preventive, tomorrow, 9000, null));

        Assert.False(res.Success);
        Assert.Contains("greater than", res.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "F3")]
    [Trait("TestId", "F4")]
    public async Task F3_And_F4_ValidRecordSavedAsScheduledAndDuplicateRejected()
    {
        await SessionHelper.LoginAsAsync(Role.MaintenanceOfficer);
        var date = DateOnly.FromDateTime(DateTime.Now).AddDays(3);

        var id = await ScheduleAsync(fixture.Dav1001Id, date, 12000);
        var saved = await maintenanceService.GetByIdAsync(id);
        Assert.NotNull(saved);
        Assert.Equal(MaintenanceStatus.Scheduled, saved!.Status);

        var dup = await maintenanceService.ScheduleAsync(new MaintenanceRequest(
            fixture.Dav1001Id, MaintenanceType.Preventive, date, 12500, null));
        Assert.False(dup.Success);
        Assert.Contains("already exists", dup.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "F7")]
    [Trait("TestId", "F8")]
    public async Task F7_And_F8_CannotCompleteWithoutStartWorkAndStartSetsInProgress()
    {
        await SessionHelper.LoginAsAsync(Role.MaintenanceOfficer);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var id = await ScheduleAsync(fixture.Dav1001Id, today);

        var completeBeforeStart = await workService.RecordServiceAsync(id, new ServiceRecordRequest(today, 9600, 1500m, null));
        Assert.False(completeBeforeStart.Success);
        Assert.Contains("Start Work", completeBeforeStart.ErrorMessage, StringComparison.OrdinalIgnoreCase);

        var start = await workService.StartWorkAsync(id);
        Assert.True(start.Success, start.ErrorMessage);

        await using var db = DbContextFactory.Create();
        var item = await db.Maintenances.SingleAsync(m => m.MaintenanceId == id);
        var vehicle = await db.Vehicles.SingleAsync(v => v.VehicleId == fixture.Dav1001Id);
        Assert.Equal((int)MaintenanceStatus.InProgress, item.Status);
        Assert.Equal((int)VehicleStatus.InMaintenance, vehicle.Status);
    }

    [Fact]
    [Trait("TestId", "F9")]
    public async Task F9_StartWorkOnOnTripVehicleRejected()
    {
        await SessionHelper.LoginAsAsync(Role.MaintenanceOfficer);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var id = await ScheduleAsync(fixture.Dav1001Id, today.AddDays(1));

        await using (var db = DbContextFactory.Create())
        {
            var vehicle = await db.Vehicles.SingleAsync(v => v.VehicleId == fixture.Dav1001Id);
            vehicle.Status = (int)VehicleStatus.OnTrip;
            await db.SaveChangesAsync();
        }

        var start = await workService.StartWorkAsync(id);
        Assert.False(start.Success);
        Assert.Contains("trip", start.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "F10")]
    public async Task F10_CompletingWithoutDateOrOdometerGivesFriendlyError()
    {
        await SessionHelper.LoginAsAsync(Role.MaintenanceOfficer);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var id = await ScheduleAsync(fixture.Dav1001Id, today);
        Assert.True((await workService.StartWorkAsync(id)).Success);

        var noDate = await workService.RecordServiceAsync(id, new ServiceRecordRequest(default, 9600, null, null));
        Assert.False(noDate.Success);
        Assert.Contains("Completed date", noDate.ErrorMessage, StringComparison.OrdinalIgnoreCase);

        var badOdo = await workService.RecordServiceAsync(id, new ServiceRecordRequest(today, -1, null, null));
        Assert.False(badOdo.Success);
        Assert.Contains("Odometer", badOdo.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "F11")]
    public async Task F11_CompletingUpdatesOdometerOnlyIfHigherAndFreesVehicleOnlyWithNoOtherInProgress()
    {
        await SessionHelper.LoginAsAsync(Role.MaintenanceOfficer);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var m1 = await ScheduleAsync(fixture.Dav1001Id, today);
        var m2 = await maintenanceService.ScheduleAsync(new MaintenanceRequest(
            fixture.Dav1001Id, MaintenanceType.Repair, today, null, "Second"));
        Assert.True(m2.Success);
        var m2Id = (await maintenanceService.GetMaintenanceAsync(null, MaintenanceType.Repair, null, fixture.Br1Id, null, null, false, false))
            .Single().MaintenanceId;

        Assert.True((await workService.StartWorkAsync(m1)).Success);
        Assert.True((await workService.StartWorkAsync(m2Id)).Success);

        // Complete m1 with lower odometer (9000 < 9500): odometer must stay 9500, vehicle stays InMaintenance due to m2
        Assert.True((await workService.RecordServiceAsync(m1, new ServiceRecordRequest(today, 9000, 500m, null))).Success);
        await using (var db = DbContextFactory.Create())
        {
            var v = await db.Vehicles.SingleAsync(x => x.VehicleId == fixture.Dav1001Id);
            Assert.Equal(9500, v.CurrentOdometer);
            Assert.Equal((int)VehicleStatus.InMaintenance, v.Status);
        }

        // Complete m2 with higher odometer (9800): odometer rises to 9800, vehicle becomes Available
        Assert.True((await workService.RecordServiceAsync(m2Id, new ServiceRecordRequest(today, 9800, 1200m, null))).Success);
        await using (var db = DbContextFactory.Create())
        {
            var v = await db.Vehicles.SingleAsync(x => x.VehicleId == fixture.Dav1001Id);
            Assert.Equal(9800, v.CurrentOdometer);
            Assert.Equal((int)VehicleStatus.Available, v.Status);
        }
    }

    [Fact]
    [Trait("TestId", "F6")]
    [Trait("TestId", "F13")]
    public async Task F6_And_F13_OverdueMaintenanceBlocksDispatchAndPassesAfterCompletion()
    {
        var mo = await SessionHelper.LoginAsAsync(Role.MaintenanceOfficer);
        var today = DateOnly.FromDateTime(DateTime.Now);
        int mId;
        await using (var db = DbContextFactory.Create())
        {
            var m = new Maintenance
            {
                VehicleId = fixture.Dav1001Id,
                MaintenanceType = (int)MaintenanceType.Preventive,
                ScheduledDate = today.AddDays(-1),
                Status = (int)MaintenanceStatus.Scheduled,
                ScheduledByUserId = mo.UserId
            };
            db.Maintenances.Add(m);
            await db.SaveChangesAsync();
            mId = m.MaintenanceId;
        }

        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var now = DateTime.Now;
        Assert.True((await tripService.CreateAsync(new TripRequest(
            fixture.Br1Id, fixture.Dav1001Id, fixture.DriverOneId, "A", "B", null, now.AddHours(2), now.AddHours(5), null))).Success);
        var tripId = (await tripService.GetTripsAsync(null, null, null, fixture.Dav1001Id, fixture.Br1Id, false)).Single().TripId;
        Assert.True((await tripShipmentService.AddAsync(tripId, fixture.S1Id)).Success);

        var blocked = await dispatchService.DispatchAsync(tripId);
        Assert.False(blocked.Success);
        Assert.Contains(blocked.Checks, c => c.Code == "C7" && !c.Passed);

        await SessionHelper.LoginAsAsync(Role.MaintenanceOfficer);
        Assert.True((await workService.StartWorkAsync(mId)).Success);
        Assert.True((await workService.RecordServiceAsync(mId, new ServiceRecordRequest(today, 9600, 1000m, "Done"))).Success);

        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var passed = await dispatchService.DispatchAsync(tripId);
        Assert.True(passed.Success, passed.ErrorMessage);
    }

    [Fact]
    [Trait("TestId", "F14")]
    [Trait("TestId", "F15")]
    public async Task F14_And_F15_CancellingScheduledAndInProgressFreesVehicle()
    {
        await SessionHelper.LoginAsAsync(Role.MaintenanceOfficer);
        var today = DateOnly.FromDateTime(DateTime.Now);

        var mSched = await ScheduleAsync(fixture.Dav1001Id, today);
        Assert.True((await maintenanceService.CancelAsync(mSched, "No longer needed")).Success);
        Assert.Equal(MaintenanceStatus.Cancelled, (await maintenanceService.GetByIdAsync(mSched))!.Status);

        var mProg = await ScheduleAsync(fixture.Dav1001Id, today.AddDays(1));
        Assert.True((await workService.StartWorkAsync(mProg)).Success);
        Assert.True((await maintenanceService.CancelAsync(mProg, "Cancelled in workshop")).Success);

        await using var db = DbContextFactory.Create();
        var v = await db.Vehicles.SingleAsync(x => x.VehicleId == fixture.Dav1001Id);
        Assert.Equal((int)VehicleStatus.Available, v.Status);
    }

    [Fact]
    [Trait("TestId", "F16")]
    [Trait("TestId", "F17")]
    public async Task F16_And_F17_FleetManagerIsViewOnlyAndCannotModifyMaintenance()
    {
        await SessionHelper.LoginAsAsync(Role.MaintenanceOfficer);
        var tomorrow = DateOnly.FromDateTime(DateTime.Now).AddDays(1);
        var id = await ScheduleAsync(fixture.Dav1001Id, tomorrow, 11000);

        await SessionHelper.LoginAsAsync(Role.FleetManager);
        var list = await maintenanceService.GetMaintenanceAsync(null, null, null, fixture.Br1Id, null, null, false, true);
        Assert.Contains(list, m => m.MaintenanceId == id);
        Assert.NotNull(await maintenanceService.GetVehicleHistoryAsync(fixture.Dav1001Id));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            maintenanceService.ScheduleAsync(new MaintenanceRequest(
                fixture.Dav1001Id, MaintenanceType.Preventive, tomorrow.AddDays(2), 11500, null)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            maintenanceService.EditAsync(id, new MaintenanceRequest(
                fixture.Dav1001Id, MaintenanceType.Inspection, tomorrow.AddDays(1), 11500, "Updated")));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            maintenanceService.CancelAsync(id, "Rescheduled"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => workService.StartWorkAsync(id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            workService.RecordServiceAsync(id, new ServiceRecordRequest(tomorrow, 10000, null, null)));
    }
}
