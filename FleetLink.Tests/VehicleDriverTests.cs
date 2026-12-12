using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Xunit;

namespace FleetLink.Tests;

[Collection("FleetLinkDatabase")]
public sealed class VehicleDriverTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private readonly VehicleService vehicleService = new();
    private readonly DriverService driverService = new();

    public Task InitializeAsync() => fixture.ResetAndSeedAsync();

    public Task DisposeAsync()
    {
        SessionHelper.Clear();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Admin_CanViewSearchFilterAllBranches_ReadOnlyBlocksWrites()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);

        // Head-office Administrator sees both Br1 and Br2 vehicles & drivers
        var allVehicles = await vehicleService.GetVehiclesAsync();
        Assert.Contains(allVehicles, v => v.VehicleId == fixture.Dav1001Id);
        Assert.Contains(allVehicles, v => v.VehicleId == fixture.Ceb4004Id);

        var filtered = await vehicleService.GetVehiclesAsync(search: "CEB", statusFilter: VehicleStatus.Available, branchFilter: fixture.Br2Id);
        Assert.Single(filtered);
        Assert.Equal(fixture.Ceb4004Id, filtered[0].VehicleId);

        var allDrivers = await driverService.GetDriversAsync();
        Assert.Contains(allDrivers, d => d.DriverId == fixture.DriverOneId);
        Assert.Contains(allDrivers, d => d.DriverId == fixture.DriverBr2Id);

        // ReadOnly role cannot write
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            vehicleService.CreateAsync(new VehicleRequest(
                fixture.Br1Id, "NEW9999", (int)VehicleType.Van, "Test", 1000m,
                DateOnly.FromDateTime(DateTime.Today.AddYears(1)), 10m, 100, (int)VehicleStatus.Available)));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            driverService.CreateAsync(new DriverRequest(
                fixture.Br1Id, "Test Driver", "LIC9999",
                DateOnly.FromDateTime(DateTime.Today.AddYears(1)), "09170000000", (int)DriverStatus.Active)));
    }

    [Fact]
    public async Task FleetManager_BranchScope_OnlySeesOwnBranch()
    {
        await SessionHelper.LoginAsAsync(Role.FleetManager);

        var vehicles = await vehicleService.GetVehiclesAsync();
        Assert.Contains(vehicles, v => v.VehicleId == fixture.Dav1001Id);
        Assert.DoesNotContain(vehicles, v => v.VehicleId == fixture.Ceb4004Id);

        var drivers = await driverService.GetDriversAsync();
        Assert.Contains(drivers, d => d.DriverId == fixture.DriverOneId);
        Assert.DoesNotContain(drivers, d => d.DriverId == fixture.DriverBr2Id);

        // Cannot create in another branch
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            vehicleService.CreateAsync(new VehicleRequest(
                fixture.Br2Id, "BR21111", (int)VehicleType.Van, "Test", 1000m,
                DateOnly.FromDateTime(DateTime.Today.AddYears(1)), 10m, 100, (int)VehicleStatus.Available)));
    }

    [Fact]
    public async Task FleetManager_Vehicle_Crud_Search_Filter_Status_Duplicate_And_SoftDelete()
    {
        await SessionHelper.LoginAsAsync(Role.FleetManager);
        var exp = DateOnly.FromDateTime(DateTime.Today.AddYears(1));

        // Add
        var id = await vehicleService.CreateAsync(new VehicleRequest(
            fixture.Br1Id, "tst-1234", (int)VehicleType.LightTruck, "Isuzu Elf", 2500m,
            exp, 9.5m, 1200, (int)VehicleStatus.Available));
        Assert.True(id > 0);

        // Search & Filter
        var found = await vehicleService.GetVehiclesAsync(search: "TST-1234", statusFilter: VehicleStatus.Available, branchFilter: fixture.Br1Id);
        var item = Assert.Single(found);
        Assert.Equal("TST-1234", item.PlateNo);
        Assert.Equal("Light Truck", item.VehicleTypeName);
        Assert.Equal("Available", item.StatusName);

        // Duplicate plate rejected
        var dupEx = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            vehicleService.CreateAsync(new VehicleRequest(
                fixture.Br1Id, "tst-1234", (int)VehicleType.Van, "Other", 1000m, exp, 10m, 0, (int)VehicleStatus.Available)));
        Assert.Contains("already exists", dupEx.Message, StringComparison.OrdinalIgnoreCase);

        // Edit
        await vehicleService.UpdateAsync(id, new VehicleRequest(
            fixture.Br1Id, "TST-1234", (int)VehicleType.WingVan, "Isuzu Updated", 3000m,
            exp, 8.5m, 1500, (int)VehicleStatus.Available));

        // Status change: Deactivate & Activate
        Assert.Null(await vehicleService.DeactivateAsync(id));
        var inactive = await vehicleService.GetVehiclesAsync(search: "TST-1234", includeInactive: true);
        Assert.Equal((int)VehicleStatus.Inactive, Assert.Single(inactive).StatusCode);

        await vehicleService.ActivateAsync(id);
        var active = await vehicleService.GetVehiclesAsync(search: "TST-1234");
        Assert.Equal((int)VehicleStatus.Available, Assert.Single(active).StatusCode);

        // Vehicle with history (fuel log) deactivates to Inactive
        await using (var db = DbContextFactory.Create())
        {
            db.FuelLogs.Add(new FuelLog
            {
                VehicleId = fixture.Dav1001Id,
                FuelDate = DateTime.Now,
                Liters = 20m,
                TotalCost = 1200m,
                Odometer = 14100,
                KmPerLiter = 10m,
                IsAbnormal = false,
                RecordedByUserId = Session.CurrentUser!.UserId
            });
            await db.SaveChangesAsync();
        }

        Assert.Null(await vehicleService.DeactivateAsync(fixture.Dav1001Id));
        var deactivatedVehicle = await vehicleService.GetVehiclesAsync(search: "DAV 1001", includeInactive: true);
        Assert.Equal((int)VehicleStatus.Inactive, Assert.Single(deactivatedVehicle).StatusCode);
    }

    [Fact]
    public async Task FleetManager_Driver_Crud_Search_Filter_Status_Duplicate_And_SoftDelete()
    {
        await SessionHelper.LoginAsAsync(Role.FleetManager);
        var exp = DateOnly.FromDateTime(DateTime.Today.AddYears(2));

        // Add
        var id = await driverService.CreateAsync(new DriverRequest(
            fixture.Br1Id, "Juan Dela Cruz", "lic-8888", exp, "09171234567", (int)DriverStatus.Active));
        Assert.True(id > 0);

        // Search & Filter
        var found = await driverService.GetDriversAsync(search: "lic-8888", statusFilter: DriverStatus.Active, branchFilter: fixture.Br1Id);
        var item = Assert.Single(found);
        Assert.Equal("LIC-8888", item.LicenseNo);
        Assert.Equal("Active", item.StatusName);

        // Duplicate license rejected
        var dupEx = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            driverService.CreateAsync(new DriverRequest(
                fixture.Br1Id, "Other Driver", "LIC-8888", exp, null, (int)DriverStatus.Active)));
        Assert.Contains("already exists", dupEx.Message, StringComparison.OrdinalIgnoreCase);

        // Edit
        await driverService.UpdateAsync(id, new DriverRequest(
            fixture.Br1Id, "Juan Updated", "LIC-8888", exp, "09180000000", (int)DriverStatus.OnLeave));

        // Deactivate & Activate
        Assert.Null(await driverService.DeactivateAsync(id));
        var inactive = await driverService.GetDriversAsync(search: "LIC-8888", includeInactive: true);
        Assert.Equal((int)DriverStatus.Inactive, Assert.Single(inactive).StatusCode);

        await driverService.ActivateAsync(id);
        var activeDriver = await driverService.GetDriversAsync(search: "LIC-8888");
        Assert.Equal((int)DriverStatus.Active, Assert.Single(activeDriver).StatusCode);

        // Driver with assignment history can still deactivate when not on an unfinished trip
        var assignSvc = new AssignmentService();
        Assert.True((await assignSvc.AssignAsync(
            new AssignmentRequest(fixture.Dav1001Id, fixture.DriverOneId, DateOnly.FromDateTime(DateTime.Now)), false)).Success);

        Assert.Null(await driverService.DeactivateAsync(fixture.DriverOneId));
        var deactivatedDriver = await driverService.GetDriversAsync(search: "D01-11-111111", includeInactive: true);
        Assert.Equal((int)DriverStatus.Inactive, Assert.Single(deactivatedDriver).StatusCode);
    }

    [Fact]
    public async Task UnfinishedTrip_BlocksRetireAndBranchChange_ForVehicleAndDriver()
    {
        await SessionHelper.LoginAsAsync(Role.FleetManager);

        await using (var db = DbContextFactory.Create())
        {
            db.Trips.Add(new Trip
            {
                VehicleId = fixture.Dav1001Id,
                DriverId = fixture.DriverOneId,
                OriginBranchId = fixture.Br1Id,
                DestinationBranchId = fixture.Br2Id,
                Origin = "Davao",
                Destination = "Cebu",
                PlannedDeparture = DateTime.Now.AddHours(1),
                PlannedArrival = DateTime.Now.AddHours(5),
                Status = (int)TripStatus.Dispatched,
                CreatedByUserId = Session.CurrentUser!.UserId
            });
            await db.SaveChangesAsync();
        }

        var vErr = await vehicleService.DeactivateAsync(fixture.Dav1001Id);
        Assert.NotNull(vErr);
        Assert.Contains("unfinished trip", vErr, StringComparison.OrdinalIgnoreCase);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            vehicleService.UpdateAsync(fixture.Dav1001Id, new VehicleRequest(
                fixture.Br1Id, "DAV 1001", (int)VehicleType.Van, "Model", 1000m,
                DateOnly.FromDateTime(DateTime.Today.AddYears(1)), 10m, 14000, (int)VehicleStatus.Inactive)));

        var dErr = await driverService.DeactivateAsync(fixture.DriverOneId);
        Assert.NotNull(dErr);
        Assert.Contains("unfinished trip", dErr, StringComparison.OrdinalIgnoreCase);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            driverService.UpdateAsync(fixture.DriverOneId, new DriverRequest(
                fixture.Br1Id, "Driver One", "D01-11-111111",
                DateOnly.FromDateTime(DateTime.Today.AddYears(1)), null, (int)DriverStatus.Inactive)));
    }
}
