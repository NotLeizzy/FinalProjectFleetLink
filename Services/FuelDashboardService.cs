using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using Microsoft.EntityFrameworkCore;

namespace FinalProjectFleetLink.Services;

public sealed record FuelDashboardKpis(
    int FuelEntriesToday,
    decimal LitersThisMonth,
    decimal FuelCostThisMonth,
    decimal? AverageKmPerLiterThisMonth,
    int AbnormalLogsLast30Days,
    int VehiclesWithoutRecentFuel);

public sealed record FuelDashboardRecentEntry(
    DateTime FuelDate,
    string PlateNo,
    int? TripId,
    decimal Liters,
    decimal TotalCost,
    decimal CostPerLiter,
    int Odometer,
    decimal? KmPerLiter,
    bool IsAbnormal,
    string BranchName,
    string RecordedBy);

public sealed record FuelDashboardAbnormalEntry(
    DateTime FuelDate,
    string PlateNo,
    string BranchName,
    decimal? ActualKmPerLiter,
    decimal ExpectedKmPerLiter,
    decimal? PercentDifference,
    decimal Liters,
    decimal TotalCost,
    string RecordedBy);

public sealed record FuelCostMonth(string Month, decimal Cost);

public sealed record FuelDashboardSnapshot(
    FuelDashboardKpis Kpis,
    IReadOnlyList<FuelDashboardRecentEntry> RecentEntries,
    IReadOnlyList<FuelDashboardAbnormalEntry> AbnormalEntries,
    IReadOnlyList<FuelCostMonth> MonthlyCosts);

public sealed class FuelDashboardService
{
    public async Task<FuelDashboardSnapshot> GetSnapshotAsync(int? branchId)
    {
        EnsureAccess();
        ValidateBranch(branchId);

        await using var db = DbContextFactory.Create();
        var now = DateTime.Now;
        var today = now.Date;
        var tomorrow = today.AddDays(1);
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var nextMonthStart = monthStart.AddMonths(1);
        var thirtyDaysAgo = today.AddDays(-30);
        var fourteenDaysAgo = today.AddDays(-14);
        var sixMonthsStart = monthStart.AddMonths(-5);

        var logs = db.FuelLogs.AsNoTracking().ForCurrentBranch();
        var vehicles = db.Vehicles.AsNoTracking().ForCurrentBranch();
        if (branchId.HasValue)
        {
            logs = logs.Where(log => log.Vehicle.BranchId == branchId.Value);
            vehicles = vehicles.Where(vehicle => vehicle.BranchId == branchId.Value);
        }

        var entriesToday = await logs.CountAsync(log => log.FuelDate >= today && log.FuelDate < tomorrow);
        var monthLogs = await logs
            .Where(log => log.FuelDate >= monthStart && log.FuelDate < nextMonthStart)
            .Select(log => new { log.Liters, log.TotalCost, log.KmPerLiter })
            .ToListAsync();
        var litersThisMonth = monthLogs.Sum(log => log.Liters);
        var costThisMonth = monthLogs.Sum(log => log.TotalCost);
        var monthKmPerLiter = monthLogs.Where(log => log.KmPerLiter.HasValue).Select(log => log.KmPerLiter!.Value).ToList();
        decimal? averageKmPerLiterThisMonth = monthKmPerLiter.Count > 0 ? decimal.Round(monthKmPerLiter.Average(), 2) : null;

        var abnormalLast30Days = await logs.CountAsync(log => log.IsAbnormal && log.FuelDate >= thirtyDaysAgo);
        var vehiclesWithoutRecentFuel = await vehicles.CountAsync(vehicle =>
            vehicle.Status != (int)VehicleStatus.Inactive
            && !vehicle.FuelLogs.Any(log => log.FuelDate >= fourteenDaysAgo));

        var recentEntries = await logs
            .OrderByDescending(log => log.FuelDate)
            .ThenByDescending(log => log.FuelLogId)
            .Take(10)
            .Select(log => new FuelDashboardRecentEntry(
                log.FuelDate,
                log.Vehicle.PlateNo,
                log.TripId,
                log.Liters,
                log.TotalCost,
                log.TotalCost / log.Liters,
                log.Odometer,
                log.KmPerLiter,
                log.IsAbnormal,
                log.Vehicle.Branch.BranchName,
                log.RecordedByUser.FullName))
            .ToListAsync();

        var abnormalRaw = await logs
            .Where(log => log.IsAbnormal)
            .OrderByDescending(log => log.FuelDate)
            .ThenByDescending(log => log.FuelLogId)
            .Take(10)
            .Select(log => new
            {
                log.FuelDate,
                log.Vehicle.PlateNo,
                BranchName = log.Vehicle.Branch.BranchName,
                log.KmPerLiter,
                log.Vehicle.ExpectedKmPerLiter,
                log.Liters,
                log.TotalCost,
                RecordedBy = log.RecordedByUser.FullName
            })
            .ToListAsync();

        var abnormalEntries = abnormalRaw.Select(item =>
        {
            decimal? diffPercent = item.KmPerLiter.HasValue && item.ExpectedKmPerLiter > 0
                ? decimal.Round((item.KmPerLiter.Value - item.ExpectedKmPerLiter) / item.ExpectedKmPerLiter * 100m, 1)
                : null;
            return new FuelDashboardAbnormalEntry(
                item.FuelDate,
                item.PlateNo,
                item.BranchName,
                item.KmPerLiter,
                item.ExpectedKmPerLiter,
                diffPercent,
                item.Liters,
                item.TotalCost,
                item.RecordedBy);
        }).ToList();

        var sixMonthSums = await logs
            .Where(log => log.FuelDate >= sixMonthsStart && log.FuelDate < nextMonthStart)
            .GroupBy(log => new { log.FuelDate.Year, log.FuelDate.Month })
            .Select(group => new { group.Key.Year, group.Key.Month, Cost = group.Sum(log => log.TotalCost) })
            .ToListAsync();

        var monthlyCosts = Enumerable.Range(0, 6)
            .Select(offset => sixMonthsStart.AddMonths(offset))
            .Select(month => new FuelCostMonth(
                month.ToString("yyyy-MM"),
                sixMonthSums.SingleOrDefault(row => row.Year == month.Year && row.Month == month.Month)?.Cost ?? 0m))
            .ToList();

        return new FuelDashboardSnapshot(
            new FuelDashboardKpis(
                entriesToday,
                litersThisMonth,
                costThisMonth,
                averageKmPerLiterThisMonth,
                abnormalLast30Days,
                vehiclesWithoutRecentFuel),
            recentEntries,
            abnormalEntries,
            monthlyCosts);
    }

    private static void ValidateBranch(int? branchId)
    {
        if (!Session.IsHeadOffice && branchId != Session.CurrentUser!.BranchId)
        {
            throw new UnauthorizedAccessException("The selected branch is outside your access scope.");
        }
    }

    private static void EnsureAccess()
    {
        var user = Session.CurrentUser
            ?? throw new UnauthorizedAccessException("A logged-in user is required.");
        if (user.Role != Role.FuelFinanceClerk
            || Permissions.GetAccessLevel(user.Role, Module.FuelMonitor) != AccessLevel.Full)
        {
            throw new UnauthorizedAccessException("Only Fuel/Finance Clerks can access the fuel dashboard.");
        }
    }
}
