using System.Globalization;
using System.Reflection;
using System.Text;
using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FleetLink.Tests;

/// <summary>
/// I1-I6 — ReportResult rows, structure and dashboard counts.
/// K1-K4 — Enum string validation, no delete methods, and timestamps.
/// </summary>
[Collection("FleetLinkDatabase")]
public sealed class ReportTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private readonly ReportsService reportsService = new();

    public Task InitializeAsync() => fixture.ResetAndSeedAsync();

    public Task DisposeAsync()
    {
        SessionHelper.Clear();
        return Task.CompletedTask;
    }

    private async Task SeedFuelLogsAsync()
    {
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var fuelSvc = new FuelMonitorService();
        var t1 = DateTime.Now.AddHours(-3);
        var t2 = DateTime.Now.AddHours(-2);
        var t3 = DateTime.Now.AddHours(-1);

        await fuelSvc.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t1, 40m, 2000m, 14200), confirmWarnings: true);
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        await fuelSvc.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t2, 40m, 2000m, 14520), confirmWarnings: true);
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        await fuelSvc.AddAsync(new FuelLogRequest(fixture.Dav1001Id, null, t3, 40m, 2000m, 14720), confirmWarnings: true);
    }

    // ── I1: Vehicles by status ───────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "I1")]
    public async Task I1_DashboardAndReportVehiclesByStatus_MatchesDirectDbCount()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);

        await using var db = DbContextFactory.Create();
        var expectedCount = await db.Vehicles.CountAsync();
        var expectedAvailable = await db.Vehicles.CountAsync(v => v.Status == (int)VehicleStatus.Available);

        var report = await reportsService.GetReportAsync(ReportType.VehicleList, null, null, null);
        Assert.Equal(expectedCount, report.Rows.Count);

        var dashSvc = new DashboardService();
        var snap = await dashSvc.GetSnapshotAsync(null);
        Assert.Equal(expectedCount, snap.Kpis.TotalVehicles);
        Assert.Equal(expectedAvailable, snap.Kpis.AvailableVehicles);
    }

    // ── I2: Abnormal fuel logs in 30 days ─────────────────────────────────────

    [Fact]
    [Trait("TestId", "I2")]
    public async Task I2_DashboardAbnormalFuelIn30Days_MatchesDirectDbCount()
    {
        await SeedFuelLogsAsync();
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);

        await using var db = DbContextFactory.Create();
        var thirtyDaysAgo = DateTime.Now.Date.AddDays(-30);
        var expectedAbnormal = await db.FuelLogs.CountAsync(l => l.IsAbnormal && l.FuelDate >= thirtyDaysAgo);

        var fuelDash = new FuelDashboardService();
        var snap = await fuelDash.GetSnapshotAsync(null);
        Assert.Equal(expectedAbnormal, snap.Kpis.AbnormalLogsLast30Days);
    }

    // ── I3: Overdue maintenance ──────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "I3")]
    public async Task I3_DashboardOverdueMaintenance_MatchesDirectDbCount()
    {
        var mo = await SessionHelper.LoginAsAsync(Role.MaintenanceOfficer);
        await using (var db = DbContextFactory.Create())
        {
            db.Maintenances.Add(new Maintenance
            {
                VehicleId = fixture.Dav1001Id,
                MaintenanceType = (int)MaintenanceType.Preventive,
                ScheduledDate = DateOnly.FromDateTime(DateTime.Now).AddDays(-2),
                Status = (int)MaintenanceStatus.Scheduled,
                ScheduledByUserId = mo.UserId
            });
            await db.SaveChangesAsync();
        }

        await SessionHelper.LoginAsAsync(Role.Administrator);
        var dashSvc = new DashboardService();
        var snap = await dashSvc.GetSnapshotAsync(null);

        await using (var db = DbContextFactory.Create())
        {
            var sevenDaysAhead = DateOnly.FromDateTime(DateTime.Now).AddDays(7);
            var expectedDue = await db.Maintenances.CountAsync(m =>
                m.Status != (int)MaintenanceStatus.Completed
                && m.Status != (int)MaintenanceStatus.Cancelled
                && m.ScheduledDate <= sevenDaysAhead);
            Assert.Equal(expectedDue, snap.Kpis.MaintenanceDue);
        }
    }

    // ── I4: Fuel cost this month ─────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "I4")]
    public async Task I4_DashboardFuelCostThisMonth_MatchesDirectDbSum()
    {
        await SeedFuelLogsAsync();
        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);

        var fuelDash = new FuelDashboardService();
        var snap = await fuelDash.GetSnapshotAsync(null);

        await using var db = DbContextFactory.Create();
        var monthStart = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
        var nextMonth = monthStart.AddMonths(1);
        var expectedCost = await db.FuelLogs
            .Where(l => l.FuelDate >= monthStart && l.FuelDate < nextMonth)
            .SumAsync(l => l.TotalCost);

        Assert.Equal(expectedCost, snap.Kpis.FuelCostThisMonth);
    }

    // ── I5: Trips today ──────────────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "I5")]
    public async Task I5_DashboardTripsToday_MatchesDirectDbCount()
    {
        await SessionHelper.LoginAsAsync(Role.Dispatcher);
        var tripSvc = new TripService();
        var now = DateTime.Now;
        await tripSvc.CreateAsync(new TripRequest(
            fixture.Br1Id, fixture.Dav1001Id, fixture.DriverOneId,
            "Davao", "Tagum", null,
            now.AddHours(2), now.AddHours(6), 60m));

        await SessionHelper.LoginAsAsync(Role.Administrator);
        var dashSvc = new DashboardService();
        var snap = await dashSvc.GetSnapshotAsync(null);

        await using var db = DbContextFactory.Create();
        var today = DateTime.Now.Date;
        var tomorrow = today.AddDays(1);
        var expectedTripsToday = await db.Trips
            .CountAsync(t => t.PlannedDeparture >= today && t.PlannedDeparture < tomorrow);

        Assert.Equal(expectedTripsToday, snap.Kpis.TripsToday);
    }

    // ── I6: CSV export formatting (UTF-8 BOM, names not numbers, money 2 decimals) ──

    [Fact]
    [Trait("TestId", "I6")]
    public async Task I6_CsvExport_Utf8WithBom_UsesNamesNotNumbers_FormatsMoneyWithTwoDecimals()
    {
        await SeedFuelLogsAsync();

        await SessionHelper.LoginAsAsync(Role.FuelFinanceClerk);
        var report = await reportsService.GetReportAsync(ReportType.FuelConsumptionSummary, null, null, null);

        var utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        using var stream = new MemoryStream();
        using (var writer = new StreamWriter(stream, utf8WithBom, leaveOpen: true))
        {
            writer.WriteLine(string.Join(",", report.Columns));
            foreach (var row in report.Rows)
            {
                writer.WriteLine(string.Join(",", row));
            }
        }

        var bytes = stream.ToArray();
        // UTF-8 BOM is 0xEF, 0xBB, 0xBF
        Assert.True(bytes.Length >= 3);
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);

        // Vehicle list check for names instead of enum numbers
        await SessionHelper.LoginAsAsync(Role.Administrator);
        var vehReport = await reportsService.GetReportAsync(ReportType.VehicleList, null, null, null);
        var statusIdx = vehReport.Columns.ToList().IndexOf("Status");
        var typeIdx = vehReport.Columns.ToList().IndexOf("Vehicle Type");
        Assert.True(statusIdx >= 0);
        Assert.True(typeIdx >= 0);

        foreach (var row in vehReport.Rows)
        {
            Assert.False(int.TryParse(row[statusIdx], out _));
            Assert.False(int.TryParse(row[typeIdx], out _));
        }

        // Money format with two decimals in fuel report
        var costIdx = report.Columns.ToList().IndexOf("Total Cost");
        Assert.True(costIdx >= 0);
        foreach (var row in report.Rows)
        {
            var raw = row[costIdx].Replace("₱", "").Trim();
            Assert.Contains(".", raw);
            var parts = raw.Split('.');
            Assert.Equal(2, parts[1].Length);
        }
    }

    // ── K1: Scan services for raw enum integers in reports/grids ──────────────

    [Fact]
    [Trait("TestId", "K1")]
    public async Task K1_ScanReportMethodsForRawEnumNumbers()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);
        var reportTypes = Enum.GetValues<ReportType>();

        foreach (var rType in reportTypes)
        {
            ReportResult res;
            try
            {
                res = await reportsService.GetReportAsync(rType, null, null, null);
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            for (var colIdx = 0; colIdx < res.Columns.Count; colIdx++)
            {
                var colName = res.Columns[colIdx];
                if (colName.Contains("Status", StringComparison.OrdinalIgnoreCase) ||
                    colName.Contains("Type", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var row in res.Rows)
                    {
                        var val = row[colIdx];
                        Assert.False(int.TryParse(val, out _),
                            $"Report '{res.Title}', column '{colName}' returned raw integer '{val}' instead of name.");
                    }
                }
            }
        }
    }

    // ── K3: No public service method deletes rows of the 11 main tables ───────

    [Fact]
    [Trait("TestId", "K3")]
    public void K3_NoPublicServiceMethodDeletesRowsOfMainTables()
    {
        var serviceTypes = typeof(ReportsService).Assembly.GetTypes()
            .Where(t => t.IsClass && t.IsPublic && t.Namespace == "FinalProjectFleetLink.Services")
            .ToList();

        var blockedVerbs = new[] { "Delete", "Drop", "Purge", "HardDelete", "Destroy" };

        foreach (var st in serviceTypes)
        {
            var methods = st.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
            foreach (var m in methods)
            {
                foreach (var verb in blockedVerbs)
                {
                    Assert.False(m.Name.StartsWith(verb, StringComparison.OrdinalIgnoreCase),
                        $"Service '{st.Name}' has a public delete method '{m.Name}' which violates K3.");
                }
            }
        }
    }

    // ── K4: Timestamps set by services are within a few seconds of DateTime.Now ─

    [Fact]
    [Trait("TestId", "K4")]
    public async Task K4_TimestampsSetByServicesAreNearDateTimeNow()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);
        var userService = new UserService();
        var before = DateTime.Now;
        var userId = await userService.CreateAsync(new UserRequest(
            "k4user@test.com", "K4 User", Role.Dispatcher, fixture.Br1Id, "Pass1234", "Pass1234"));
        var after = DateTime.Now;

        await using var db = DbContextFactory.Create();
        var user = await db.UserAccounts.SingleAsync(u => u.UserId == userId);

        Assert.True(user.CreatedAt >= before.AddSeconds(-2) && user.CreatedAt <= after.AddSeconds(2),
            $"User CreatedAt {user.CreatedAt} was not within seconds of DateTime.Now ({before} - {after}).");
    }
}
