using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FleetLink.Tests;

[Collection("FleetLinkDatabase")]
public sealed class TripStatusTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private readonly ShipmentService shipmentService = new();
    private readonly TripService tripService = new();
    private readonly TripShipmentService tripShipmentService = new();
    private readonly DispatchService dispatchService = new();
    private readonly TripStatusService tripStatusService = new();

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
    [Trait("TestId", "E5.1")]
    [Trait("TestId", "E5.2")]
    [Trait("TestId", "E5.3")]
    [Trait("TestId", "E5.4")]
    [Trait("TestId", "E5.5")]
    public async Task E5_1_To_E5_5_StatusTransitionsAndCompletionFlow()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);
        Assert.True((await tripShipmentService.AddAsync(tripId, fixture.S1Id)).Success);

        // Cannot start or complete while Scheduled
        Assert.False((await tripStatusService.StartAsync(tripId)).Success);
        Assert.False((await tripStatusService.CompleteAsync(tripId, 50m)).Success);

        // Dispatch -> Start -> InTransit
        Assert.True((await dispatchService.DispatchAsync(tripId)).Success);
        Assert.False((await tripStatusService.CompleteAsync(tripId, 50m)).Success);

        var start = await tripStatusService.StartAsync(tripId);
        Assert.True(start.Success, start.ErrorMessage);
        Assert.Equal(TripStatus.InTransit, (await tripService.GetByIdAsync(tripId))!.Status);
        Assert.Equal(ShipmentStatus.InTransit, (await shipmentService.GetByIdAsync(fixture.S1Id))!.Status);

        // E5.3: cancel while InTransit rejected
        var cancelInTransit = await tripService.CancelAsync(tripId);
        Assert.False(cancelInTransit.Success);
        Assert.False(string.IsNullOrWhiteSpace(cancelInTransit.ErrorMessage));
        Assert.Equal(TripStatus.InTransit, (await tripService.GetByIdAsync(tripId))!.Status);

        await Task.Delay(25);
        var complete = await tripStatusService.CompleteAsync(tripId, 120m);
        Assert.True(complete.Success, complete.ErrorMessage);

        await using (var db = DbContextFactory.Create())
        {
            var trip = await db.Trips.SingleAsync(t => t.TripId == tripId);
            var shipment = await db.Shipments.SingleAsync(s => s.ShipmentId == fixture.S1Id);
            var vehicle = await db.Vehicles.SingleAsync(v => v.VehicleId == fixture.Dav1001Id);
            var driver = await db.Drivers.SingleAsync(d => d.DriverId == fixture.DriverOneId);

            Assert.Equal((int)TripStatus.Completed, trip.Status);
            Assert.NotNull(trip.ActualDeparture);
            Assert.NotNull(trip.ActualArrival);
            Assert.True(trip.ActualArrival > trip.ActualDeparture);
            Assert.Equal((int)ShipmentStatus.Delivered, shipment.Status);
            Assert.Equal((int)VehicleStatus.Available, vehicle.Status);
            Assert.Equal((int)DriverStatus.Active, driver.Status);
        }

        // E5.5: completed trip cannot be edited or restarted
        var now = DateTime.Now;
        var editCompleted = await tripService.UpdateAsync(tripId, new TripRequest(
            fixture.Br1Id, fixture.Dav1001Id, fixture.DriverOneId, "A", "B", null, now.AddHours(1), now.AddHours(3), null));
        Assert.False(editCompleted.Success);
        Assert.False((await tripStatusService.StartAsync(tripId)).Success);
    }

    [Fact]
    [Trait("TestId", "E5.6")]
    [Trait("TestId", "E5.7")]
    public async Task E5_6_And_E5_7_CancellingScheduledAndDispatchedTripsRestoresState()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);

        // E5.7: cancel Scheduled trip
        var t1 = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);
        Assert.True((await tripShipmentService.AddAsync(t1, fixture.S1Id)).Success);
        Assert.True((await tripService.CancelAsync(t1)).Success);
        Assert.Equal(ShipmentStatus.Pending, (await shipmentService.GetByIdAsync(fixture.S1Id))!.Status);

        // E5.6: cancel Dispatched trip
        var t2 = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);
        Assert.True((await tripShipmentService.AddAsync(t2, fixture.S1Id)).Success);
        Assert.True((await dispatchService.DispatchAsync(t2)).Success);
        Assert.True((await tripService.CancelAsync(t2)).Success);

        await using var db = DbContextFactory.Create();
        var trip = await db.Trips.Include(t => t.Shipments).SingleAsync(t => t.TripId == t2);
        var vehicle = await db.Vehicles.SingleAsync(v => v.VehicleId == fixture.Dav1001Id);
        var driver = await db.Drivers.SingleAsync(d => d.DriverId == fixture.DriverOneId);
        var s1 = await db.Shipments.SingleAsync(s => s.ShipmentId == fixture.S1Id);

        Assert.Equal((int)TripStatus.Cancelled, trip.Status);
        Assert.Empty(trip.Shipments);
        Assert.Equal((int)VehicleStatus.Available, vehicle.Status);
        Assert.Equal((int)DriverStatus.Active, driver.Status);
        Assert.Equal((int)ShipmentStatus.Pending, s1.Status);
    }
}
