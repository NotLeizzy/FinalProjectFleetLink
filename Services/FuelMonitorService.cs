using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using Microsoft.EntityFrameworkCore;

namespace FinalProjectFleetLink.Services;

public sealed record FuelMonitorVehicleOption(int VehicleId, string PlateNo);

public sealed record FuelLogVehicleOption(
    int VehicleId,
    string PlateNo,
    decimal ExpectedKmPerLiter,
    int CurrentOdometer,
    int? PreviousOdometer,
    DateTime? PreviousFuelDate);

public sealed record FuelLogPreviousOption(int? Odometer, DateTime? FuelDate);

public sealed record FuelLogTripOption(
    int TripId,
    DateTime PlannedDeparture,
    DateTime PlannedArrival,
    DateTime? ActualArrival,
    TripStatus Status);

public sealed record FuelLogRequest(
    int VehicleId,
    int? TripId,
    DateTime FuelDate,
    decimal Liters,
    decimal TotalCost,
    int Odometer);

public sealed record FuelLogEditItem(
    int FuelLogId,
    int VehicleId,
    int? TripId,
    DateTime FuelDate,
    decimal Liters,
    decimal TotalCost,
    int Odometer,
    string PlateNo);

public sealed record FuelHistoryRow(
    DateTime FuelDate,
    int? TripId,
    decimal Liters,
    decimal TotalCost,
    decimal? CostPerLiter,
    int Odometer,
    decimal? KmPerLiter,
    decimal ExpectedKmPerLiter,
    bool IsAbnormal,
    string RecordedBy);

public sealed record FuelHistoryResult(
    string PlateNo,
    decimal ExpectedKmPerLiter,
    IReadOnlyList<FuelHistoryRow> Rows);

public sealed record FuelLogAddResult(
    bool Success,
    string? ErrorMessage = null,
    IReadOnlyList<string>? Warnings = null,
    decimal? KmPerLiter = null,
    bool IsAbnormal = false,
    decimal ExpectedKmPerLiter = 0);

public sealed record FuelMonitorRow(
    int FuelLogId,
    int VehicleId,
    DateTime FuelDate,
    string PlateNo,
    int? TripId,
    string TripDisplay,
    decimal Liters,
    decimal TotalCost,
    decimal CostPerLiter,
    int Odometer,
    decimal? KmPerLiter,
    decimal ExpectedKmPerLiter,
    bool IsAbnormal,
    string BranchName,
    string RecordedBy);

public sealed record FuelMonitorSummary(decimal TotalLiters, decimal TotalCost, decimal AverageKmPerLiter, int AbnormalCount);

public sealed record FuelMonitorResult(
    IReadOnlyList<FuelMonitorRow> Rows,
    FuelMonitorSummary Summary);

public sealed class FuelMonitorService
{
    public async Task<IReadOnlyList<FuelLogVehicleOption>> GetFuelLogVehicleOptionsAsync()
    {
        EnsureClerkAccess();
        await using var db = DbContextFactory.Create();
        var vehicles = await db.Vehicles.AsNoTracking()
            .ForCurrentBranch()
            .Where(vehicle => vehicle.Status != (int)VehicleStatus.Inactive)
            .Include(vehicle => vehicle.FuelLogs)
            .OrderBy(vehicle => vehicle.PlateNo)
            .ToListAsync();
        return vehicles.Select(vehicle =>
        {
            var previous = vehicle.FuelLogs.OrderByDescending(log => log.FuelDate).ThenByDescending(log => log.FuelLogId).FirstOrDefault();
            return new FuelLogVehicleOption(vehicle.VehicleId, vehicle.PlateNo, vehicle.ExpectedKmPerLiter, vehicle.CurrentOdometer, previous?.Odometer, previous?.FuelDate);
        }).ToList();
    }

    public async Task<IReadOnlyList<FuelLogTripOption>> GetFuelLogTripOptionsAsync(int vehicleId)
    {
        EnsureClerkAccess();
        ValidateIdentifier(vehicleId, "vehicle");
        return await QueryVehicleTripOptionsAsync(vehicleId);
    }

    public async Task<IReadOnlyList<FuelLogTripOption>> GetTripFilterOptionsAsync(int vehicleId)
    {
        EnsureAccess();
        ValidateIdentifier(vehicleId, "vehicle");
        return await QueryVehicleTripOptionsAsync(vehicleId);
    }

    private static async Task<IReadOnlyList<FuelLogTripOption>> QueryVehicleTripOptionsAsync(int vehicleId)
    {
        await using var db = DbContextFactory.Create();
        return await db.Trips.AsNoTracking()
            .ForCurrentBranch()
            .Where(trip => trip.VehicleId == vehicleId
                && (trip.Status == (int)TripStatus.Dispatched
                    || trip.Status == (int)TripStatus.InTransit
                    || trip.Status == (int)TripStatus.Completed))
            .OrderByDescending(trip => trip.PlannedDeparture)
            .Select(trip => new FuelLogTripOption(trip.TripId, trip.PlannedDeparture, trip.PlannedArrival, trip.ActualArrival, (TripStatus)trip.Status))
            .ToListAsync();
    }

    public async Task<FuelLogPreviousOption> GetPreviousFuelLogAsync(int vehicleId, DateTime fuelDate, int? excludeFuelLogId = null)
    {
        EnsureClerkAccess();
        ValidateIdentifier(vehicleId, "vehicle");
        if (fuelDate == default)
        {
            throw new ArgumentException("Fuel date is required.");
        }
        if (excludeFuelLogId.HasValue)
        {
            ValidateIdentifier(excludeFuelLogId.Value, "fuel log");
        }
        await using var db = DbContextFactory.Create();
        var previous = await db.FuelLogs.AsNoTracking()
            .ForCurrentBranch()
            .Where(log => log.VehicleId == vehicleId
                && log.FuelDate < fuelDate
                && (!excludeFuelLogId.HasValue || log.FuelLogId != excludeFuelLogId.Value))
            .OrderByDescending(log => log.FuelDate)
            .ThenByDescending(log => log.FuelLogId)
            .Select(log => new FuelLogPreviousOption(log.Odometer, log.FuelDate))
            .FirstOrDefaultAsync();
        return previous ?? new FuelLogPreviousOption(null, null);
    }

    public async Task<FuelLogAddResult> AddAsync(FuelLogRequest request, bool confirmWarnings = false)
    {
        EnsureClerkAccess();
        ArgumentNullException.ThrowIfNull(request);
        var now = DateTime.Now;
        var basicError = ValidateBasicRequest(request, now);
        if (basicError is not null) return Failure(basicError);

        await using var db = DbContextFactory.Create();
        var vehicle = await db.Vehicles.ForCurrentBranch().SingleOrDefaultAsync(item => item.VehicleId == request.VehicleId);
        if (vehicle is null) return Failure("The vehicle was not found or is outside your branch scope.");
        if (vehicle.Status == (int)VehicleStatus.Inactive) return Failure("Inactive vehicles cannot receive fuel logs.");

        var logs = await db.FuelLogs.ForCurrentBranch()
            .Where(log => log.VehicleId == vehicle.VehicleId)
            .OrderBy(log => log.FuelDate).ThenBy(log => log.FuelLogId)
            .ToListAsync();
        var previous = logs.LastOrDefault(log => log.FuelDate < request.FuelDate);
        var next = logs.FirstOrDefault(log => log.FuelDate > request.FuelDate);
        if (previous is not null && request.Odometer <= previous.Odometer)
        {
            return Failure($"Odometer must be greater than the previous reading of {previous.Odometer:N0} km ({previous.FuelDate:yyyy-MM-dd HH:mm}).");
        }
        if (next is not null && request.Odometer >= next.Odometer)
        {
            return Failure($"Odometer must be less than the next reading of {next.Odometer:N0} km ({next.FuelDate:yyyy-MM-dd HH:mm}).");
        }

        var (tripError, tripWarning) = await ValidateTripAsync(db, vehicle.VehicleId, request.TripId, request.FuelDate);
        if (tripError is not null) return Failure(tripError);

        var warnings = BuildWarnings(request, vehicle, logs, previous, tripWarning);
        if (warnings.Count > 0 && !confirmWarnings)
        {
            return new FuelLogAddResult(false, "Please confirm the fuel warnings before saving.", warnings);
        }

        var kmPerLiter = FuelEfficiencyCalculator.ComputeKmPerLiter(previous?.Odometer, request.Odometer, request.Liters);
        var abnormal = FuelEfficiencyCalculator.IsAbnormal(kmPerLiter, vehicle.ExpectedKmPerLiter, FuelSettings.AbnormalTolerance);

        await using var transaction = await db.Database.BeginTransactionAsync();
        var added = new FuelLog
        {
            VehicleId = vehicle.VehicleId,
            TripId = request.TripId,
            FuelDate = request.FuelDate,
            Liters = request.Liters,
            TotalCost = request.TotalCost,
            Odometer = request.Odometer,
            KmPerLiter = kmPerLiter,
            IsAbnormal = abnormal,
            RecordedByUserId = Session.CurrentUser!.UserId
        };
        db.FuelLogs.Add(added);
        if (request.Odometer > vehicle.CurrentOdometer) vehicle.CurrentOdometer = request.Odometer;
        if (next is not null)
        {
            next.KmPerLiter = FuelEfficiencyCalculator.ComputeKmPerLiter(request.Odometer, next.Odometer, next.Liters);
            next.IsAbnormal = FuelEfficiencyCalculator.IsAbnormal(next.KmPerLiter, vehicle.ExpectedKmPerLiter, FuelSettings.AbnormalTolerance);
        }
        await ServiceErrors.ExecuteDatabaseAsync(
            () => db.SaveChangesAsync(),
            "record the fuel log");
        await ServiceErrors.ExecuteDatabaseAsync(
            () => transaction.CommitAsync(),
            "complete recording the fuel log");
        return new FuelLogAddResult(true, Warnings: warnings, KmPerLiter: kmPerLiter, IsAbnormal: abnormal, ExpectedKmPerLiter: vehicle.ExpectedKmPerLiter);
    }

    public async Task<FuelLogEditItem?> GetForEditAsync(int fuelLogId)
    {
        EnsureClerkAccess();
        ValidateIdentifier(fuelLogId, "fuel log");
        await using var db = DbContextFactory.Create();
        return await db.FuelLogs.AsNoTracking().ForCurrentBranch()
            .Where(log => log.FuelLogId == fuelLogId)
            .Select(log => new FuelLogEditItem(log.FuelLogId, log.VehicleId, log.TripId, log.FuelDate, log.Liters, log.TotalCost, log.Odometer, log.Vehicle.PlateNo))
            .SingleOrDefaultAsync();
    }

    public async Task<FuelLogAddResult> UpdateAsync(int fuelLogId, FuelLogRequest request, bool confirmWarnings = false)
    {
        EnsureClerkAccess();
        ValidateIdentifier(fuelLogId, "fuel log");
        ArgumentNullException.ThrowIfNull(request);
        var now = DateTime.Now;
        var basicError = ValidateBasicRequest(request, now);
        if (basicError is not null) return Failure(basicError);

        await using var db = DbContextFactory.Create();
        var item = await db.FuelLogs.ForCurrentBranch().Include(log => log.Vehicle).SingleOrDefaultAsync(log => log.FuelLogId == fuelLogId);
        if (item is null) return Failure("The fuel log was not found or is outside your branch scope.");
        if (item.VehicleId != request.VehicleId) return Failure("The vehicle cannot be changed. Record a new log for the correct vehicle and contact the administrator about the incorrect log.");
        if (item.Vehicle.Status == (int)VehicleStatus.Inactive) return Failure("Inactive vehicles cannot have fuel logs modified.");
        if (item.FuelDate < now.AddDays(-FuelSettings.MaxEditAgeDays)) return Failure($"Fuel logs older than {FuelSettings.MaxEditAgeDays} days are read-only.");

        var logs = await db.FuelLogs.ForCurrentBranch()
            .Where(log => log.VehicleId == item.VehicleId && log.FuelLogId != fuelLogId)
            .OrderBy(log => log.FuelDate).ThenBy(log => log.FuelLogId)
            .ToListAsync();
        var oldNext = logs.FirstOrDefault(log => log.FuelDate > item.FuelDate);
        var previous = logs.LastOrDefault(log => log.FuelDate < request.FuelDate);
        var next = logs.FirstOrDefault(log => log.FuelDate > request.FuelDate);
        if (previous is not null && request.Odometer <= previous.Odometer) return Failure($"Odometer must be greater than the previous reading of {previous.Odometer:N0} km ({previous.FuelDate:yyyy-MM-dd HH:mm}).");
        if (next is not null && request.Odometer >= next.Odometer) return Failure($"Odometer must be less than the next reading of {next.Odometer:N0} km ({next.FuelDate:yyyy-MM-dd HH:mm}).");

        var (tripError, tripWarning) = await ValidateTripAsync(db, item.VehicleId, request.TripId, request.FuelDate);
        if (tripError is not null) return Failure(tripError);

        var warnings = BuildWarnings(request, item.Vehicle, logs, previous, tripWarning);
        if (warnings.Count > 0 && !confirmWarnings) return new FuelLogAddResult(false, "Please confirm the fuel warnings before saving.", warnings);

        var kmPerLiter = FuelEfficiencyCalculator.ComputeKmPerLiter(previous?.Odometer, request.Odometer, request.Liters);
        var abnormal = FuelEfficiencyCalculator.IsAbnormal(kmPerLiter, item.Vehicle.ExpectedKmPerLiter, FuelSettings.AbnormalTolerance);

        await using var transaction = await db.Database.BeginTransactionAsync();
        item.TripId = request.TripId;
        item.FuelDate = request.FuelDate;
        item.Liters = request.Liters;
        item.TotalCost = request.TotalCost;
        item.Odometer = request.Odometer;
        item.KmPerLiter = kmPerLiter;
        item.IsAbnormal = abnormal;
        if (request.Odometer > item.Vehicle.CurrentOdometer) item.Vehicle.CurrentOdometer = request.Odometer;

        if (oldNext is not null && oldNext.FuelLogId != next?.FuelLogId)
        {
            var oldNextPrevious = logs.LastOrDefault(log => log.FuelDate < oldNext.FuelDate);
            oldNext.KmPerLiter = FuelEfficiencyCalculator.ComputeKmPerLiter(oldNextPrevious?.Odometer, oldNext.Odometer, oldNext.Liters);
            oldNext.IsAbnormal = FuelEfficiencyCalculator.IsAbnormal(oldNext.KmPerLiter, item.Vehicle.ExpectedKmPerLiter, FuelSettings.AbnormalTolerance);
        }

        if (next is not null)
        {
            next.KmPerLiter = FuelEfficiencyCalculator.ComputeKmPerLiter(request.Odometer, next.Odometer, next.Liters);
            next.IsAbnormal = FuelEfficiencyCalculator.IsAbnormal(next.KmPerLiter, item.Vehicle.ExpectedKmPerLiter, FuelSettings.AbnormalTolerance);
        }

        await ServiceErrors.ExecuteDatabaseAsync(
            () => db.SaveChangesAsync(),
            "update the fuel log");
        await ServiceErrors.ExecuteDatabaseAsync(
            () => transaction.CommitAsync(),
            "complete updating the fuel log");
        return new FuelLogAddResult(true, Warnings: warnings, KmPerLiter: kmPerLiter, IsAbnormal: abnormal, ExpectedKmPerLiter: item.Vehicle.ExpectedKmPerLiter);
    }

    private static string? ValidateBasicRequest(FuelLogRequest request, DateTime now)
    {
        if (request.VehicleId <= 0) return "A valid vehicle is required.";
        if (request.TripId.HasValue && request.TripId.Value <= 0) return "A valid trip is required.";
        if (request.FuelDate == default) return "Fuel date is required.";
        if (request.FuelDate > now.AddMinutes(5)) return "Fuel date cannot be more than 5 minutes in the future.";
        if (request.Liters <= 0) return "Liters must be greater than zero.";
        if (request.Liters > 999999.99m) return "Liters exceeds the maximum supported value.";
        if (request.TotalCost < 0 || request.TotalCost > 99999999.99m || decimal.Round(request.TotalCost, 2) != request.TotalCost)
        {
            return "Total cost must be zero or greater and have no more than two decimal places.";
        }
        if (request.Odometer < 0) return "Odometer must be zero or greater.";
        return null;
    }

    private static async Task<(string? Error, string? Warning)> ValidateTripAsync(
        FleetLinkDbContext db,
        int vehicleId,
        int? tripId,
        DateTime fuelDate)
    {
        if (!tripId.HasValue) return (null, null);

        var trip = await db.Trips.ForCurrentBranch()
            .SingleOrDefaultAsync(item => item.TripId == tripId.Value && item.VehicleId == vehicleId);
        if (trip is null) return ("The selected trip is invalid for this vehicle or outside your branch scope.", null);
        if (trip.Status != (int)TripStatus.Dispatched
            && trip.Status != (int)TripStatus.InTransit
            && trip.Status != (int)TripStatus.Completed)
        {
            return ("The selected trip does not have an eligible status.", null);
        }

        var tripEnd = trip.ActualArrival ?? trip.PlannedArrival;
        var warning = fuelDate < trip.PlannedDeparture.AddDays(-1) || fuelDate > tripEnd.AddDays(1)
            ? "Fuel date is more than one day outside the trip time window."
            : null;
        return (null, warning);
    }

    private static List<string> BuildWarnings(
        FuelLogRequest request,
        Vehicle vehicle,
        IReadOnlyList<FuelLog> otherLogs,
        FuelLog? previous,
        string? tripWarning)
    {
        var warnings = new List<string>();
        var costPerLiter = request.TotalCost / request.Liters;
        if (request.Odometer < vehicle.CurrentOdometer)
        {
            warnings.Add($"Odometer is below the vehicle's current odometer ({vehicle.CurrentOdometer:N0} km).");
        }
        if (previous is not null && request.Odometer - previous.Odometer > FuelSettings.LargeOdometerJumpWarnKm)
        {
            warnings.Add($"Odometer jump exceeds {FuelSettings.LargeOdometerJumpWarnKm:N0} km.");
        }
        if (costPerLiter < FuelSettings.PricePerLiterWarnLow || costPerLiter > FuelSettings.PricePerLiterWarnHigh)
        {
            warnings.Add($"Cost per liter (₱{costPerLiter:N2}) is outside the usual range (₱{FuelSettings.PricePerLiterWarnLow:N2} - ₱{FuelSettings.PricePerLiterWarnHigh:N2}).");
        }
        if (otherLogs.Any(log => log.FuelDate == request.FuelDate && log.Liters == request.Liters))
        {
            warnings.Add("A possible duplicate fuel log already exists for this vehicle, date/time, and liters.");
        }
        if (tripWarning is not null)
        {
            warnings.Add(tripWarning);
        }
        return warnings;
    }

    public async Task<FuelHistoryResult?> GetVehicleHistoryAsync(int vehicleId)
    {
        EnsureAccess();
        ValidateIdentifier(vehicleId, "vehicle");
        await using var db = DbContextFactory.Create();
        var vehicle = await db.Vehicles.AsNoTracking().ForCurrentBranch().SingleOrDefaultAsync(item => item.VehicleId == vehicleId);
        if (vehicle is null) return null;
        var rows = await db.FuelLogs.AsNoTracking().ForCurrentBranch()
            .Where(log => log.VehicleId == vehicleId)
            .OrderByDescending(log => log.FuelDate).ThenByDescending(log => log.FuelLogId)
            .Select(log => new FuelHistoryRow(log.FuelDate, log.TripId, log.Liters, log.TotalCost, log.TotalCost / log.Liters, log.Odometer, log.KmPerLiter, log.Vehicle.ExpectedKmPerLiter, log.IsAbnormal, log.RecordedByUser.FullName))
            .ToListAsync();
        return new FuelHistoryResult(vehicle.PlateNo, vehicle.ExpectedKmPerLiter, rows);
    }

    public async Task<IReadOnlyList<FuelMonitorVehicleOption>> GetVehicleOptionsAsync(int? branchId)
    {
        EnsureAccess();
        ValidateBranch(branchId);
        await using var db = DbContextFactory.Create();
        var query = db.Vehicles.AsNoTracking().ForCurrentBranch();
        if (branchId.HasValue)
        {
            query = query.Where(vehicle => vehicle.BranchId == branchId.Value);
        }

        return await query.OrderBy(vehicle => vehicle.PlateNo)
            .Select(vehicle => new FuelMonitorVehicleOption(vehicle.VehicleId, vehicle.PlateNo))
            .ToListAsync();
    }

    public async Task<FuelMonitorResult> GetAsync(
        int? branchId,
        int? vehicleId,
        DateTime? startDate,
        DateTime? endDate,
        bool abnormalOnly,
        int? tripId = null)
    {
        EnsureAccess();
        ValidateBranch(branchId);
        if (vehicleId.HasValue) ValidateIdentifier(vehicleId.Value, "vehicle");
        if (tripId.HasValue) ValidateIdentifier(tripId.Value, "trip");
        if (startDate.HasValue && endDate.HasValue && startDate.Value.Date > endDate.Value.Date)
        {
            throw new ArgumentException("The start date cannot be after the end date.");
        }

        await using var db = DbContextFactory.Create();
        var query = db.FuelLogs.AsNoTracking().ForCurrentBranch();
        if (branchId.HasValue)
        {
            query = query.Where(log => log.Vehicle.BranchId == branchId.Value);
        }
        if (vehicleId.HasValue)
        {
            query = query.Where(log => log.VehicleId == vehicleId.Value);
        }
        if (tripId.HasValue)
        {
            query = query.Where(log => log.TripId == tripId.Value);
        }
        if (startDate.HasValue)
        {
            query = query.Where(log => log.FuelDate >= startDate.Value.Date);
        }
        if (endDate.HasValue)
        {
            query = query.Where(log => log.FuelDate < endDate.Value.Date.AddDays(1));
        }
        if (abnormalOnly)
        {
            query = query.Where(log => log.IsAbnormal);
        }

        var rows = await query.OrderByDescending(log => log.FuelDate).ThenByDescending(log => log.FuelLogId)
            .Select(log => new FuelMonitorRow(
                log.FuelLogId,
                log.VehicleId,
                log.FuelDate,
                log.Vehicle.PlateNo,
                log.TripId,
                log.TripId.HasValue ? $"Trip {log.TripId.Value}" : "-",
                log.Liters,
                log.TotalCost,
                log.TotalCost / log.Liters,
                log.Odometer,
                log.KmPerLiter,
                log.Vehicle.ExpectedKmPerLiter,
                log.IsAbnormal,
                log.Vehicle.Branch.BranchName,
                log.RecordedByUser.FullName))
            .ToListAsync();
        var average = rows.Where(row => row.KmPerLiter.HasValue)
            .Select(row => row.KmPerLiter!.Value)
            .DefaultIfEmpty()
            .Average();
        return new FuelMonitorResult(
            rows,
                new FuelMonitorSummary(rows.Sum(row => row.Liters), rows.Sum(row => row.TotalCost), average, rows.Count(row => row.IsAbnormal)));
    }

    private static void ValidateBranch(int? branchId)
    {
        if (!Session.IsHeadOffice && branchId != Session.CurrentUser!.BranchId)
        {
            throw new UnauthorizedAccessException("The selected branch is outside your access scope.");
        }
    }

    private static void ValidateIdentifier(int identifier, string entityName)
    {
        if (identifier <= 0)
            throw new ArgumentException($"A valid {entityName} is required.");
    }

    private static FuelLogAddResult Failure(string message) => new(false, message);

    private static void EnsureClerkAccess()
    {
        var user = Session.CurrentUser ?? throw new UnauthorizedAccessException("A logged-in user is required.");
        if (user.Role != Role.FuelFinanceClerk || Permissions.GetAccessLevel(user.Role, Module.FuelMonitor) != AccessLevel.Full)
        {
            throw new UnauthorizedAccessException("Only Fuel/Finance Clerks can record fuel.");
        }
    }

    private static void EnsureAccess()
    {
        var user = Session.CurrentUser
            ?? throw new UnauthorizedAccessException("A logged-in user is required.");
        if (!Permissions.CanAccess(user.Role, Module.FuelMonitor))
        {
            throw new UnauthorizedAccessException("You do not have permission to view fuel monitoring.");
        }
    }
}
