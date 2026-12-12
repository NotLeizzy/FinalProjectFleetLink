using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FleetLink.Tests;

public sealed class SyncS1Tests
{
    private static FleetLinkDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<FleetLinkDbContext>()
            .UseSqlServer("Data Source=(localdb)\\MSSQLLocalDB;Initial Catalog=FleetLinkDB_Test;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;")
            .Options;
        return new FleetLinkDbContext(options);
    }

    [Fact]
    public void SyncStatusEnum_HasExpectedValues()
    {
        Assert.Equal((byte)0, (byte)SyncStatus.Synced);
        Assert.Equal((byte)1, (byte)SyncStatus.Pending);
        Assert.Equal((byte)2, (byte)SyncStatus.Failed);
    }

    [Fact]
    public void Model_MapsAll11SyncableTablesAnd3SyncTables_WithSoftDeleteFilters()
    {
        using var db = CreateContext();
        var model = db.Model;

        Type[] expectedSyncable =
        [
            typeof(Branch),
            typeof(Dispatch),
            typeof(Driver),
            typeof(FuelLog),
            typeof(Maintenance),
            typeof(Shipment),
            typeof(Trip),
            typeof(TripShipment),
            typeof(UserAccount),
            typeof(Vehicle),
            typeof(VehicleAssignment)
        ];

        foreach (var clrType in expectedSyncable)
        {
            Assert.True(typeof(ISyncableEntity).IsAssignableFrom(clrType), $"{clrType.Name} must implement ISyncableEntity.");
            var entityType = model.FindEntityType(clrType);
            Assert.NotNull(entityType);
            Assert.NotNull(entityType!.FindProperty(nameof(ISyncableEntity.SyncId)));
            Assert.NotNull(entityType.FindProperty(nameof(ISyncableEntity.LastModified)));
            Assert.NotNull(entityType.FindProperty(nameof(ISyncableEntity.IsDeleted)));
            Assert.NotNull(entityType.FindProperty(nameof(ISyncableEntity.SyncStatus)));
            Assert.True(entityType.GetDeclaredQueryFilters().Count > 0, $"{clrType.Name} must declare IsDeleted query filter.");
        }

        Assert.NotNull(model.FindEntityType(typeof(SyncState)));
        Assert.NotNull(model.FindEntityType(typeof(SyncLog)));
        Assert.NotNull(model.FindEntityType(typeof(SyncConflict)));

        var branchSql = db.Branches.ToQueryString();
        Assert.Contains("[IsDeleted] = CAST(0 AS bit)", branchSql);

        var tripShipmentsSql = db.Trips.Include(t => t.Shipments).ToQueryString();
        Assert.Contains("[IsDeleted] = CAST(0 AS bit)", tripShipmentsSql);
    }

    [Fact]
    public void ApplySyncMetadata_StampsAddedModifiedAndSoftDeletedEntities()
    {
        using var db = CreateContext();

        var addedBranch = new Branch { BranchCode = "D1", BranchName = "Davao", IsActive = true };
        db.Branches.Add(addedBranch);

        var modifiedBranch = new Branch
        {
            BranchId = 10,
            BranchCode = "D2",
            BranchName = "Cebu",
            IsActive = true,
            SyncId = Guid.NewGuid(),
            LastModified = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            SyncStatus = (byte)SyncStatus.Synced
        };
        db.Attach(modifiedBranch);
        modifiedBranch.BranchName = "Cebu Updated";

        var deletedVehicle = new Vehicle
        {
            VehicleId = 20,
            BranchId = 10,
            PlateNo = "ABC-123",
            VehicleType = (int)VehicleType.Van,
            CapacityKg = 1000m,
            RegistrationExpiry = new DateOnly(2028, 1, 1),
            ExpectedKmPerLiter = 10m,
            Status = (int)VehicleStatus.Available,
            SyncId = Guid.NewGuid(),
            LastModified = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            SyncStatus = (byte)SyncStatus.Synced
        };
        db.Attach(deletedVehicle);
        db.Vehicles.Remove(deletedVehicle);

        var beforeUtc = DateTime.UtcNow.AddSeconds(-1);
        db.ApplySyncMetadata();
        var afterUtc = DateTime.UtcNow.AddSeconds(1);

        Assert.NotEqual(Guid.Empty, addedBranch.SyncId);
        Assert.False(addedBranch.IsDeleted);
        Assert.Equal((byte)SyncStatus.Pending, addedBranch.SyncStatus);
        Assert.Equal(DateTimeKind.Utc, addedBranch.LastModified.Kind);
        Assert.InRange(addedBranch.LastModified, beforeUtc, afterUtc);

        Assert.Equal((byte)SyncStatus.Pending, modifiedBranch.SyncStatus);
        Assert.InRange(modifiedBranch.LastModified, beforeUtc, afterUtc);

        var deletedEntry = db.Entry(deletedVehicle);
        Assert.Equal(EntityState.Modified, deletedEntry.State);
        Assert.True(deletedVehicle.IsDeleted);
        Assert.Equal((byte)SyncStatus.Pending, deletedVehicle.SyncStatus);
        Assert.InRange(deletedVehicle.LastModified, beforeUtc, afterUtc);
        Assert.True(deletedEntry.Property(v => v.IsDeleted).IsModified);
        Assert.True(deletedEntry.Property(v => v.LastModified).IsModified);
        Assert.True(deletedEntry.Property(v => v.SyncStatus).IsModified);
        Assert.False(deletedEntry.Property(v => v.PlateNo).IsModified);
    }

    [Fact]
    public void ApplySyncMetadata_WhenSuppressSyncTrackingIsTrue_PreservesLastModifiedAndStatusVerbatim()
    {
        using var db = CreateContext();
        db.SuppressSyncTracking = true;

        var originalSyncId = Guid.NewGuid();
        var originalTimestamp = new DateTime(2024, 6, 15, 9, 30, 12, 345, DateTimeKind.Utc);
        var replicatedBranch = new Branch
        {
            BranchCode = "CLD",
            BranchName = "Cloud Branch",
            IsActive = true,
            SyncId = originalSyncId,
            LastModified = originalTimestamp,
            IsDeleted = false,
            SyncStatus = (byte)SyncStatus.Synced
        };

        db.Branches.Add(replicatedBranch);
        db.ApplySyncMetadata();

        Assert.Equal(originalSyncId, replicatedBranch.SyncId);
        Assert.Equal(originalTimestamp, replicatedBranch.LastModified);
        Assert.Equal((byte)SyncStatus.Synced, replicatedBranch.SyncStatus);
    }

    [Fact]
    public void ReferenceNumberGenerator_IsDeviceAwareAndBackwardsCompatible()
    {
        var tagA = DeviceIdentity.GetDeviceTag(Guid.Parse("11111111-2222-3333-4444-555555555555"));
        var tagB = DeviceIdentity.GetDeviceTag(Guid.Parse("AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE"));
        Assert.NotEqual(tagA, tagB);
        Assert.Equal(6, tagA.Length);

        var sampleA = $"SH-20261212-{tagA}-0001";
        var sampleB = $"SH-20261212-{tagB}-0001";
        Assert.NotEqual(sampleA, sampleB);
        Assert.True(sampleA.Length <= 30);
        Assert.True(ReferenceNumberGenerator.IsValidFormat(sampleA));
        Assert.True(ReferenceNumberGenerator.IsValidFormat("SH-20261212-0001"));
        Assert.False(ReferenceNumberGenerator.IsValidFormat("INVALID-123"));
        Assert.Equal(sampleA, ReferenceNumberGenerator.Normalize($" {sampleA.ToLowerInvariant()} "));
    }

    [Fact]
    public void SafetyGuards_RejectCloudAndNonTestDatabases()
    {
        // DatabaseSeeder must never seed into cloud db81959
        Assert.Throws<InvalidOperationException>(() =>
            DatabaseSeeder.EnsureLocalSeedingAllowed("Server=db81959.public.databaseasp.net;Database=db81959;User Id=u;Password=p;"));
        Assert.Throws<InvalidOperationException>(() =>
            DatabaseSeeder.EnsureLocalSeedingAllowed("Server=(localdb)\\MSSQLLocalDB;Initial Catalog=db81959;Integrated Security=True;"));
        DatabaseSeeder.EnsureLocalSeedingAllowed("Data Source=(localdb)\\MSSQLLocalDB;Initial Catalog=FleetLinkDB;Integrated Security=True;");

        // TestConfig must reject non-_Test and db81959
        Assert.Throws<InvalidOperationException>(() =>
            TestConfig.ValidateSafeTestConnection("Server=db81959.public.databaseasp.net;Database=db81959;User Id=u;Password=p;"));
        Assert.Throws<InvalidOperationException>(() =>
            TestConfig.ValidateSafeTestConnection("Data Source=(localdb)\\MSSQLLocalDB;Initial Catalog=FleetLinkDB;Integrated Security=True;"));
        Assert.Throws<InvalidOperationException>(() =>
            TestConfig.ValidateSafeTestConnection("Data Source=192.168.1.50;Initial Catalog=FleetLinkDB_Test;Integrated Security=True;"));

        TestConfig.ValidateSafeTestConnection("Data Source=(localdb)\\MSSQLLocalDB;Initial Catalog=FleetLinkDB_Test;Integrated Security=True;");
        TestConfig.ValidateSafeTestConnection("Data Source=localhost;Initial Catalog=AnySync_Test;Integrated Security=True;");
    }
}
