using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using Microsoft.EntityFrameworkCore;

namespace FinalProjectFleetLink.Services;

// ── DTOs ────────────────────────────────────────────────────────────────────

public sealed record DriverListItem(
    int DriverId,
    int BranchId,
    string FullName,
    string LicenseNo,
    DateOnly LicenseExpiry,
    string? ContactNo,
    string StatusName,
    int StatusCode,
    string BranchName);

public sealed record DriverRequest(
    int BranchId,
    string FullName,
    string LicenseNo,
    DateOnly LicenseExpiry,
    string? ContactNo,
    int Status);

// ── Service ─────────────────────────────────────────────────────────────────

public sealed class DriverService
{
    // ── List ────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<DriverListItem>> GetDriversAsync(
        string? search = null,
        DriverStatus? statusFilter = null,
        int? branchFilter = null,
        bool includeInactive = false)
    {
        EnsureDriverAccess();
        await using var db = DbContextFactory.Create();

        var query = db.Drivers
            .AsNoTracking()
            .ForCurrentBranch()
            .Include(d => d.Branch)
            .AsQueryable();

        if (!includeInactive)
            query = query.Where(d => d.Status != (int)DriverStatus.Inactive);

        if (statusFilter.HasValue)
            query = query.Where(d => d.Status == (int)statusFilter.Value);

        if (branchFilter.HasValue)
            query = query.Where(d => d.BranchId == branchFilter.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(d =>
                d.FullName.ToLower().Contains(term) ||
                d.LicenseNo.ToLower().Contains(term));
        }

        var rows = await query
            .OrderBy(d => d.FullName)
            .Select(d => new
            {
                d.DriverId,
                d.BranchId,
                d.FullName,
                d.LicenseNo,
                d.LicenseExpiry,
                d.ContactNo,
                d.Status,
                d.Branch.BranchName
            })
            .ToListAsync();

        return rows.Select(d => new DriverListItem(
            d.DriverId,
            d.BranchId,
            d.FullName,
            d.LicenseNo,
            d.LicenseExpiry,
            d.ContactNo,
            ToStatusName(d.Status),
            d.Status,
            d.BranchName)).ToList();
    }

    // ── Branches for combo ──────────────────────────────────────────────

    public async Task<IReadOnlyList<BranchLookupItem>> GetActiveBranchesAsync()
    {
        EnsureDriverAccess();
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

    public async Task<int> CreateAsync(DriverRequest request)
    {
        EnsureCanEdit();
        var req = Validate(request);
        EnsureBranchScope(req.BranchId);

        await using var db = DbContextFactory.Create();
        await EnsureActiveBranchAsync(db, req.BranchId);
        if (await LicenseExistsAsync(db, req.LicenseNo, null))
            throw new InvalidOperationException("A driver with this license number already exists.");

        var driver = new Driver
        {
            BranchId = req.BranchId,
            FullName = req.FullName,
            LicenseNo = req.LicenseNo,
            LicenseExpiry = req.LicenseExpiry,
            ContactNo = string.IsNullOrWhiteSpace(req.ContactNo) ? null : req.ContactNo.Trim(),
            Status = (int)DriverStatus.Active
        };
        db.Drivers.Add(driver);
        await ServiceErrors.ExecuteDatabaseAsync(
            () => db.SaveChangesAsync(),
            "create the driver");
        return driver.DriverId;
    }

    // ── Update ──────────────────────────────────────────────────────────

    public async Task UpdateAsync(int driverId, DriverRequest request)
    {
        EnsureCanEdit();
        ValidateIdentifier(driverId, "driver");
        var req = Validate(request);
        EnsureBranchScope(req.BranchId);

        await using var db = DbContextFactory.Create();
        await EnsureActiveBranchAsync(db, req.BranchId);
        var driver = await db.Drivers.SingleOrDefaultAsync(d => d.DriverId == driverId)
            ?? throw new InvalidOperationException("The selected driver was not found.");
        EnsureBranchScope(driver.BranchId);

        // Block branch change if on an unfinished trip
        if (driver.BranchId != req.BranchId)
        {
            var blocking = await GetBlockingReason(db, driverId);
            if (blocking is not null)
                throw new InvalidOperationException($"Branch cannot be changed: {blocking}");
        }

        // Block setting inactive if on an unfinished trip
        if (req.Status == (int)DriverStatus.Inactive && driver.Status != (int)DriverStatus.Inactive)
        {
            var blocking = await GetBlockingReason(db, driverId);
            if (blocking is not null)
                throw new InvalidOperationException($"Driver cannot be set inactive: {blocking}");
        }

        if (await LicenseExistsAsync(db, req.LicenseNo, driverId))
            throw new InvalidOperationException("A driver with this license number already exists.");

        driver.BranchId = req.BranchId;
        driver.FullName = req.FullName;
        driver.LicenseNo = req.LicenseNo;
        driver.LicenseExpiry = req.LicenseExpiry;
        driver.ContactNo = string.IsNullOrWhiteSpace(req.ContactNo) ? null : req.ContactNo.Trim();
        driver.Status = req.Status;
        await ServiceErrors.ExecuteDatabaseAsync(
            () => db.SaveChangesAsync(),
            "update the driver");
    }

    // ── Deactivate / Activate ───────────────────────────────────────────

    public async Task<string?> DeactivateAsync(int driverId)
    {
        EnsureCanEdit();
        ValidateIdentifier(driverId, "driver");
        await using var db = DbContextFactory.Create();
        var driver = await db.Drivers.SingleOrDefaultAsync(d => d.DriverId == driverId)
            ?? throw new InvalidOperationException("The selected driver was not found.");
        EnsureBranchScope(driver.BranchId);

        var blocking = await GetBlockingReason(db, driverId);
        if (blocking is not null)
            return $"Driver cannot be deactivated: {blocking}";

        driver.Status = (int)DriverStatus.Inactive;
        await ServiceErrors.ExecuteDatabaseAsync(
            () => db.SaveChangesAsync(),
            "deactivate the driver");
        return null;
    }

    public async Task ActivateAsync(int driverId)
    {
        EnsureCanEdit();
        ValidateIdentifier(driverId, "driver");
        await using var db = DbContextFactory.Create();
        var driver = await db.Drivers.SingleOrDefaultAsync(d => d.DriverId == driverId)
            ?? throw new InvalidOperationException("The selected driver was not found.");
        EnsureBranchScope(driver.BranchId);
        driver.Status = (int)DriverStatus.Active;
        await ServiceErrors.ExecuteDatabaseAsync(
            () => db.SaveChangesAsync(),
            "activate the driver");
    }

    /// <summary>Soft-delete when related records exist.</summary>
    public async Task<string?> DeleteAsync(int driverId)
    {
        EnsureCanEdit();
        ValidateIdentifier(driverId, "driver");
        await using var db = DbContextFactory.Create();
        var driver = await db.Drivers.SingleOrDefaultAsync(d => d.DriverId == driverId)
            ?? throw new InvalidOperationException("The selected driver was not found.");
        EnsureBranchScope(driver.BranchId);

        var blocking = await GetBlockingReason(db, driverId);
        if (blocking is not null)
            throw new InvalidOperationException($"Driver cannot be deleted or deactivated: {blocking}");

        bool hasRecords = await db.Trips.AnyAsync(t => t.DriverId == driverId)
            || await db.VehicleAssignments.AnyAsync(a => a.DriverId == driverId);

        if (hasRecords)
        {
            driver.Status = (int)DriverStatus.Inactive;
            await ServiceErrors.ExecuteDatabaseAsync(
                () => db.SaveChangesAsync(),
                "retire the driver");
            return "This driver has related records and cannot be permanently deleted. They have been set to Inactive instead.";
        }

        db.Drivers.Remove(driver);
        await ServiceErrors.ExecuteDatabaseAsync(
            () => db.SaveChangesAsync(),
            "delete the driver");
        return null;
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    private static async Task<string?> GetBlockingReason(FleetLinkDbContext db, int driverId)
    {
        var unfinished = new[] { (int)TripStatus.Scheduled, (int)TripStatus.Dispatched, (int)TripStatus.InTransit };
        bool hasTrip = await db.Trips.AnyAsync(t =>
            t.DriverId == driverId && unfinished.Contains(t.Status));
        if (hasTrip) return "driver is on an unfinished trip.";
        return null;
    }

    private static DriverRequest Validate(DriverRequest r)
    {
        var name = r.FullName?.Trim() ?? string.Empty;
        if (name.Length == 0 || name.Length > 100)
            throw new ArgumentException("Full name is required and must be at most 100 characters.");

        var license = r.LicenseNo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (license.Length == 0 || license.Length > 30)
            throw new ArgumentException("License number is required and must be at most 30 characters.");

        if (r.ContactNo is not null && r.ContactNo.Trim().Length > 20)
            throw new ArgumentException("Contact number must be at most 20 characters.");

        if (!Enum.IsDefined(typeof(DriverStatus), r.Status))
            throw new ArgumentException("Please select a valid driver status.");

        if (r.LicenseExpiry == default)
            throw new ArgumentException("License expiry date is required.");

        if (r.LicenseExpiry < DateOnly.FromDateTime(DateTime.Now)
            && r.Status != (int)DriverStatus.Inactive)
            throw new ArgumentException("License expiry date cannot be in the past for an active driver.");

        if (r.BranchId <= 0)
            throw new ArgumentException("Please select a branch.");

        return r with { FullName = name, LicenseNo = license };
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

    private static async Task<bool> LicenseExistsAsync(FleetLinkDbContext db, string licenseNo, int? excludeId)
    {
        return await db.Drivers
            .IgnoreQueryFilters()
            .AnyAsync(d =>
                d.LicenseNo.ToUpper() == licenseNo &&
                (!excludeId.HasValue || d.DriverId != excludeId.Value));
    }

    private static void EnsureBranchScope(int branchId)
    {
        if (!Session.IsHeadOffice && branchId != Session.CurrentUser!.BranchId)
            throw new UnauthorizedAccessException("You can only manage drivers in your own branch.");
    }

    private static void EnsureDriverAccess()
    {
        var user = Session.CurrentUser
            ?? throw new UnauthorizedAccessException("A logged-in user is required.");
        if (Permissions.GetAccessLevel(user.Role, Module.Drivers) == AccessLevel.None)
            throw new UnauthorizedAccessException("You do not have access to driver management.");
    }

    private static void EnsureCanEdit()
    {
        var user = Session.CurrentUser
            ?? throw new UnauthorizedAccessException("A logged-in user is required.");
        if (Permissions.GetAccessLevel(user.Role, Module.Drivers) != AccessLevel.Full)
            throw new UnauthorizedAccessException("You do not have permission to modify drivers.");
    }

    public static string ToStatusName(int code) => ((DriverStatus)code) switch
    {
        DriverStatus.Active => "Active",
        DriverStatus.OnTrip => "On Trip",
        DriverStatus.OnLeave => "On Leave",
        DriverStatus.Inactive => "Inactive",
        _ => $"Unknown ({code})"
    };
}
