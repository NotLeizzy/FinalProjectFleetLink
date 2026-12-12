using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using Microsoft.EntityFrameworkCore;

namespace FinalProjectFleetLink.Services;

// ── DTOs ────────────────────────────────────────────────────────────────────

public sealed record VehicleListItem(
    int VehicleId,
    int BranchId,
    string PlateNo,
    string VehicleTypeName,
    int VehicleTypeCode,
    string? MakeModel,
    decimal CapacityKg,
    DateOnly RegistrationExpiry,
    decimal ExpectedKmPerLiter,
    int CurrentOdometer,
    string StatusName,
    int StatusCode,
    string BranchName);

public sealed record VehicleRequest(
    int BranchId,
    string PlateNo,
    int VehicleType,
    string? MakeModel,
    decimal CapacityKg,
    DateOnly RegistrationExpiry,
    decimal ExpectedKmPerLiter,
    int CurrentOdometer,
    int Status);

// ── Service ─────────────────────────────────────────────────────────────────

public sealed class VehicleService
{
    // ── List ────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<VehicleListItem>> GetVehiclesAsync(
        string? search = null,
        VehicleStatus? statusFilter = null,
        int? branchFilter = null,
        bool includeInactive = false)
    {
        EnsureVehicleAccess();
        await using var db = DbContextFactory.Create();

        var query = db.Vehicles
            .AsNoTracking()
            .ForCurrentBranch()
            .Include(v => v.Branch)
            .AsQueryable();

        if (!includeInactive)
            query = query.Where(v => v.Status != (int)VehicleStatus.Inactive);

        if (statusFilter.HasValue)
            query = query.Where(v => v.Status == (int)statusFilter.Value);

        if (branchFilter.HasValue)
            query = query.Where(v => v.BranchId == branchFilter.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(v =>
                v.PlateNo.ToLower().Contains(term) ||
                (v.MakeModel != null && v.MakeModel.ToLower().Contains(term)));
        }

        var rows = await query
            .OrderBy(v => v.PlateNo)
            .Select(v => new
            {
                v.VehicleId,
                v.BranchId,
                v.PlateNo,
                v.VehicleType,
                v.MakeModel,
                v.CapacityKg,
                v.RegistrationExpiry,
                v.ExpectedKmPerLiter,
                v.CurrentOdometer,
                v.Status,
                v.Branch.BranchName
            })
            .ToListAsync();

        return rows.Select(v => new VehicleListItem(
            v.VehicleId,
            v.BranchId,
            v.PlateNo,
            ToVehicleTypeName(v.VehicleType),
            v.VehicleType,
            v.MakeModel,
            v.CapacityKg,
            v.RegistrationExpiry,
            v.ExpectedKmPerLiter,
            v.CurrentOdometer,
            ToStatusName(v.Status),
            v.Status,
            v.BranchName)).ToList();
    }

    // ── Branches for combo ──────────────────────────────────────────────

    public async Task<IReadOnlyList<BranchLookupItem>> GetActiveBranchesAsync()
    {
        EnsureVehicleAccess();
        await using var db = DbContextFactory.Create();
        var query = db.Branches
            .AsNoTracking()
            .Where(b => b.IsActive);

        if (!Session.IsHeadOffice)
            query = query.Where(b => b.BranchId == Session.CurrentUser!.BranchId);

        return await query
            .OrderBy(b => b.BranchCode)
            .Select(b => new BranchLookupItem(b.BranchId, b.BranchCode, b.BranchName))
            .ToListAsync();
    }

    // ── Create ──────────────────────────────────────────────────────────

    public async Task<int> CreateAsync(VehicleRequest request)
    {
        EnsureCanEdit();
        var req = Validate(request);
        EnsureBranchScope(req.BranchId);

        await using var db = DbContextFactory.Create();
        await EnsureActiveBranchAsync(db, req.BranchId);
        if (await PlateExistsAsync(db, req.PlateNo, null))
            throw new InvalidOperationException("A vehicle with this plate number already exists.");

        var vehicle = new Vehicle
        {
            BranchId = req.BranchId,
            PlateNo = req.PlateNo,
            VehicleType = req.VehicleType,
            MakeModel = string.IsNullOrWhiteSpace(req.MakeModel) ? null : req.MakeModel.Trim(),
            CapacityKg = req.CapacityKg,
            RegistrationExpiry = req.RegistrationExpiry,
            ExpectedKmPerLiter = req.ExpectedKmPerLiter,
            CurrentOdometer = req.CurrentOdometer,
            Status = (int)VehicleStatus.Available
        };
        db.Vehicles.Add(vehicle);
        await ServiceErrors.ExecuteDatabaseAsync(
            () => db.SaveChangesAsync(),
            "create the vehicle");
        return vehicle.VehicleId;
    }

    // ── Update ──────────────────────────────────────────────────────────

    public async Task UpdateAsync(int vehicleId, VehicleRequest request)
    {
        EnsureCanEdit();
        ValidateIdentifier(vehicleId, "vehicle");
        var req = Validate(request);
        EnsureBranchScope(req.BranchId);

        await using var db = DbContextFactory.Create();
        await EnsureActiveBranchAsync(db, req.BranchId);
        var vehicle = await db.Vehicles.SingleOrDefaultAsync(v => v.VehicleId == vehicleId)
            ?? throw new InvalidOperationException("The selected vehicle was not found.");
        EnsureBranchScope(vehicle.BranchId);

        // Block branch change if on an unfinished trip or in maintenance
        if (vehicle.BranchId != req.BranchId)
        {
            var blocking = await GetBlockingReason(db, vehicleId, vehicle.Status);
            if (blocking is not null)
                throw new InvalidOperationException($"Branch cannot be changed: {blocking}");
        }

        // Block retiring if on an unfinished trip or in maintenance
        if (req.Status == (int)VehicleStatus.Inactive && vehicle.Status != (int)VehicleStatus.Inactive)
        {
            var blocking = await GetBlockingReason(db, vehicleId, vehicle.Status);
            if (blocking is not null)
                throw new InvalidOperationException($"Vehicle cannot be retired: {blocking}");
        }

        if (await PlateExistsAsync(db, req.PlateNo, vehicleId))
            throw new InvalidOperationException("A vehicle with this plate number already exists.");

        vehicle.BranchId = req.BranchId;
        vehicle.PlateNo = req.PlateNo;
        vehicle.VehicleType = req.VehicleType;
        vehicle.MakeModel = string.IsNullOrWhiteSpace(req.MakeModel) ? null : req.MakeModel.Trim();
        vehicle.CapacityKg = req.CapacityKg;
        vehicle.RegistrationExpiry = req.RegistrationExpiry;
        vehicle.ExpectedKmPerLiter = req.ExpectedKmPerLiter;
        vehicle.CurrentOdometer = req.CurrentOdometer;
        vehicle.Status = req.Status;
        await ServiceErrors.ExecuteDatabaseAsync(
            () => db.SaveChangesAsync(),
            "update the vehicle");
    }

    // ── Deactivate / Activate ───────────────────────────────────────────

    public async Task<string?> DeactivateAsync(int vehicleId)
    {
        EnsureCanEdit();
        ValidateIdentifier(vehicleId, "vehicle");
        await using var db = DbContextFactory.Create();
        var vehicle = await db.Vehicles
            .Include(v => v.Trips)
            .Include(v => v.VehicleAssignments)
            .Include(v => v.Maintenances)
            .Include(v => v.FuelLogs)
            .SingleOrDefaultAsync(v => v.VehicleId == vehicleId)
            ?? throw new InvalidOperationException("The selected vehicle was not found.");

        EnsureBranchScope(vehicle.BranchId);

        var blocking = await GetBlockingReason(db, vehicleId, vehicle.Status);
        if (blocking is not null)
            return $"Vehicle cannot be deactivated: {blocking}";

        vehicle.Status = (int)VehicleStatus.Inactive;
        await ServiceErrors.ExecuteDatabaseAsync(
            () => db.SaveChangesAsync(),
            "deactivate the vehicle");
        return null; // success
    }

    public async Task ActivateAsync(int vehicleId)
    {
        EnsureCanEdit();
        ValidateIdentifier(vehicleId, "vehicle");
        await using var db = DbContextFactory.Create();
        var vehicle = await db.Vehicles.SingleOrDefaultAsync(v => v.VehicleId == vehicleId)
            ?? throw new InvalidOperationException("The selected vehicle was not found.");
        EnsureBranchScope(vehicle.BranchId);
        vehicle.Status = (int)VehicleStatus.Available;
        await ServiceErrors.ExecuteDatabaseAsync(
            () => db.SaveChangesAsync(),
            "activate the vehicle");
    }

    /// <summary>Soft-delete: sets to Inactive instead of removing rows.</summary>
    public async Task<string?> DeleteAsync(int vehicleId)
    {
        EnsureCanEdit();
        ValidateIdentifier(vehicleId, "vehicle");
        await using var db = DbContextFactory.Create();
        var vehicle = await db.Vehicles.SingleOrDefaultAsync(v => v.VehicleId == vehicleId)
            ?? throw new InvalidOperationException("The selected vehicle was not found.");
        EnsureBranchScope(vehicle.BranchId);

        var blocking = await GetBlockingReason(db, vehicleId, vehicle.Status);
        if (blocking is not null)
            throw new InvalidOperationException($"Vehicle cannot be deleted or retired: {blocking}");

        bool hasRecords = await db.Trips.AnyAsync(t => t.VehicleId == vehicleId)
            || await db.VehicleAssignments.AnyAsync(a => a.VehicleId == vehicleId)
            || await db.Maintenances.AnyAsync(m => m.VehicleId == vehicleId)
            || await db.FuelLogs.AnyAsync(f => f.VehicleId == vehicleId);

        if (hasRecords)
        {
            vehicle.Status = (int)VehicleStatus.Inactive;
            await ServiceErrors.ExecuteDatabaseAsync(
                () => db.SaveChangesAsync(),
                "retire the vehicle");
            return "This vehicle has related records and cannot be permanently deleted. It has been set to Inactive instead.";
        }

        db.Vehicles.Remove(vehicle);
        await ServiceErrors.ExecuteDatabaseAsync(
            () => db.SaveChangesAsync(),
            "delete the vehicle");
        return null;
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    private static async Task<string?> GetBlockingReason(FleetLinkDbContext db, int vehicleId, int status)
    {
        var unfinished = new[] { (int)TripStatus.Scheduled, (int)TripStatus.Dispatched, (int)TripStatus.InTransit };
        bool hasTrip = status == (int)VehicleStatus.OnTrip
            || await db.Trips.AnyAsync(t => t.VehicleId == vehicleId && unfinished.Contains(t.Status));
        if (hasTrip) return "vehicle is on an unfinished trip.";

        var activeMx = new[] { (int)MaintenanceStatus.Scheduled, (int)MaintenanceStatus.InProgress };
        bool hasMx = status == (int)VehicleStatus.InMaintenance
            || await db.Maintenances.AnyAsync(m => m.VehicleId == vehicleId && activeMx.Contains(m.Status));
        if (hasMx) return "vehicle is currently under maintenance.";

        return null;
    }

    private static VehicleRequest Validate(VehicleRequest r)
    {
        var plate = r.PlateNo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (plate.Length == 0 || plate.Length > 15)
            throw new ArgumentException("Plate number is required and must be at most 15 characters.");

        if (!Enum.IsDefined(typeof(VehicleType), r.VehicleType))
            throw new ArgumentException("Please select a valid vehicle type.");

        if (!Enum.IsDefined(typeof(VehicleStatus), r.Status))
            throw new ArgumentException("Please select a valid vehicle status.");

        if (r.MakeModel is not null && r.MakeModel.Trim().Length > 100)
            throw new ArgumentException("Make / Model must be at most 100 characters.");

        if (r.CapacityKg <= 0)
            throw new ArgumentException("Capacity (kg) must be a positive number.");

        if (r.ExpectedKmPerLiter <= 0)
            throw new ArgumentException("Expected km/L must be a positive number.");

        if (r.CurrentOdometer < 0)
            throw new ArgumentException("Odometer reading must be zero or a positive number.");

        if (r.RegistrationExpiry == default)
            throw new ArgumentException("Registration expiry date is required.");

        if (r.RegistrationExpiry < DateOnly.FromDateTime(DateTime.Now)
            && r.Status != (int)VehicleStatus.Inactive)
            throw new ArgumentException("Registration expiry date cannot be in the past for an active vehicle.");

        if (r.BranchId <= 0)
            throw new ArgumentException("Please select a branch.");

        return r with { PlateNo = plate };
    }

    private static void ValidateIdentifier(int identifier, string entityName)
    {
        if (identifier <= 0)
            throw new ArgumentException($"A valid {entityName} is required.");
    }

    private static async Task EnsureActiveBranchAsync(FleetLinkDbContext db, int branchId)
    {
        var branch = await db.Branches.AsNoTracking()
            .SingleOrDefaultAsync(item => item.BranchId == branchId);
        if (branch is null)
            throw new InvalidOperationException("The selected branch was not found.");
        if (!branch.IsActive)
            throw new InvalidOperationException("The selected branch is inactive.");
    }

    private static async Task<bool> PlateExistsAsync(FleetLinkDbContext db, string plateNo, int? excludeId)
    {
        return await db.Vehicles
            .IgnoreQueryFilters()
            .AnyAsync(v =>
                v.PlateNo.ToUpper() == plateNo &&
                (!excludeId.HasValue || v.VehicleId != excludeId.Value));
    }

    private static void EnsureBranchScope(int branchId)
    {
        if (!Session.IsHeadOffice && branchId != Session.CurrentUser!.BranchId)
            throw new UnauthorizedAccessException("You can only manage vehicles in your own branch.");
    }

    private static void EnsureVehicleAccess()
    {
        var user = Session.CurrentUser
            ?? throw new UnauthorizedAccessException("A logged-in user is required.");
        if (Permissions.GetAccessLevel(user.Role, Module.Vehicles) == AccessLevel.None)
            throw new UnauthorizedAccessException("You do not have access to vehicle management.");
    }

    private static void EnsureCanEdit()
    {
        var user = Session.CurrentUser
            ?? throw new UnauthorizedAccessException("A logged-in user is required.");
        if (Permissions.GetAccessLevel(user.Role, Module.Vehicles) != AccessLevel.Full)
            throw new UnauthorizedAccessException("You do not have permission to modify vehicles.");
    }

    // ── Enum display names (evaluated client-side after materialization) ─

    public static string ToVehicleTypeName(int code) => ((VehicleType)code) switch
    {
        VehicleType.Van => "Van",
        VehicleType.LightTruck => "Light Truck",
        VehicleType.WingVan => "Wing Van",
        VehicleType.Refrigerated => "Refrigerated",
        VehicleType.TrailerTruck => "Trailer Truck",
        _ => $"Unknown ({code})"
    };

    public static string ToStatusName(int code) => ((VehicleStatus)code) switch
    {
        VehicleStatus.Available => "Available",
        VehicleStatus.OnTrip => "On Trip",
        VehicleStatus.InMaintenance => "Under Maintenance",
        VehicleStatus.Inactive => "Inactive",
        _ => $"Unknown ({code})"
    };
}
