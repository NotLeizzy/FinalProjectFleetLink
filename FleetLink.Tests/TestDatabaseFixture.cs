using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FleetLink.Tests;

[CollectionDefinition("FleetLinkDatabase", DisableParallelization = true)]
public sealed class FleetLinkDatabaseCollection : ICollectionFixture<TestDatabaseFixture>;

public sealed class TestDatabaseFixture
{
    public int Br1Id { get; private set; }
    public int Br2Id { get; private set; }
    public int Dav1001Id { get; private set; }
    public int Dav2002Id { get; private set; }
    public int Dav3003Id { get; private set; }
    public int Ceb4004Id { get; private set; }
    public int DriverOneId { get; private set; }
    public int DriverTwoId { get; private set; }
    public int DriverThreeId { get; private set; }
    public int DriverBr2Id { get; private set; }
    public int S1Id { get; private set; }
    public int S2Id { get; private set; }
    public int S3Id { get; private set; }
    public int S4Id { get; private set; }

    public async Task ResetAndSeedAsync()
    {
        TestConfig.EnsureInitialized();
        TestConfig.ValidateSafeTestConnection(TestConfig.ConnectionString);
        SessionHelper.Clear();

        await using var db = DbContextFactory.Create();
        TestConfig.ValidateSafeTestConnection(db.Database.GetDbConnection().ConnectionString);
        var realEmails = TestConfig.RealAccountEmails.ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Delete all test data in reverse dependency order, preserving the 5 real UserAccounts and original Branch(es).
        await db.Database.ExecuteSqlRawAsync("DELETE FROM SyncConflict");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM SyncLog");
        await db.Database.ExecuteSqlRawAsync("UPDATE SyncState SET LastPullUtc = NULL, LastPushUtc = NULL");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Dispatch");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM FuelLog");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Maintenance");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM TripShipment");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Trip");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Shipment");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM VehicleAssignment");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Vehicle");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Driver");

        var extraUsers = await db.UserAccounts
            .Where(u => !realEmails.Contains(u.Email.ToLower()))
            .ToListAsync();
        if (extraUsers.Count > 0)
        {
            db.UserAccounts.RemoveRange(extraUsers);
            await db.SaveChangesAsync();
        }

        // Ensure real accounts are always reset to active in case a test deactivated one (e.g. A13).
        var realUsers = await db.UserAccounts
            .Where(u => realEmails.Contains(u.Email.ToLower()) && !u.IsActive)
            .ToListAsync();
        if (realUsers.Count > 0)
        {
            foreach (var ru in realUsers)
            {
                ru.IsActive = true;
            }
            await db.SaveChangesAsync();
        }

        var realBranchIds = await db.UserAccounts
            .Where(u => u.BranchId.HasValue)
            .Select(u => u.BranchId!.Value)
            .Distinct()
            .ToListAsync();
        var hoBranch = await db.Branches.SingleOrDefaultAsync(b => b.BranchCode == "HO");
        if (hoBranch is not null && !realBranchIds.Contains(hoBranch.BranchId))
        {
            realBranchIds.Add(hoBranch.BranchId);
        }

        var extraBranches = await db.Branches
            .Where(b => !realBranchIds.Contains(b.BranchId))
            .ToListAsync();
        if (extraBranches.Count > 0)
        {
            db.Branches.RemoveRange(extraBranches);
            await db.SaveChangesAsync();
        }

        // BR1 is the branch the real branch accounts belong to (BranchId = 1 in FleetLinkDB).
        var fmCred = TestConfig.GetAccount(Role.FleetManager);
        var fmUser = await db.UserAccounts.SingleAsync(u => u.Email.ToLower() == fmCred.Email.ToLower());
        Br1Id = fmUser.BranchId ?? hoBranch?.BranchId ?? throw new InvalidOperationException("Could not determine BR1.");

        var br2 = new Branch
        {
            BranchCode = "BR2",
            BranchName = "Cebu Branch",
            Address = "Cebu City",
            IsActive = true
        };
        db.Branches.Add(br2);
        await db.SaveChangesAsync();
        Br2Id = br2.BranchId;

        var now = DateTime.Now;
        db.UserAccounts.AddRange(
            new UserAccount
            {
                Email = "disp.br2@test.com",
                FullName = "Dispatcher BR2",
                Role = (int)Role.Dispatcher,
                BranchId = Br2Id,
                PasswordHash = PasswordHasher.Hash("Test@1234"),
                IsActive = true,
                CreatedAt = now
            },
            new UserAccount
            {
                Email = "fm.ho@test.com",
                FullName = "Head Office Fleet Manager",
                Role = (int)Role.FleetManager,
                BranchId = null,
                PasswordHash = PasswordHasher.Hash("Test@1234"),
                IsActive = true,
                CreatedAt = now
            },
            new UserAccount
            {
                Email = "clerk.br1@test.com",
                FullName = "Branch 1 Fuel Clerk",
                Role = (int)Role.FuelFinanceClerk,
                BranchId = Br1Id,
                PasswordHash = PasswordHasher.Hash("Test@1234"),
                IsActive = true,
                CreatedAt = now
            });
        await db.SaveChangesAsync();

        var today = DateOnly.FromDateTime(now);
        var nextYear = today.AddYears(1);
        var yesterday = today.AddDays(-1);

        var dav1001 = new Vehicle
        {
            BranchId = Br1Id,
            PlateNo = "DAV 1001",
            VehicleType = (int)VehicleType.LightTruck,
            MakeModel = "Isuzu Elf",
            CapacityKg = 3000m,
            RegistrationExpiry = nextYear,
            ExpectedKmPerLiter = 8.00m,
            CurrentOdometer = 9500,
            Status = (int)VehicleStatus.Available
        };
        var dav2002 = new Vehicle
        {
            BranchId = Br1Id,
            PlateNo = "DAV 2002",
            VehicleType = (int)VehicleType.Refrigerated,
            MakeModel = "Hino Reefer",
            CapacityKg = 5000m,
            RegistrationExpiry = nextYear,
            ExpectedKmPerLiter = 6.00m,
            CurrentOdometer = 20000,
            Status = (int)VehicleStatus.Available
        };
        var dav3003 = new Vehicle
        {
            BranchId = Br1Id,
            PlateNo = "DAV 3003",
            VehicleType = (int)VehicleType.Van,
            MakeModel = "Toyota HiAce",
            CapacityKg = 1500m,
            RegistrationExpiry = yesterday,
            ExpectedKmPerLiter = 10.00m,
            CurrentOdometer = 5000,
            Status = (int)VehicleStatus.Available
        };
        var ceb4004 = new Vehicle
        {
            BranchId = Br2Id,
            PlateNo = "CEB 4004",
            VehicleType = (int)VehicleType.Van,
            MakeModel = "Nissan Urvan",
            CapacityKg = 1500m,
            RegistrationExpiry = nextYear,
            ExpectedKmPerLiter = 10.00m,
            CurrentOdometer = 3000,
            Status = (int)VehicleStatus.Available
        };
        db.Vehicles.AddRange(dav1001, dav2002, dav3003, ceb4004);

        var d1 = new Driver
        {
            BranchId = Br1Id,
            FullName = "Driver One",
            LicenseNo = "LIC-001",
            LicenseExpiry = nextYear,
            ContactNo = "09170000001",
            Status = (int)DriverStatus.Active
        };
        var d2 = new Driver
        {
            BranchId = Br1Id,
            FullName = "Driver Two",
            LicenseNo = "LIC-002",
            LicenseExpiry = nextYear,
            ContactNo = "09170000002",
            Status = (int)DriverStatus.Active
        };
        var d3 = new Driver
        {
            BranchId = Br1Id,
            FullName = "Driver Three",
            LicenseNo = "LIC-003",
            LicenseExpiry = yesterday,
            ContactNo = "09170000003",
            Status = (int)DriverStatus.Active
        };
        var d4 = new Driver
        {
            BranchId = Br2Id,
            FullName = "Driver BR2",
            LicenseNo = "LIC-004",
            LicenseExpiry = nextYear,
            ContactNo = "09170000004",
            Status = (int)DriverStatus.Active
        };
        db.Drivers.AddRange(d1, d2, d3, d4);

        var s1 = new Shipment
        {
            BranchId = Br1Id,
            ReferenceNo = "S1",
            Description = "General cargo S1",
            WeightKg = 1200m,
            CargoType = (int)CargoType.General,
            Origin = "Davao Depot",
            Destination = "Tagum Hub",
            Status = (int)ShipmentStatus.Pending,
            CreatedAt = now
        };
        var s2 = new Shipment
        {
            BranchId = Br1Id,
            ReferenceNo = "S2",
            Description = "ColdChain cargo S2",
            WeightKg = 800m,
            CargoType = (int)CargoType.ColdChain,
            Origin = "Davao Depot",
            Destination = "Panabo Hub",
            Status = (int)ShipmentStatus.Pending,
            CreatedAt = now
        };
        var s3 = new Shipment
        {
            BranchId = Br1Id,
            ReferenceNo = "S3",
            Description = "Heavy General S3",
            WeightKg = 3500m,
            CargoType = (int)CargoType.General,
            Origin = "Davao Depot",
            Destination = "Digos Hub",
            Status = (int)ShipmentStatus.Pending,
            CreatedAt = now
        };
        var s4 = new Shipment
        {
            BranchId = Br1Id,
            ReferenceNo = "S4",
            Description = "Oversized S4",
            WeightKg = 500m,
            CargoType = (int)CargoType.Oversized,
            Origin = "Davao Depot",
            Destination = "General Santos",
            Status = (int)ShipmentStatus.Pending,
            CreatedAt = now
        };
        db.Shipments.AddRange(s1, s2, s3, s4);

        await db.SaveChangesAsync();

        Dav1001Id = dav1001.VehicleId;
        Dav2002Id = dav2002.VehicleId;
        Dav3003Id = dav3003.VehicleId;
        Ceb4004Id = ceb4004.VehicleId;
        DriverOneId = d1.DriverId;
        DriverTwoId = d2.DriverId;
        DriverThreeId = d3.DriverId;
        DriverBr2Id = d4.DriverId;
        S1Id = s1.ShipmentId;
        S2Id = s2.ShipmentId;
        S3Id = s3.ShipmentId;
        S4Id = s4.ShipmentId;
    }
}
