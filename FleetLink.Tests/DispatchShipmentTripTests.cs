using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Xunit;

namespace FleetLink.Tests;

[Collection("FleetLinkDatabase")]
public sealed class DispatchShipmentTripTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private readonly ShipmentService shipmentService = new();
    private readonly TripService tripService = new();
    private readonly TripShipmentService tripShipmentService = new();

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
    [Trait("TestId", "E1.2")]
    public async Task E1_2_DuplicateShipmentReferenceRejected()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);

        var res = await shipmentService.CreateAsync(new ShipmentRequest(
            fixture.Br1Id, "s1", "Duplicate ref", 100m, CargoType.General, "A", "B"));

        Assert.False(res.Success);
        Assert.Contains("already exists", res.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "E1.3")]
    public async Task E1_3_WeightZeroRejected()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            shipmentService.CreateAsync(new ShipmentRequest(
                fixture.Br1Id, "S-ZERO", "Zero weight", 0m, CargoType.General, "A", "B")));
    }

    [Fact]
    [Trait("TestId", "E1.4")]
    public async Task E1_4_PendingShipmentCanBeEdited()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);

        var res = await shipmentService.UpdateAsync(fixture.S1Id, new ShipmentRequest(
            fixture.Br1Id, "S1", "Updated S1", 1250m, CargoType.General, "Davao", "Digos"));

        Assert.True(res.Success);
        var updated = await shipmentService.GetByIdAsync(fixture.S1Id);
        Assert.NotNull(updated);
        Assert.Equal(1250m, updated!.WeightKg);
        Assert.Equal("Digos", updated.Destination);
    }

    [Fact]
    [Trait("TestId", "E2.1")]
    public async Task E2_1_TripSavedAsScheduled()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);

        var trip = await tripService.GetByIdAsync(tripId);
        Assert.NotNull(trip);
        Assert.Equal(TripStatus.Scheduled, trip!.Status);
    }

    [Fact]
    [Trait("TestId", "E2.3")]
    public async Task E2_3_ArrivalBeforeDepartureRejected()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var now = DateTime.Now;

        await Assert.ThrowsAsync<ArgumentException>(() =>
            tripService.CreateAsync(new TripRequest(
                fixture.Br1Id, fixture.Dav1001Id, fixture.DriverOneId,
                "Davao", "Tagum", null, now.AddHours(5), now.AddHours(2), null)));
    }

    [Fact]
    [Trait("TestId", "E2.4")]
    public async Task E2_4_DepartureInPastRejected()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var now = DateTime.Now;

        await Assert.ThrowsAsync<ArgumentException>(() =>
            tripService.CreateAsync(new TripRequest(
                fixture.Br1Id, fixture.Dav1001Id, fixture.DriverOneId,
                "Davao", "Tagum", null, now.AddHours(-2), now.AddHours(2), null)));
    }

    [Fact]
    [Trait("TestId", "E2.5")]
    public async Task E2_5_SameVehicleOverlappingTripRejected()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var now = DateTime.Now;
        await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId, now.AddHours(2), now.AddHours(6));

        var overlap = await tripService.CreateAsync(new TripRequest(
            fixture.Br1Id, fixture.Dav1001Id, fixture.DriverTwoId,
            "Davao", "Digos", null, now.AddHours(4), now.AddHours(8), null));

        Assert.False(overlap.Success);
        Assert.Contains("vehicle", overlap.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "E2.6")]
    public async Task E2_6_SameDriverOverlappingTripRejected()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var now = DateTime.Now;
        await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId, now.AddHours(2), now.AddHours(6));

        var overlap = await tripService.CreateAsync(new TripRequest(
            fixture.Br1Id, fixture.Dav2002Id, fixture.DriverOneId,
            "Davao", "Digos", null, now.AddHours(4), now.AddHours(8), null));

        Assert.False(overlap.Success);
        Assert.Contains("driver", overlap.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "E2.7")]
    public async Task E2_7_CrossBranchVehicleOrDriverRejected()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var now = DateTime.Now;

        var res = await tripService.CreateAsync(new TripRequest(
            fixture.Br1Id, fixture.Ceb4004Id, fixture.DriverOneId,
            "Davao", "Tagum", null, now.AddHours(2), now.AddHours(5), null));
        Assert.False(res.Success);

        var res2 = await tripService.CreateAsync(new TripRequest(
            fixture.Br1Id, fixture.Dav1001Id, fixture.DriverBr2Id,
            "Davao", "Tagum", null, now.AddHours(2), now.AddHours(5), null));
        Assert.False(res2.Success);
    }

    [Fact]
    [Trait("TestId", "E3.1")]
    [Trait("TestId", "E3.8")]
    public async Task E3_1_And_E3_8_AddingShipmentSetsAssignedAndCannotBeEdited()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);

        var add = await tripShipmentService.AddAsync(tripId, fixture.S1Id);
        Assert.True(add.Success);

        var s1 = await shipmentService.GetByIdAsync(fixture.S1Id);
        Assert.Equal(ShipmentStatus.Assigned, s1!.Status);

        var editBlocked = await shipmentService.UpdateAsync(fixture.S1Id, new ShipmentRequest(
            fixture.Br1Id, "S1", "Try edit", 1000m, CargoType.General, "A", "B"));
        Assert.False(editBlocked.Success);
        Assert.Contains("Pending", editBlocked.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "E3.2")]
    public async Task E3_2_OverloadOnLightTruckRejected()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);
        Assert.True((await tripShipmentService.AddAsync(tripId, fixture.S1Id)).Success);

        var overload = await tripShipmentService.AddAsync(tripId, fixture.S3Id);
        Assert.False(overload.Success);
        Assert.Contains("C5", overload.ErrorMessage);
    }

    [Fact]
    [Trait("TestId", "E3.3")]
    public async Task E3_3_ColdChainOnNonRefrigeratedRejected()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);

        var res = await tripShipmentService.AddAsync(tripId, fixture.S2Id);
        Assert.False(res.Success);
        Assert.Contains("Refrigerated", res.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "E3.4")]
    public async Task E3_4_OversizedOnLightTruckRejected()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);

        var res = await tripShipmentService.AddAsync(tripId, fixture.S4Id);
        Assert.False(res.Success);
        Assert.Contains("Oversized", res.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "E3.5")]
    public async Task E3_5_ColdChainOnRefrigeratedAllowed()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav2002Id, fixture.DriverOneId);

        var res = await tripShipmentService.AddAsync(tripId, fixture.S2Id);
        Assert.True(res.Success, res.ErrorMessage);
    }

    [Fact]
    [Trait("TestId", "E3.6")]
    public async Task E3_6_RemovingShipmentReturnsToPending()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripId = await CreateTripAsync(fixture.Dav1001Id, fixture.DriverOneId);
        Assert.True((await tripShipmentService.AddAsync(tripId, fixture.S1Id)).Success);

        var rem = await tripShipmentService.RemoveAsync(tripId, fixture.S1Id);
        Assert.True(rem.Success);
        Assert.Equal(ShipmentStatus.Pending, (await shipmentService.GetByIdAsync(fixture.S1Id))!.Status);
    }
}
