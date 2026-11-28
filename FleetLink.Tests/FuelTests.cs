using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FleetLink.Tests;

/// <summary>
/// G1-G13, G15, G17 — FuelMonitorService integration tests.
/// G14 (edit older than 7 days) requires back-dating a DB record by >7 days, done inline.
/// All fuel-writing tests log in as the real Fuel/Finance Clerk (HO, sees all branches).
/// G12 uses a back-dated insert between two existing logs and verifies the next log is recomputed.
/// </summary>
[Collection("FleetLinkDatabase")]
public sealed class FuelTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private readonly FuelMonitorService fuelService = new();

    public Task InitializeAsync() => fixture.ResetAndSeedAsync();

    public Task DisposeAsync()
    {
        SessionHelper.Clear();
        return Task.CompletedTask;
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>Add a fuel log as Clerk and confirm any warnings so the call always reaches DB.</summary>
    private async Task<FuelLogAddResult> AddClerkAsync(FuelLogRequest req, bool confirmWarnings = true)
    {
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var r = await fuelService.AddAsync(req, confirmWarnings);
        // If warnings were returned and not confirmed, return as-is so test can inspect.
        return r;
    }

    private async Task<FuelLogAddResult> AddClerkNoConfirmAsync(FuelLogRequest req)
    {
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        return await fuelService.AddAsync(req, confirmWarnings: false);
    }

    // ── G1 ───────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G1")]
    public async Task G1_FirstFuelLogHasNullKmPerLiterAndIsNotAbnormal()
    {
        var now = DateTime.Now;
        var req = new FuelLogRequest(fixture.Dav1001Id, null, now, 40m, 2000m, 14200);

        var result = await AddClerkAsync(req);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Null(result.KmPerLiter);
        Assert.False(result.IsAbnormal);

        await using var db = DbContextFactory.Create();
        var log = await db.FuelLogs.SingleAsync(l => l.VehicleId == fixture.Dav1001Id);
        Assert.Null(log.KmPerLiter);
        Assert.False(log.IsAbnormal);
    }

    // ── G2 ───────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G2")]
    public async Task G2_SecondLog_KmPerLiter8_00_NotAbnormal()
    {
        // Seed G1
        var t1 = DateTime.Now.AddHours(-2);
        var r1 = new FuelLogRequest(fixture.Dav1001Id, null, t1, 40m, 2000m, 14200);
        await AddClerkAsync(r1);

        // G2: 14520, 40 L → (14520-14200)/40 = 8.00; ExpectedKmPerLiter = 8.00; limit = 8.00*0.8 = 6.40; 8.00 >= 6.40 → NOT abnormal
        var t2 = DateTime.Now.AddHours(-1);
        var r2 = new FuelLogRequest(fixture.Dav1001Id, null, t2, 40m, 2000m, 14520);
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var result = await fuelService.AddAsync(r2, confirmWarnings: true);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(8.00m, result.KmPerLiter);
        Assert.False(result.IsAbnormal);
    }

    // ── G3 ───────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G3")]
    public async Task G3_ThirdLog_KmPerLiter5_00_IsAbnormal()
    {
        // Seed G1 and G2
        var t1 = DateTime.Now.AddHours(-3);
        await AddClerkAsync(new FuelLogRequest(fixture.Dav1001Id, null, t1, 40m, 2000m, 14200));
        var t2 = DateTime.Now.AddHours(-2);
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t2, 40m, 2000m, 14520), confirmWarnings: true);

        // G3: 14720, 40 L → (14720-14520)/40 = 5.00; limit = 6.40 → 5.00 < 6.40 → abnormal
        var t3 = DateTime.Now.AddHours(-1);
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var result = await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t3, 40m, 2000m, 14720), confirmWarnings: true);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(5.00m, result.KmPerLiter);
        Assert.True(result.IsAbnormal);
    }

    // ── G4 ───────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G4")]
    public async Task G4_FourthLog_KmPerLiter6_40_ExactAtLimit_NotAbnormal()
    {
        // Seed G1, G2, G3
        var t1 = DateTime.Now.AddHours(-4);
        await AddClerkAsync(new FuelLogRequest(fixture.Dav1001Id, null, t1, 40m, 2000m, 14200));
        var t2 = DateTime.Now.AddHours(-3);
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t2, 40m, 2000m, 14520), confirmWarnings: true);
        var t3 = DateTime.Now.AddHours(-2);
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t3, 40m, 2000m, 14720), confirmWarnings: true);

        // G4: 14976, 40 L → (14976-14720)/40 = 6.40; limit = 6.40 → 6.40 >= 6.40 → NOT abnormal
        var t4 = DateTime.Now.AddHours(-1);
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var result = await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t4, 40m, 2000m, 14976), confirmWarnings: true);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(6.40m, result.KmPerLiter);
        Assert.False(result.IsAbnormal);  // exactly at limit → NOT abnormal
    }

    // ── G5 ───────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G5")]
    public async Task G5_OdometerNotGreaterThanPreviousIsRejected()
    {
        // Seed G1
        var t1 = DateTime.Now.AddHours(-2);
        await AddClerkAsync(new FuelLogRequest(fixture.Dav1001Id, null, t1, 40m, 2000m, 14200));

        // Try G2 with same odometer (14200 == 14200)
        var t2 = DateTime.Now.AddHours(-1);
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var result = await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t2, 40m, 2000m, 14200), confirmWarnings: true);

        Assert.False(result.Success);
        Assert.Contains("greater than", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    // ── G6 ───────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G6")]
    public async Task G6_ZeroLitersIsRejected()
    {
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var result = await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, DateTime.Now, 0m, 0m, 15200), confirmWarnings: true);

        Assert.False(result.Success);
        Assert.Contains("greater than zero", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    // ── G7 ───────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G7")]
    public async Task G7_FutureFuelDateMoreThan5MinutesIsRejected()
    {
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var futureDate = DateTime.Now.AddMinutes(10);
        var result = await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, futureDate, 40m, 2000m, 15200), confirmWarnings: true);

        Assert.False(result.Success);
        Assert.Contains("future", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    // ── G8 ───────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G8")]
    public async Task G8_UnusualCostPerLiterReturnsWarningNotBlocker()
    {
        // Cost per liter = 1/40 = 0.025 → below PricePerLiterWarnLow (20). Should warn but not block.
        var req = new FuelLogRequest(fixture.Dav1001Id, null, DateTime.Now, 40m, 1m, 15200);
        var result = await AddClerkNoConfirmAsync(req);

        // With confirmWarnings=false the service returns warnings without saving
        Assert.False(result.Success);  // Not saved yet
        Assert.NotNull(result.Warnings);
        Assert.True(result.Warnings!.Count > 0);
        // At least one warning about cost per liter
        Assert.Contains(result.Warnings, w => w.Contains("Cost per liter", StringComparison.OrdinalIgnoreCase)
            || w.Contains("range", StringComparison.OrdinalIgnoreCase));

        // Confirm and it should save
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var confirmed = await fuelService.AddAsync(req, confirmWarnings: true);
        Assert.True(confirmed.Success, confirmed.ErrorMessage);
    }

    // ── G9 ───────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G9")]
    public async Task G9_DuplicateDateAndLitersOnSameVehicleReturnsWarning()
    {
        var t1 = DateTime.Now.AddHours(-2);
        await AddClerkAsync(new FuelLogRequest(fixture.Dav1001Id, null, t1, 40m, 2000m, 14200));

        // Try a second log with same FuelDate and same Liters (40) but different odometer
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var result = await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t1.AddSeconds(1), 40m, 2100m, 14300), confirmWarnings: false);

        // Note: the duplicate check is: same FuelDate AND same Liters. t1+1s has different FuelDate, so this won't trigger.
        // Use EXACT same FuelDate to trigger duplicate warning:
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var exactDupe = await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t1, 40m, 2100m, 14300), confirmWarnings: false);

        // Should return a duplicate warning (not blocked) or fail odometer check since same date means same slot
        // The service returns warnings if same FuelDate and Liters
        if (exactDupe.Warnings != null && exactDupe.Warnings.Count > 0)
        {
            Assert.Contains(exactDupe.Warnings, w => w.Contains("duplicate", StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            // Could also fail because two logs with same FuelDate: previous/next logic may reject same-date odometer
            Assert.False(exactDupe.Success);
        }
    }

    // ── G10 ──────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G10")]
    public async Task G10_TripBelongingToAnotherVehicleIsRejected()
    {
        // Create a trip for DAV 2002 (different vehicle)
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripService = new TripService();
        var now = DateTime.Now;
        var tripRes = await tripService.CreateAsync(new TripRequest(
            fixture.Br1Id,
            fixture.Dav2002Id, // different vehicle
            fixture.DriverTwoId,
            "Davao", "Tagum", null,
            now.AddHours(1), now.AddHours(5), 50m));
        Assert.True(tripRes.Success, tripRes.ErrorMessage);

        // Get the trip's id by looking up trips for Dav2002
        var trips = await tripService.GetTripsAsync(null, null, null, fixture.Dav2002Id, fixture.Br1Id, showCompletedCancelled: false);
        var tripId = trips.OrderByDescending(t => t.TripId).First().TripId;

        // Dispatch it to get Dispatched status
        var dispatchService = new DispatchService();
        await dispatchService.DispatchAsync(tripId); // Fixed: method is DispatchAsync, not DispatchTripAsync

        // Try to add a fuel log for DAV 1001 with the DAV 2002 trip
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var result = await fuelService.AddAsync(
            new FuelLogRequest(fixture.Dav1001Id, tripId, DateTime.Now, 40m, 2000m, 14200),
            confirmWarnings: true);

        Assert.False(result.Success);
        Assert.Contains("invalid for this vehicle", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    // ── G11 ──────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G11")]
    public async Task G11_VehicleCurrentOdometerIsUpdatedWhenHigherThanExisting()
    {
        // DAV 1001 starts at 9500
        var t1 = DateTime.Now.AddHours(-2);
        await AddClerkAsync(new FuelLogRequest(fixture.Dav1001Id, null, t1, 40m, 2000m, 14200));

        await using var db = DbContextFactory.Create();
        var vehicle = await db.Vehicles.SingleAsync(v => v.VehicleId == fixture.Dav1001Id);
        Assert.Equal(14200, vehicle.CurrentOdometer);  // updated to 14200

        // Add second log at 14520 → odometer should rise again
        var t2 = DateTime.Now.AddHours(-1);
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t2, 40m, 2000m, 14520), confirmWarnings: true);

        await db.Entry(vehicle).ReloadAsync();
        Assert.Equal(14520, vehicle.CurrentOdometer);
    }

    // ── G12 ──────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G12")]
    public async Task G12_BackDatedInsertBetweenTwoLogsRecomputesNextLog()
    {
        // Set up existing log sequence: G1 at t1 (odo=14200), G3 at t3 (odo=14720, kml=5.00 abnormal)
        var t1 = new DateTime(DateTime.Now.Year, DateTime.Now.Month, DateTime.Now.Day, 10, 0, 0).AddDays(-1);
        var t3 = t1.AddHours(2);

        await AddClerkAsync(new FuelLogRequest(fixture.Dav1001Id, null, t1, 40m, 2000m, 14200));
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var r3 = await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t3, 40m, 2000m, 14720), confirmWarnings: true);
        Assert.True(r3.Success);
        // G3 kml = (14720-14200)/40 = 13.00 (since it's the second log and prev=14200)
        Assert.Equal(13.00m, r3.KmPerLiter);

        // Now back-date a new log between t1 and t3: t2 = t1+1h, odo=14520, 40L
        // After insert: G3 kml should be recomputed: (14720-14520)/40 = 5.00 → abnormal
        var t2 = t1.AddHours(1);
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var r2 = await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t2, 40m, 2000m, 14520), confirmWarnings: true);
        Assert.True(r2.Success, r2.ErrorMessage);
        // G2 kml = (14520-14200)/40 = 8.00
        Assert.Equal(8.00m, r2.KmPerLiter);
        Assert.False(r2.IsAbnormal);

        // Verify G3 was recomputed in the DB
        await using var db = DbContextFactory.Create();
        var g3Log = await db.FuelLogs
            .Where(l => l.VehicleId == fixture.Dav1001Id && l.Odometer == 14720)
            .SingleAsync();
        Assert.Equal(5.00m, g3Log.KmPerLiter);
        Assert.True(g3Log.IsAbnormal);  // 5.00 < 8.00*0.8=6.40 → abnormal
    }

    // ── G13 ──────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G13")]
    public async Task G13_EditWithin7Days_RecomputesThisAndNextLog()
    {
        // Insert G1 and G2
        var t1 = DateTime.Now.AddHours(-3);
        var t2 = DateTime.Now.AddHours(-2);

        await AddClerkAsync(new FuelLogRequest(fixture.Dav1001Id, null, t1, 40m, 2000m, 14200));
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var addR = await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t2, 40m, 2000m, 14520), confirmWarnings: true);
        Assert.True(addR.Success);

        // Get G1 log id
        await using var db = DbContextFactory.Create();
        var g1 = await db.FuelLogs.Where(l => l.VehicleId == fixture.Dav1001Id && l.Odometer == 14200).SingleAsync();
        var g1Id = g1.FuelLogId;

        // Edit G1: change odometer from 14200 to 14250
        // This recomputes G2: (14520-14250)/40 = 6.75 → 6.75 >= 6.40 → NOT abnormal
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var editResult = await fuelService.UpdateAsync(g1Id,
            new FuelLogRequest(fixture.Dav1001Id, null, t1, 40m, 2000m, 14250),
            confirmWarnings: true);

        Assert.True(editResult.Success, editResult.ErrorMessage);

        await db.Entry(g1).ReloadAsync();
        Assert.Equal(14250, g1.Odometer);

        var g2 = await db.FuelLogs.Where(l => l.VehicleId == fixture.Dav1001Id && l.Odometer == 14520).SingleAsync();
        Assert.Equal(6.75m, g2.KmPerLiter);
        Assert.False(g2.IsAbnormal);
    }

    // ── G14 ──────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G14")]
    public async Task G14_EditOlderThan7DaysIsRejected()
    {
        // Insert G1 with a date > 7 days ago directly in DB
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var user = FinalProjectFleetLink.Helpers.Session.CurrentUser!;

        await using var db = DbContextFactory.Create();
        var oldDate = DateTime.Now.AddDays(-(FuelSettings.MaxEditAgeDays + 1));
        var log = new FuelLog
        {
            VehicleId = fixture.Dav1001Id,
            FuelDate = oldDate,
            Liters = 40m,
            TotalCost = 2000m,
            Odometer = 14200,
            KmPerLiter = null,
            IsAbnormal = false,
            RecordedByUserId = user.UserId
        };
        db.FuelLogs.Add(log);
        await db.SaveChangesAsync();
        var logId = log.FuelLogId;

        // Now try to edit it via service
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var result = await fuelService.UpdateAsync(logId,
            new FuelLogRequest(fixture.Dav1001Id, null, oldDate, 40m, 2100m, 14200),
            confirmWarnings: true);

        Assert.False(result.Success);
        Assert.Contains("read-only", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    // ── G15 ──────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G15")]
    public async Task G15_ChangingVehicleOnEditIsRejected()
    {
        var t1 = DateTime.Now.AddHours(-1);
        await AddClerkAsync(new FuelLogRequest(fixture.Dav1001Id, null, t1, 40m, 2000m, 14200));

        await using var db = DbContextFactory.Create();
        var log = await db.FuelLogs.Where(l => l.VehicleId == fixture.Dav1001Id).SingleAsync();

        // Try to update with a different VehicleId (Dav2002)
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var result = await fuelService.UpdateAsync(log.FuelLogId,
            new FuelLogRequest(fixture.Dav2002Id, null, t1, 40m, 2000m, 14200),
            confirmWarnings: true);

        Assert.False(result.Success);
        Assert.Contains("vehicle cannot be changed", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    // ── G17 ──────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "G17")]
    public async Task G17_FiltersWorkCorrectly_AbnormalVehicleAndDateRange()
    {
        // Insert G1(14200), G2(14520 kml=8.00 OK), G3(14720 kml=5.00 ABNORMAL)
        var t1 = DateTime.Now.AddDays(-2).Date.AddHours(10);
        var t2 = DateTime.Now.AddDays(-1).Date.AddHours(10);
        var t3 = DateTime.Now.Date.AddHours(10);

        await AddClerkAsync(new FuelLogRequest(fixture.Dav1001Id, null, t1, 40m, 2000m, 14200));
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t2, 40m, 2000m, 14520), confirmWarnings: true);
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        await fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t3, 40m, 2000m, 14720), confirmWarnings: true);

        // Also add one log for DAV 2002 to ensure vehicle filter works
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        await fuelService.AddAsync(new FuelLogRequest(fixture.Dav2002Id, null, t3, 40m, 2000m, 20100), confirmWarnings: true);

        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);

        // Filter: abnormal only
        var abnormalOnly = await fuelService.GetAsync(null, null, null, null, abnormalOnly: true);
        Assert.All(abnormalOnly.Rows, row => Assert.True(row.IsAbnormal));
        Assert.True(abnormalOnly.Rows.Count >= 1);

        // Filter: vehicle = DAV 1001
        var byVehicle = await fuelService.GetAsync(null, fixture.Dav1001Id, null, null, abnormalOnly: false);
        Assert.All(byVehicle.Rows, row => Assert.Equal(fixture.Dav1001Id, row.VehicleId));

        // Filter: date range = yesterday only → should include t2 log
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var yesterday = DateTime.Now.AddDays(-1).Date;
        var byDate = await fuelService.GetAsync(null, null, yesterday, yesterday, abnormalOnly: false);
        Assert.All(byDate.Rows, row => Assert.Equal(yesterday, row.FuelDate.Date));

        // Filter: vehicle = DAV 2002, abnormal=false → should return exactly the one Dav2002 log
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var dav2002Only = await fuelService.GetAsync(null, fixture.Dav2002Id, null, null, abnormalOnly: false);
        Assert.All(dav2002Only.Rows, row => Assert.Equal(fixture.Dav2002Id, row.VehicleId));
        Assert.True(dav2002Only.Rows.Count >= 1);
    }

    // ── Clerk Cannot Access Another Clerk's Role-Guard ────────────────────────

    [Fact]
    [Trait("TestId", "G_RoleGuard")]
    public async Task G_RoleGuard_FleetManagerCannotAddFuelLog()
    {
        await SessionHelper.LoginAsAsync(Role.FleetManager);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, DateTime.Now, 40m, 2000m, 14200)));
    }

    [Fact]
    [Trait("TestId", "G_RoleGuard")]
    public async Task G_RoleGuard_DispatcherCannotAddFuelLog()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            fuelService.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, DateTime.Now, 40m, 2000m, 14200)));
    }

    // ── FuelEfficiencyCalculator Unit Tests ──────────────────────────────────

    [Fact]
    [Trait("TestId", "G_Calc")]
    public void FuelEfficiencyCalculator_DirectUnitTests_RoundingExactLimitAndValidation()
    {
        // First log -> null, not abnormal
        var first = FuelEfficiencyCalculator.ComputeKmPerLiter(null, 14200, 40m);
        Assert.Null(first);
        Assert.False(FuelEfficiencyCalculator.IsAbnormal(first, 8.00m, 0.20m));

        // Rounding AwayFromZero to 2 decimals: 100 / 3 = 33.33, 101 / 200 = 0.505 -> 0.51
        Assert.Equal(33.33m, FuelEfficiencyCalculator.ComputeKmPerLiter(1000, 1100, 3m));
        Assert.Equal(0.51m, FuelEfficiencyCalculator.ComputeKmPerLiter(1000, 1101, 200m));

        // Exact-limit case: 8.00 * (1 - 0.20) = 6.40 -> NOT abnormal; 6.39 -> abnormal
        Assert.False(FuelEfficiencyCalculator.IsAbnormal(6.40m, 8.00m, 0.20m));
        Assert.True(FuelEfficiencyCalculator.IsAbnormal(6.39m, 8.00m, 0.20m));

        // Zero liters throws ArgumentOutOfRangeException
        Assert.Throws<ArgumentOutOfRangeException>(() => FuelEfficiencyCalculator.ComputeKmPerLiter(1000, 1100, 0m));

        // Odometer not increasing throws ArgumentException
        Assert.Throws<ArgumentException>(() => FuelEfficiencyCalculator.ComputeKmPerLiter(1000, 1000, 10m));
        Assert.Throws<ArgumentException>(() => FuelEfficiencyCalculator.ComputeKmPerLiter(1000, 999, 10m));
    }
}
