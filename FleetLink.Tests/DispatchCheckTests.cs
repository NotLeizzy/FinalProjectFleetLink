using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FleetLink.Tests;

[Collection("FleetLinkDatabase")]
public sealed class DispatchCheckTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private readonly TripService tripService = new();
    private readonly TripShipmentService tripShipmentService = new();
    private readonly DispatchService dispatchService = new();

    public Task InitializeAsync() => fixture.ResetAndSeedAsync();

    public Task DisposeAsync()
    {
        SessionHelper.Clear();
        return Task.CompletedTask;
    }

    private async Task<int> CreateTripAsync(
        int vehicleId,
        int driverId,
        DateTime? dep = null,
        DateTime? arr = null)
    {
        var now = DateTime.Now;
        var res = await tripService.CreateAsync(new TripRequest(
            fixture.Br1Id,
            vehicleId,
            driverId,
            "Davao Depot",
            "Tagum Hub",
            null,
            dep ?? now.AddHours(2),
            arr ?? now.AddHours(6),
            60m));
        Assert.True(res.Success, res.ErrorMessage);
        var trips = await tripService.GetTripsAsync(null, null, null, vehicleId, fixture.Br1Id, showCompletedCancelled: false);
        return trips.OrderByDescending(t => t.TripId).First().TripId;
    }

    [Fact]
    [Trait("TestId", "E4.1")]
    public async Task E4_1_DispatchWithNoShipmentsFails()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);

        var res = await dispatchService.DispatchAsync(tripId);
        Assert.False(res.Success);
        Assert.Contains(res.Checks, c => c.Code == "C8" && !c.Passed);
    }

    [Fact]
    [Trait("TestId", "E4.2")]
    public async Task E4_2_ExpiredRegistrationFailsC3()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav3003Id, fixture.DriverOneId);
        Assert.True((await tripShipmentService.AddAsync(tripId, fixture.S1Id)).Success);

        var res = await dispatchService.DispatchAsync(tripId);
        Assert.False(res.Success);
        Assert.Contains(res.Checks, c => c.Code == "C3" && !c.Passed);
    }

    [Fact]
    [Trait("TestId", "E4.3")]
    public async Task E4_3_ExpiredLicenseFailsC4()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverThreeId);
        Assert.True((await tripShipmentService.AddAsync(tripId, fixture.S1Id)).Success);

        var res = await dispatchService.DispatchAsync(tripId);
        Assert.False(res.Success);
        Assert.Contains(res.Checks, c => c.Code == "C4" && !c.Passed);
    }

    [Fact]
    [Trait("TestId", "C1")]
    [Trait("TestId", "C2")]
    public async Task C1_C2_UnavailableVehicleOrInactiveDriverFailsDispatch()
    {
        await using (var db = DbContextFactory.Create())
        {
            var v = await db.Vehicles.SingleAsync(x => x.VehicleId == fixture.Dav1001Id);
            v.Status = (int)VehicleStatus.InMaintenance;
            var d = await db.Drivers.SingleAsync(x => x.DriverId == fixture.DriverOneId);
            d.Status = (int)DriverStatus.OnLeave;
            await db.SaveChangesAsync();
        }

        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);
        Assert.True((await tripShipmentService.AddAsync(tripId, fixture.S1Id)).Success);

        var res = await dispatchService.DispatchAsync(tripId);
        Assert.False(res.Success);
        Assert.Contains(res.Checks, c => c.Code == "C1" && !c.Passed);
        Assert.Contains(res.Checks, c => c.Code == "C2" && !c.Passed);
    }

    [Fact]
    [Trait("TestId", "C5")]
    [Trait("TestId", "C6")]
    public async Task C5_C6_CapacityAndCargoCheckedAtDispatchTime()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);
        Assert.True((await tripShipmentService.AddAsync(tripId, fixture.S1Id)).Success);

        // Simulate shipment/vehicle mismatch before dispatch to verify C5 and C6 run at dispatch time.
        await using (var db = DbContextFactory.Create())
        {
            var s1 = await db.Shipments.SingleAsync(s => s.ShipmentId == fixture.S1Id);
            s1.WeightKg = 4000m;
            s1.CargoType = (int)CargoType.ColdChain;
            await db.SaveChangesAsync();
        }

        var res = await dispatchService.DispatchAsync(tripId);
        Assert.False(res.Success);
        Assert.Contains(res.Checks, c => c.Code == "C5" && !c.Passed);
        Assert.Contains(res.Checks, c => c.Code == "C6" && !c.Passed);

        await using (var verifyDb = DbContextFactory.Create())
        {
            var trip = await verifyDb.Trips.SingleAsync(t => t.TripId == tripId);
            Assert.Equal((int)TripStatus.Scheduled, trip.Status);
            Assert.False(await verifyDb.Dispatches.AnyAsync(d => d.TripId == tripId));
        }
    }

    [Fact]
    [Trait("TestId", "C7")]
    public async Task C7_OverdueMaintenanceByDateOrOdometerFailsDispatch()
    {
        var mo = await SessionHelper.LoginAsAsync(Role.MaintenanceOfficer);
        await using (var db = DbContextFactory.Create())
        {
            db.Maintenances.Add(new Maintenance
            {
                VehicleId = fixture.Dav1001Id,
                MaintenanceType = (int)MaintenanceType.Preventive,
                ScheduledDate = DateOnly.FromDateTime(DateTime.Now).AddDays(-1),
                Status = (int)MaintenanceStatus.Scheduled,
                ScheduledByUserId = mo.UserId
            });
            await db.SaveChangesAsync();
        }

        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);
        Assert.True((await tripShipmentService.AddAsync(tripId, fixture.S1Id)).Success);

        var resDate = await dispatchService.DispatchAsync(tripId);
        Assert.False(resDate.Success);
        Assert.Contains(resDate.Checks, c => c.Code == "C7" && !c.Passed);

        // Case 2: ScheduledDate in future, but DueOdometer <= CurrentOdometer (9500)
        await using (var db = DbContextFactory.Create())
        {
            var m = await db.Maintenances.SingleAsync(x => x.VehicleId == fixture.Dav1001Id);
            m.ScheduledDate = DateOnly.FromDateTime(DateTime.Now).AddDays(10);
            m.DueOdometer = 9500;
            await db.SaveChangesAsync();
        }

        var resOdo = await dispatchService.DispatchAsync(tripId);
        Assert.False(resOdo.Success);
        Assert.Contains(resOdo.Checks, c => c.Code == "C7" && !c.Passed);
    }

    [Fact]
    [Trait("TestId", "E4.5")]
    [Trait("TestId", "E4.6")]
    public async Task E4_5_And_E4_6_ValidDispatchAndSecondDispatchRejected()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);
        Assert.True((await tripShipmentService.AddAsync(tripId, fixture.S1Id)).Success);

        var res = await dispatchService.DispatchAsync(tripId);
        Assert.True(res.Success, res.ErrorMessage);

        await using (var db = DbContextFactory.Create())
        {
            var trip = await db.Trips.SingleAsync(t => t.TripId == tripId);
            var vehicle = await db.Vehicles.SingleAsync(v => v.VehicleId == fixture.Dav1001Id);
            var driver = await db.Drivers.SingleAsync(d => d.DriverId == fixture.DriverOneId);
            var dispatch = await db.Dispatches.SingleAsync(d => d.TripId == tripId);

            Assert.Equal((int)TripStatus.Dispatched, trip.Status);
            Assert.Equal((int)VehicleStatus.OnTrip, vehicle.Status);
            Assert.Equal((int)DriverStatus.OnTrip, driver.Status);
            Assert.False(string.IsNullOrWhiteSpace(dispatch.CheckSummary));
        }

        var second = await dispatchService.DispatchAsync(tripId);
        Assert.False(second.Success);

        // Also test unique constraint catch when Trip status is forced back to Scheduled with an existing Dispatch row.
        await using (var db = DbContextFactory.Create())
        {
            var trip = await db.Trips.Include(t => t.Vehicle).Include(t => t.Driver).SingleAsync(t => t.TripId == tripId);
            trip.Status = (int)TripStatus.Scheduled;
            trip.Vehicle.Status = (int)VehicleStatus.Available;
            trip.Driver.Status = (int)DriverStatus.Active;
            await db.SaveChangesAsync();
        }

        var uniqueViolation = await dispatchService.DispatchAsync(tripId);
        Assert.False(uniqueViolation.Success);
        Assert.Contains("already dispatched", uniqueViolation.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }
}
