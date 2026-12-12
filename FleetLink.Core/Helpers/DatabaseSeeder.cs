using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FinalProjectFleetLink.Helpers;

public static class DatabaseSeeder
{
    public const string DefaultEmail = "admin@fleetlink.local";
    public const string DefaultPassword = "Admin@123"; // TODO: Change the default administrator password after first login.

    public static async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var connection = new DbConnections();
        EnsureLocalSeedingAllowed(connection.ConnectionString);

        var options = new DbContextOptionsBuilder<FleetLinkDbContext>()
            .UseSqlServer(connection.ConnectionString)
            .Options;

        await using var db = new FleetLinkDbContext(options);

        if (!await db.Branches.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            db.Branches.Add(new Branch
            {
                BranchCode = "HO",
                BranchName = "Head Office",
                IsActive = true
            });
        }

        if (!await db.UserAccounts.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            db.UserAccounts.Add(new UserAccount
            {
                Email = DefaultEmail,
                PasswordHash = PasswordHasher.Hash(DefaultPassword),
                FullName = "System Administrator",
                Role = (int)Role.Administrator,
                BranchId = null,
                IsActive = true,
                CreatedAt = DateTime.Now
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    internal static void EnsureLocalSeedingAllowed(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string is empty.");
        }

        var builder = new SqlConnectionStringBuilder(connectionString);
        var dbName = builder.InitialCatalog?.Trim() ?? string.Empty;
        var server = builder.DataSource?.Trim() ?? string.Empty;

        if (string.Equals(dbName, "db81959", StringComparison.OrdinalIgnoreCase)
            || server.Contains("databaseasp.net", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "SAFETY ABORT: DatabaseSeeder must never seed the default administrator into the cloud database (db81959).");
        }
    }
}
