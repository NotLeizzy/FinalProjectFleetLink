using System.Globalization;
using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using Microsoft.EntityFrameworkCore;

namespace FinalProjectFleetLink.Services;

public sealed record ReportResult(
    string Title,
    IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyList<string>> Rows);

public sealed record ReportVehicleOption(int VehicleId, string PlateNo);

public sealed class ReportsService
{
    public static bool IsReportAllowed(Role role, ReportType reportType, bool isHeadOffice) => role switch
    {
        Role.Administrator => reportType is ReportType.TripsSummary
            or ReportType.MaintenanceHistory
            or ReportType.CurrentAssignments,
        Role.FleetManager => reportType is ReportType.VehicleList
            or ReportType.DriverList
            or ReportType.TripsSummary
            or ReportType.MaintenanceHistory
            or ReportType.MaintenanceCostPerVehicle
            or ReportType.OverdueUpcomingMaintenance
            or ReportType.VehiclesWithoutRecentMaintenance
            or ReportType.CurrentAssignments
            or ReportType.AssignmentHistory
            or ReportType.ExpiringDocuments
            or ReportType.FuelUsage
            or ReportType.FuelConsumptionSummary
            or ReportType.AbnormalFuelReport
            or ReportType.FuelCostPerTrip
            || (reportType == ReportType.MonthlyFuelCostPerBranch && isHeadOffice),
        Role.FuelFinanceClerk => reportType is ReportType.FuelUsage
            or ReportType.FuelConsumptionSummary
            or ReportType.AbnormalFuelReport
            or ReportType.FuelCostPerTrip
            || (reportType == ReportType.MonthlyFuelCostPerBranch && isHeadOffice),
        _ => false
    };

    public async Task<IReadOnlyList<ReportVehicleOption>> GetVehicleOptionsAsync(int? branchId = null)
    {
        EnsureAccess();
        var user = Session.CurrentUser!;
        if (!user.IsHeadOffice && branchId != user.BranchId)
        {
            throw new UnauthorizedAccessException("The selected branch is outside your access scope.");
        }

        await using var db = DbContextFactory.Create();
        var query = db.Vehicles.AsNoTracking().ForCurrentBranch();
        if (branchId.HasValue)
        {
            query = query.Where(vehicle => vehicle.BranchId == branchId.Value);
        }

        return await query
            .OrderBy(vehicle => vehicle.PlateNo)
            .Select(vehicle => new ReportVehicleOption(vehicle.VehicleId, vehicle.PlateNo))
            .ToListAsync();
    }

    public async Task<ReportResult> GetReportAsync(
        ReportType reportType,
        int? branchId,
        DateTime? startDate,
        DateTime? endDate,
        int? vehicleId = null,
        MaintenanceType? maintenanceType = null,
        MaintenanceStatus? maintenanceStatus = null)
    {
        EnsureAccess();
        var user = Session.CurrentUser!;
        if (!IsReportAllowed(user.Role, reportType, user.IsHeadOffice))
        {
            throw new UnauthorizedAccessException($"Your role does not have permission to view the {reportType} report.");
        }
        if (!user.IsHeadOffice && branchId != user.BranchId)
        {
            throw new UnauthorizedAccessException("The selected branch is outside your access scope.");
        }
        if (startDate.HasValue && endDate.HasValue && startDate.Value.Date > endDate.Value.Date)
        {
            throw new ArgumentException("The start date cannot be after the end date.");
        }

        await using var db = DbContextFactory.Create();
        return reportType switch
        {
            ReportType.VehicleList => await GetVehicleReportAsync(db, branchId),
            ReportType.DriverList => await GetDriverReportAsync(db, branchId),
            ReportType.TripsSummary => await GetTripReportAsync(db, branchId, startDate, endDate),
            ReportType.FuelUsage => await GetFuelReportAsync(db, branchId, startDate, endDate, vehicleId),
            ReportType.MaintenanceHistory => await GetMaintenanceReportAsync(db, branchId, startDate, endDate, vehicleId, maintenanceType, maintenanceStatus),
            ReportType.MaintenanceCostPerVehicle => await GetMaintenanceCostReportAsync(db, branchId, startDate, endDate),
            ReportType.OverdueUpcomingMaintenance => await GetOverdueUpcomingMaintenanceReportAsync(db, branchId),
            ReportType.VehiclesWithoutRecentMaintenance => await GetVehiclesWithoutRecentMaintenanceReportAsync(db, branchId),
            ReportType.UserAccounts => await GetUserReportAsync(db, branchId),
            ReportType.CurrentAssignments => await GetAssignmentReportAsync(db, branchId, false, startDate, endDate),
            ReportType.AssignmentHistory => await GetAssignmentReportAsync(db, branchId, true, startDate, endDate),
            ReportType.ExpiringDocuments => await GetExpiringDocumentsReportAsync(db, branchId, endDate),
            ReportType.FuelConsumptionSummary => await GetFuelConsumptionSummaryReportAsync(db, branchId, startDate, endDate, vehicleId),
            ReportType.MonthlyFuelCostPerBranch => await GetMonthlyFuelCostPerBranchReportAsync(db, branchId, startDate, endDate),
            ReportType.AbnormalFuelReport => await GetAbnormalFuelReportAsync(db, branchId, startDate, endDate, vehicleId),
            ReportType.FuelCostPerTrip => await GetFuelCostPerTripReportAsync(db, branchId, startDate, endDate, vehicleId),
            _ => throw new ArgumentOutOfRangeException(nameof(reportType))
        };
    }

    private static async Task<ReportResult> GetMaintenanceCostReportAsync(FleetLinkDbContext db, int? branchId, DateTime? startDate, DateTime? endDate)
    {
        var query = db.Maintenances.AsNoTracking().ForCurrentBranch().Where(item => item.Status == (int)MaintenanceStatus.Completed && item.CompletedDate.HasValue);
        if (branchId.HasValue) query = query.Where(item => item.Vehicle.BranchId == branchId.Value);
        if (startDate.HasValue) query = query.Where(item => item.CompletedDate >= DateOnly.FromDateTime(startDate.Value.Date));
        if (endDate.HasValue) query = query.Where(item => item.CompletedDate <= DateOnly.FromDateTime(endDate.Value.Date));
        var rows = await query.GroupBy(item => new { item.VehicleId, Vehicle = item.Vehicle.PlateNo, Branch = item.Vehicle.Branch.BranchName }).Select(group => new { group.Key.Vehicle, group.Key.Branch, Cost = group.Sum(item => item.Cost ?? 0), Services = group.Count() }).OrderBy(item => item.Vehicle).ToListAsync();
        return new ReportResult("Maintenance cost per vehicle", ["Vehicle", "Branch", "Services", "Total Cost"], rows.Select(item => (IReadOnlyList<string>)[item.Vehicle, item.Branch, item.Services.ToString(CultureInfo.InvariantCulture), item.Cost.ToString("0.##", CultureInfo.InvariantCulture)]).ToList());
    }

    private static async Task<ReportResult> GetOverdueUpcomingMaintenanceReportAsync(FleetLinkDbContext db, int? branchId)
    {
        var records = await db.Maintenances.AsNoTracking().ForCurrentBranch().Include(item => item.Vehicle).Include(item => item.Vehicle.Branch).Where(item => !branchId.HasValue || item.Vehicle.BranchId == branchId.Value).ToListAsync();
        var rows = records.Where(item => MaintenanceDueRules.GetDueState(item, item.Vehicle) is MaintenanceDueState.Overdue or MaintenanceDueState.DueSoon).Select(item => new
        {
            Vehicle = item.Vehicle.PlateNo,
            Branch = item.Vehicle.Branch.BranchName,
            Type = GetMaintenanceTypeName(item.MaintenanceType),
            Status = GetMaintenanceStatusName(item.Status),
            DueState = MaintenanceDueRules.GetDueState(item, item.Vehicle).ToString(),
            DueDate = item.ScheduledDate,
            item.DueOdometer,
            item.Vehicle.CurrentOdometer
        }).OrderBy(item => item.DueDate).ToList();
        return new ReportResult("Overdue and upcoming maintenance", ["Vehicle", "Branch", "Type", "Status", "Due State", "Scheduled Date", "Due Odometer", "Current Odometer"], rows.Select(item => (IReadOnlyList<string>)[item.Vehicle, item.Branch, item.Type, item.Status, item.DueState, item.DueDate.ToString("yyyy-MM-dd"), item.DueOdometer?.ToString(CultureInfo.InvariantCulture) ?? "", item.CurrentOdometer.ToString(CultureInfo.InvariantCulture)]).ToList());
    }

    private static async Task<ReportResult> GetVehiclesWithoutRecentMaintenanceReportAsync(FleetLinkDbContext db, int? branchId)
    {
        var since = DateOnly.FromDateTime(DateTime.Now.Date).AddMonths(-6);
        var vehicles = await db.Vehicles.AsNoTracking().ForCurrentBranch().Where(item => !branchId.HasValue || item.BranchId == branchId.Value).Where(item => !item.Maintenances.Any(maintenance => maintenance.Status == (int)MaintenanceStatus.Completed && maintenance.CompletedDate >= since)).OrderBy(item => item.PlateNo).Select(item => new { item.PlateNo, Branch = item.Branch.BranchName, item.CurrentOdometer }).ToListAsync();
        return new ReportResult("Vehicles without maintenance in last 6 months", ["Vehicle", "Branch", "Current Odometer"], vehicles.Select(item => (IReadOnlyList<string>)[item.PlateNo, item.Branch, item.CurrentOdometer.ToString(CultureInfo.InvariantCulture)]).ToList());
    }

    private static async Task<ReportResult> GetAssignmentReportAsync(FleetLinkDbContext db, int? branchId, bool history, DateTime? startDate, DateTime? endDate)
    {
        var query = db.VehicleAssignments.AsNoTracking().ForCurrentBranch().Where(item => !branchId.HasValue || item.Vehicle.BranchId == branchId.Value);
        query = history ? query.Where(item => item.EndDate != null) : query.Where(item => item.EndDate == null);
        if (startDate.HasValue) query = query.Where(item => item.StartDate >= DateOnly.FromDateTime(startDate.Value.Date));
        if (endDate.HasValue) query = query.Where(item => item.StartDate <= DateOnly.FromDateTime(endDate.Value.Date));
        var rows = await query.OrderByDescending(item => item.StartDate).Select(item => new
        {
            item.StartDate, item.EndDate, Vehicle = item.Vehicle.PlateNo, Driver = item.Driver.FullName, Branch = item.Vehicle.Branch.BranchName
        }).ToListAsync();
        return new ReportResult(history ? "Assignment history" : "Current assignments", ["Vehicle", "Driver", "Branch", "Start Date", "End Date"], rows.Select(item => (IReadOnlyList<string>)[item.Vehicle, item.Driver, item.Branch, item.StartDate.ToString("yyyy-MM-dd"), item.EndDate?.ToString("yyyy-MM-dd") ?? ""]).ToList());
    }

    private static async Task<ReportResult> GetExpiringDocumentsReportAsync(FleetLinkDbContext db, int? branchId, DateTime? endDate)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var until = DateOnly.FromDateTime((endDate ?? DateTime.Today.AddDays(30)).Date);
        var vehicles = await db.Vehicles.AsNoTracking().ForCurrentBranch().Where(item => (!branchId.HasValue || item.BranchId == branchId.Value) && item.RegistrationExpiry >= today && item.RegistrationExpiry <= until).Select(item => new { Type = "Registration", Name = item.PlateNo, Branch = item.Branch.BranchName, item.RegistrationExpiry }).ToListAsync();
        var drivers = await db.Drivers.AsNoTracking().ForCurrentBranch().Where(item => (!branchId.HasValue || item.BranchId == branchId.Value) && item.LicenseExpiry >= today && item.LicenseExpiry <= until).Select(item => new { Type = "License", Name = item.FullName, Branch = item.Branch.BranchName, Expiry = item.LicenseExpiry }).ToListAsync();
        var rows = vehicles.Select(item => (Type: item.Type, item.Name, item.Branch, Expiry: item.RegistrationExpiry)).Concat(drivers.Select(item => (item.Type, item.Name, item.Branch, item.Expiry))).OrderBy(item => item.Expiry).ToList();
        return new ReportResult("Expiring documents", ["Document", "Vehicle/Driver", "Branch", "Expiry Date"], rows.Select(item => (IReadOnlyList<string>)[item.Type, item.Name, item.Branch, item.Expiry.ToString("yyyy-MM-dd")]).ToList());
    }

    private static async Task<ReportResult> GetFuelConsumptionSummaryReportAsync(
        FleetLinkDbContext db,
        int? branchId,
        DateTime? startDate,
        DateTime? endDate,
        int? vehicleId)
    {
        EnsureFuelReportAccess();
        var query = BuildFuelQuery(db, branchId, startDate, endDate, vehicleId);
        var raw = await query
            .Select(item => new
            {
                item.VehicleId,
                Plate = item.Vehicle.PlateNo,
                Branch = item.Vehicle.Branch.BranchName,
                item.FuelDate,
                item.FuelLogId,
                item.Liters,
                item.TotalCost,
                item.Odometer,
                item.KmPerLiter
            })
            .ToListAsync();

        var rows = raw
            .GroupBy(item => new { item.VehicleId, item.Plate, item.Branch })
            .OrderBy(group => group.Key.Plate)
            .Select(group =>
            {
                var ordered = group.OrderBy(item => item.FuelDate).ThenBy(item => item.FuelLogId).ToList();
                var totalLiters = ordered.Sum(item => item.Liters);
                var totalCost = ordered.Sum(item => item.TotalCost);
                var avgKmPerLiter = ordered.Where(item => item.KmPerLiter.HasValue).Select(item => item.KmPerLiter!.Value).DefaultIfEmpty().Average();
                var hasAverage = ordered.Any(item => item.KmPerLiter.HasValue);
                var distance = ordered.Count >= 2 ? ordered[^1].Odometer - ordered[0].Odometer : 0;
                var costPerKm = ordered.Count >= 2 && distance > 0
                    ? FormatPeso(totalCost / distance)
                    : "-";
                return (IReadOnlyList<string>)
                [
                    group.Key.Plate,
                    group.Key.Branch,
                    ordered.Count.ToString(CultureInfo.InvariantCulture),
                    totalLiters.ToString("0.##", CultureInfo.InvariantCulture),
                    FormatPeso(totalCost),
                    hasAverage ? avgKmPerLiter.ToString("0.##", CultureInfo.InvariantCulture) : "-",
                    ordered.Count >= 2 && distance > 0 ? distance.ToString("N0", CultureInfo.InvariantCulture) : "-",
                    costPerKm
                ];
            })
            .ToList();

        return new ReportResult(
            "Fuel cost summary per vehicle",
            ["Vehicle", "Branch", "Entries", "Total Liters", "Total Cost", "Average Km/L", "Distance (km)", "Cost per Km"],
            rows);
    }

    private static async Task<ReportResult> GetMonthlyFuelCostPerBranchReportAsync(
        FleetLinkDbContext db,
        int? branchId,
        DateTime? startDate,
        DateTime? endDate)
    {
        EnsureFuelReportAccess();
        if (!Session.IsHeadOffice)
        {
            throw new UnauthorizedAccessException("Monthly fuel cost per branch is available only to head office users.");
        }

        var query = BuildFuelQuery(db, branchId, startDate, endDate, vehicleId: null);
        var rows = await query
            .GroupBy(log => new { log.FuelDate.Year, log.FuelDate.Month, Branch = log.Vehicle.Branch.BranchName })
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                group.Key.Branch,
                Entries = group.Count(),
                TotalLiters = group.Sum(log => log.Liters),
                TotalCost = group.Sum(log => log.TotalCost)
            })
            .OrderByDescending(item => item.Year)
            .ThenByDescending(item => item.Month)
            .ThenBy(item => item.Branch)
            .ToListAsync();

        return new ReportResult(
            "Monthly fuel cost per branch",
            ["Month", "Branch", "Entries", "Total Liters", "Total Cost"],
            rows.Select(item => (IReadOnlyList<string>)
            [
                $"{item.Year:D4}-{item.Month:D2}",
                item.Branch,
                item.Entries.ToString(CultureInfo.InvariantCulture),
                item.TotalLiters.ToString("0.##", CultureInfo.InvariantCulture),
                FormatPeso(item.TotalCost)
            ]).ToList());
    }

    private static async Task<ReportResult> GetAbnormalFuelReportAsync(
        FleetLinkDbContext db,
        int? branchId,
        DateTime? startDate,
        DateTime? endDate,
        int? vehicleId)
    {
        EnsureFuelReportAccess();
        var query = BuildFuelQuery(db, branchId, startDate, endDate, vehicleId)
            .Where(log => log.IsAbnormal);

        var rows = await query
            .OrderByDescending(log => log.FuelDate)
            .ThenByDescending(log => log.FuelLogId)
            .Select(log => new
            {
                log.FuelDate,
                Vehicle = log.Vehicle.PlateNo,
                Branch = log.Vehicle.Branch.BranchName,
                log.Liters,
                log.TotalCost,
                log.Odometer,
                log.KmPerLiter,
                log.Vehicle.ExpectedKmPerLiter,
                RecordedBy = log.RecordedByUser.FullName
            })
            .ToListAsync();

        return new ReportResult(
            "Abnormal fuel report",
            ["Fuel Date", "Vehicle", "Branch", "Liters", "Total Cost", "Odometer", "Actual Km/L", "Expected Km/L", "Difference %", "Recorded By"],
            rows.Select(item =>
            {
                var diffText = item.KmPerLiter.HasValue && item.ExpectedKmPerLiter > 0
                    ? $"{decimal.Round((item.KmPerLiter.Value - item.ExpectedKmPerLiter) / item.ExpectedKmPerLiter * 100m, 1):+0.0;-0.0;0.0}%"
                    : "-";
                return (IReadOnlyList<string>)
                [
                    item.FuelDate.ToString("yyyy-MM-dd HH:mm"),
                    item.Vehicle,
                    item.Branch,
                    item.Liters.ToString("0.##", CultureInfo.InvariantCulture),
                    FormatPeso(item.TotalCost),
                    item.Odometer.ToString("N0", CultureInfo.InvariantCulture),
                    item.KmPerLiter?.ToString("0.##", CultureInfo.InvariantCulture) ?? "-",
                    item.ExpectedKmPerLiter.ToString("0.##", CultureInfo.InvariantCulture),
                    diffText,
                    item.RecordedBy
                ];
            }).ToList());
    }

    private static async Task<ReportResult> GetFuelCostPerTripReportAsync(
        FleetLinkDbContext db,
        int? branchId,
        DateTime? startDate,
        DateTime? endDate,
        int? vehicleId)
    {
        EnsureFuelReportAccess();
        var query = BuildFuelQuery(db, branchId, startDate, endDate, vehicleId)
            .Where(log => log.TripId.HasValue);

        var rows = await query
            .GroupBy(log => new
            {
                TripId = log.TripId!.Value,
                Vehicle = log.Trip!.Vehicle.PlateNo,
                Driver = log.Trip.Driver.FullName,
                Branch = log.Trip.OriginBranch.BranchName,
                log.Trip.Origin,
                log.Trip.Destination,
                log.Trip.Status,
                log.Trip.PlannedDeparture
            })
            .Select(group => new
            {
                group.Key.TripId,
                group.Key.Vehicle,
                group.Key.Driver,
                group.Key.Branch,
                group.Key.Origin,
                group.Key.Destination,
                group.Key.Status,
                group.Key.PlannedDeparture,
                FuelLogs = group.Count(),
                TotalLiters = group.Sum(log => log.Liters),
                TotalCost = group.Sum(log => log.TotalCost),
                AverageKmPerLiter = group.Where(log => log.KmPerLiter.HasValue).Average(log => (decimal?)log.KmPerLiter)
            })
            .OrderByDescending(item => item.PlannedDeparture)
            .ThenByDescending(item => item.TripId)
            .ToListAsync();

        return new ReportResult(
            "Fuel cost per trip",
            ["Trip", "Vehicle", "Driver", "Origin Branch", "Origin", "Destination", "Trip Status", "Fuel Logs", "Total Liters", "Total Cost", "Average Km/L"],
            rows.Select(item => (IReadOnlyList<string>)
            [
                $"Trip {item.TripId}",
                item.Vehicle,
                item.Driver,
                item.Branch,
                item.Origin,
                item.Destination,
                GetTripStatusName(item.Status),
                item.FuelLogs.ToString(CultureInfo.InvariantCulture),
                item.TotalLiters.ToString("0.##", CultureInfo.InvariantCulture),
                FormatPeso(item.TotalCost),
                item.AverageKmPerLiter?.ToString("0.##", CultureInfo.InvariantCulture) ?? "-"
            ]).ToList());
    }

    private static IQueryable<FuelLog> BuildFuelQuery(
        FleetLinkDbContext db,
        int? branchId,
        DateTime? startDate,
        DateTime? endDate,
        int? vehicleId)
    {
        var query = db.FuelLogs.AsNoTracking().ForCurrentBranch();
        if (branchId.HasValue)
        {
            query = query.Where(log => log.Vehicle.BranchId == branchId.Value);
        }
        if (vehicleId.HasValue)
        {
            query = query.Where(log => log.VehicleId == vehicleId.Value);
        }
        return ApplyDateRange(query, log => log.FuelDate, startDate, endDate);
    }

    private static string FormatPeso(decimal amount) => $"₱{amount.ToString("N2", CultureInfo.InvariantCulture)}";

    private static async Task<ReportResult> GetVehicleReportAsync(FleetLinkDbContext db, int? branchId)
    {
        var query = db.Vehicles.AsNoTracking().ForCurrentBranch().AsQueryable();
        if (branchId.HasValue)
        {
            query = query.Where(vehicle => vehicle.BranchId == branchId.Value);
        }

        var rows = await query
            .OrderBy(vehicle => vehicle.PlateNo)
            .Select(vehicle => new
            {
                vehicle.PlateNo,
                Branch = vehicle.Branch.BranchName,
                vehicle.VehicleType,
                vehicle.Status,
                vehicle.MakeModel,
                vehicle.CapacityKg,
                vehicle.RegistrationExpiry,
                vehicle.CurrentOdometer
            })
            .ToListAsync();

        return new ReportResult(
            "Vehicle list",
            ["Plate No", "Branch", "Vehicle Type", "Status", "Make/Model", "Capacity Kg", "Registration Expiry", "Current Odometer"],
            rows.Select(vehicle => (IReadOnlyList<string>)[
                vehicle.PlateNo,
                vehicle.Branch,
                GetVehicleTypeName(vehicle.VehicleType),
                GetVehicleStatusName(vehicle.Status),
                vehicle.MakeModel ?? string.Empty,
                vehicle.CapacityKg.ToString("0.##", CultureInfo.InvariantCulture),
                vehicle.RegistrationExpiry.ToString("yyyy-MM-dd"),
                vehicle.CurrentOdometer.ToString(CultureInfo.InvariantCulture)
            ]).ToList());
    }

    private static async Task<ReportResult> GetDriverReportAsync(FleetLinkDbContext db, int? branchId)
    {
        var query = db.Drivers.AsNoTracking().ForCurrentBranch().AsQueryable();
        if (branchId.HasValue)
        {
            query = query.Where(driver => driver.BranchId == branchId.Value);
        }

        var rows = await query
            .OrderBy(driver => driver.FullName)
            .Select(driver => new
            {
                driver.FullName,
                Branch = driver.Branch.BranchName,
                driver.LicenseNo,
                driver.LicenseExpiry,
                driver.ContactNo,
                driver.Status
            })
            .ToListAsync();

        return new ReportResult(
            "Driver list",
            ["Full Name", "Branch", "License No", "License Expiry", "Contact No", "Status"],
            rows.Select(driver => (IReadOnlyList<string>)[
                driver.FullName,
                driver.Branch,
                driver.LicenseNo,
                driver.LicenseExpiry.ToString("yyyy-MM-dd"),
                driver.ContactNo ?? string.Empty,
                GetDriverStatusName(driver.Status)
            ]).ToList());
    }

    private static async Task<ReportResult> GetTripReportAsync(
        FleetLinkDbContext db,
        int? branchId,
        DateTime? startDate,
        DateTime? endDate)
    {
        var query = db.Trips.AsNoTracking().ForCurrentBranch().AsQueryable();
        if (branchId.HasValue)
        {
            query = query.Where(trip =>
                trip.OriginBranchId == branchId.Value || trip.DestinationBranchId == branchId.Value);
        }
        query = ApplyDateRange(query, trip => trip.PlannedDeparture, startDate, endDate);

        var rows = await query
            .OrderByDescending(trip => trip.PlannedDeparture)
            .Select(trip => new
            {
                trip.TripId,
                Vehicle = trip.Vehicle.PlateNo,
                Driver = trip.Driver.FullName,
                OriginBranch = trip.OriginBranch.BranchName,
                DestinationBranch = trip.DestinationBranch == null ? string.Empty : trip.DestinationBranch.BranchName,
                TripOrigin = trip.Origin,
                trip.Destination,
                trip.PlannedDeparture,
                trip.PlannedArrival,
                trip.Status
            })
            .ToListAsync();

        return new ReportResult(
            "Trips summary",
            ["Trip ID", "Vehicle", "Driver", "Origin Branch", "Destination Branch", "Origin", "Destination", "Planned Departure", "Planned Arrival", "Status"],
            rows.Select(trip => (IReadOnlyList<string>)[
                trip.TripId.ToString(CultureInfo.InvariantCulture),
                trip.Vehicle,
                trip.Driver,
                trip.OriginBranch,
                trip.DestinationBranch,
                trip.TripOrigin,
                trip.Destination,
                trip.PlannedDeparture.ToString("yyyy-MM-dd HH:mm"),
                trip.PlannedArrival.ToString("yyyy-MM-dd HH:mm"),
                GetTripStatusName(trip.Status)
            ]).ToList());
    }

    private static async Task<ReportResult> GetFuelReportAsync(
        FleetLinkDbContext db,
        int? branchId,
        DateTime? startDate,
        DateTime? endDate,
        int? vehicleId)
    {
        EnsureFuelReportAccess();
        var query = BuildFuelQuery(db, branchId, startDate, endDate, vehicleId);

        var rows = await query
            .OrderByDescending(log => log.FuelDate)
            .ThenByDescending(log => log.FuelLogId)
            .Select(log => new
            {
                log.FuelDate,
                Vehicle = log.Vehicle.PlateNo,
                Branch = log.Vehicle.Branch.BranchName,
                log.TripId,
                log.Liters,
                log.TotalCost,
                CostPerLiter = log.TotalCost / log.Liters,
                log.Odometer,
                log.KmPerLiter,
                log.Vehicle.ExpectedKmPerLiter,
                log.IsAbnormal,
                RecordedBy = log.RecordedByUser.FullName
            })
            .ToListAsync();

        return new ReportResult(
            "Fuel log list",
            ["Fuel Date", "Vehicle", "Branch", "Trip", "Liters", "Total Cost", "Cost/Liter", "Odometer", "Km/L", "Expected Km/L", "Abnormal", "Recorded By"],
            rows.Select(log => (IReadOnlyList<string>)[
                log.FuelDate.ToString("yyyy-MM-dd HH:mm"),
                log.Vehicle,
                log.Branch,
                log.TripId.HasValue ? $"Trip {log.TripId.Value}" : "-",
                log.Liters.ToString("0.##", CultureInfo.InvariantCulture),
                FormatPeso(log.TotalCost),
                FormatPeso(log.CostPerLiter),
                log.Odometer.ToString("N0", CultureInfo.InvariantCulture),
                log.KmPerLiter?.ToString("0.##", CultureInfo.InvariantCulture) ?? "-",
                log.ExpectedKmPerLiter.ToString("0.##", CultureInfo.InvariantCulture),
                log.IsAbnormal ? "Yes" : "No",
                log.RecordedBy
            ]).ToList());
    }

    private static async Task<ReportResult> GetMaintenanceReportAsync(
        FleetLinkDbContext db,
        int? branchId,
        DateTime? startDate,
        DateTime? endDate,
        int? vehicleId,
        MaintenanceType? maintenanceType,
        MaintenanceStatus? maintenanceStatus)
    {
        var query = db.Maintenances.AsNoTracking().ForCurrentBranch().AsQueryable();
        if (branchId.HasValue)
        {
            query = query.Where(item => item.Vehicle.BranchId == branchId.Value);
        }
        if (vehicleId.HasValue)
        {
            query = query.Where(item => item.VehicleId == vehicleId.Value);
        }
        if (maintenanceType.HasValue)
        {
            query = query.Where(item => item.MaintenanceType == (int)maintenanceType.Value);
        }
        if (maintenanceStatus.HasValue)
        {
            query = query.Where(item => item.Status == (int)maintenanceStatus.Value);
        }
        if (startDate.HasValue)
        {
            var start = DateOnly.FromDateTime(startDate.Value.Date);
            query = query.Where(item => item.ScheduledDate >= start);
        }
        if (endDate.HasValue)
        {
            var end = DateOnly.FromDateTime(endDate.Value.Date);
            query = query.Where(item => item.ScheduledDate <= end);
        }

        var rows = await query
            .OrderByDescending(item => item.ScheduledDate)
            .Select(item => new
            {
                item.ScheduledDate,
                Vehicle = item.Vehicle.PlateNo,
                Branch = item.Vehicle.Branch.BranchName,
                item.MaintenanceType,
                item.Status,
                item.DueOdometer,
                item.CompletedDate,
                item.Cost,
                item.Notes
            })
            .ToListAsync();

        return new ReportResult(
            "Maintenance history",
            ["Scheduled Date", "Vehicle", "Branch", "Maintenance Type", "Status", "Due Odometer", "Completed Date", "Cost", "Notes"],
            rows.Select(item => (IReadOnlyList<string>)[
                item.ScheduledDate.ToString("yyyy-MM-dd"),
                item.Vehicle,
                item.Branch,
                GetMaintenanceTypeName(item.MaintenanceType),
                GetMaintenanceStatusName(item.Status),
                item.DueOdometer?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                item.CompletedDate?.ToString("yyyy-MM-dd") ?? string.Empty,
                item.Cost?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty,
                item.Notes ?? string.Empty
            ]).ToList());
    }

    private static async Task<ReportResult> GetUserReportAsync(FleetLinkDbContext db, int? branchId)
    {
        var query = db.UserAccounts.AsNoTracking().AsQueryable();
        if (!Session.IsHeadOffice)
        {
            var scopedBranchId = Session.CurrentUser!.BranchId;
            query = query.Where(user => user.BranchId == scopedBranchId);
        }
        else if (branchId.HasValue)
        {
            query = query.Where(user => user.BranchId == branchId.Value);
        }

        var rows = await query
            .OrderBy(user => user.Email)
            .Select(user => new
            {
                user.Email,
                user.FullName,
                user.Role,
                Branch = user.Branch == null ? "Head Office" : user.Branch.BranchName,
                user.IsActive,
                user.CreatedAt
            })
            .ToListAsync();

        return new ReportResult(
            "User accounts",
            ["Email", "Full Name", "Role", "Branch", "Active", "Created At"],
            rows.Select(user => (IReadOnlyList<string>)[
                user.Email,
                user.FullName,
                GetRoleName(user.Role),
                user.Branch,
                user.IsActive ? "Yes" : "No",
                user.CreatedAt.ToString("yyyy-MM-dd HH:mm")
            ]).ToList());
    }

    private static IQueryable<T> ApplyDateRange<T>(
        IQueryable<T> query,
        System.Linq.Expressions.Expression<Func<T, DateTime>> selector,
        DateTime? startDate,
        DateTime? endDate)
    {
        if (startDate.HasValue)
        {
            var start = startDate.Value.Date;
            query = query.Where(BuildGreaterThanOrEqual(selector, start));
        }
        if (endDate.HasValue)
        {
            var endExclusive = endDate.Value.Date.AddDays(1);
            query = query.Where(BuildLessThan(selector, endExclusive));
        }
        return query;
    }

    private static System.Linq.Expressions.Expression<Func<T, bool>> BuildGreaterThanOrEqual<T>(
        System.Linq.Expressions.Expression<Func<T, DateTime>> selector,
        DateTime value)
    {
        var parameter = selector.Parameters[0];
        return System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(
            System.Linq.Expressions.Expression.GreaterThanOrEqual(
                selector.Body,
                System.Linq.Expressions.Expression.Constant(value)),
            parameter);
    }

    private static System.Linq.Expressions.Expression<Func<T, bool>> BuildLessThan<T>(
        System.Linq.Expressions.Expression<Func<T, DateTime>> selector,
        DateTime value)
    {
        var parameter = selector.Parameters[0];
        return System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(
            System.Linq.Expressions.Expression.LessThan(
                selector.Body,
                System.Linq.Expressions.Expression.Constant(value)),
            parameter);
    }

    private static void EnsureAccess()
    {
        var user = Session.CurrentUser
            ?? throw new UnauthorizedAccessException("A logged-in user is required.");
        if (!Permissions.CanAccess(user.Role, Module.Reports))
        {
            throw new UnauthorizedAccessException("You do not have permission to view reports.");
        }
    }

    private static void EnsureFuelReportAccess()
    {
        var user = Session.CurrentUser
            ?? throw new UnauthorizedAccessException("A logged-in user is required.");
        if (!Permissions.CanAccess(user.Role, Module.FuelMonitor))
        {
            throw new UnauthorizedAccessException("You do not have permission to view fuel reports.");
        }
    }

    private static string GetRoleName(int role) => Enum.IsDefined(typeof(Role), role)
        ? ((Role)role) switch
        {
            Role.Administrator => "Administrator",
            Role.FleetManager => "Fleet Manager",
            Role.Dispatcher => "Dispatcher",
            Role.MaintenanceOfficer => "Maintenance Officer",
            Role.FuelFinanceClerk => "Fuel/Finance Clerk",
            _ => role.ToString(CultureInfo.InvariantCulture)
        }
        : role.ToString(CultureInfo.InvariantCulture);

    private static string GetVehicleTypeName(int value) => Enum.IsDefined(typeof(VehicleType), value)
        ? ((VehicleType)value).ToString()
        : value.ToString(CultureInfo.InvariantCulture);

    private static string GetVehicleStatusName(int value) => Enum.IsDefined(typeof(VehicleStatus), value)
        ? ((VehicleStatus)value) switch
        {
            VehicleStatus.Available => "Available",
            VehicleStatus.OnTrip => "On Trip",
            VehicleStatus.InMaintenance => "In Maintenance",
            VehicleStatus.Inactive => "Inactive",
            _ => value.ToString(CultureInfo.InvariantCulture)
        }
        : value.ToString(CultureInfo.InvariantCulture);

    private static string GetDriverStatusName(int value) => Enum.IsDefined(typeof(DriverStatus), value)
        ? ((DriverStatus)value).ToString()
        : value.ToString(CultureInfo.InvariantCulture);

    private static string GetTripStatusName(int value) => Enum.IsDefined(typeof(TripStatus), value)
        ? ((TripStatus)value).ToString()
        : value.ToString(CultureInfo.InvariantCulture);

    private static string GetMaintenanceTypeName(int value) => Enum.IsDefined(typeof(MaintenanceType), value)
        ? ((MaintenanceType)value).ToString()
        : value.ToString(CultureInfo.InvariantCulture);

    private static string GetMaintenanceStatusName(int value) => Enum.IsDefined(typeof(MaintenanceStatus), value)
        ? ((MaintenanceStatus)value).ToString()
        : value.ToString(CultureInfo.InvariantCulture);
}
