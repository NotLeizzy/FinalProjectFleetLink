using System.Text.Json;
using FinalProjectFleetLink.Models;
using Microsoft.Data.SqlClient;

namespace FleetLink.Tests;

public sealed record AccountCredential(string Email, string Password);

public sealed class LocalTestSettings
{
    public string TestConnectionString { get; init; } = string.Empty;
    public Dictionary<string, AccountCredential> Accounts { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

public static class TestConfig
{
    private static readonly Lazy<LocalTestSettings> Settings = new(LoadAndConfigure);

    public static string ConnectionString => Settings.Value.TestConnectionString;

    public static AccountCredential GetAccount(Role role)
    {
        var key = role.ToString();
        if (!Settings.Value.Accounts.TryGetValue(key, out var credential))
        {
            throw new InvalidOperationException($"Missing account configuration for role {key} in testsettings.local.json.");
        }
        return credential;
    }

    public static IReadOnlyCollection<string> RealAccountEmails =>
        Settings.Value.Accounts.Values.Select(a => a.Email.Trim().ToLowerInvariant()).ToArray();

    public static void EnsureInitialized() => _ = Settings.Value;

    private static LocalTestSettings LoadAndConfigure()
    {
        var path = FindTestSettingsPath();
        var json = File.ReadAllText(path);
        var settings = JsonSerializer.Deserialize<LocalTestSettings>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidOperationException("Failed to parse testsettings.local.json.");

        ValidateSafeTestConnection(settings.TestConnectionString);
        Environment.SetEnvironmentVariable("FLEETLINK_TEST_CONNECTION", settings.TestConnectionString);
        return settings;
    }

    public static void ValidateSafeTestConnection(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("TestConnectionString is empty.");
        }

        var builder = new SqlConnectionStringBuilder(connectionString);
        var server = builder.DataSource?.Trim() ?? string.Empty;
        var hostPart = server.Split('\\')[0].Trim();
        var dbName = builder.InitialCatalog?.Trim() ?? string.Empty;

        if (string.Equals(dbName, "db81959", StringComparison.OrdinalIgnoreCase)
            || server.Contains("databaseasp.net", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"SAFETY ABORT: TestDatabaseFixture must never run against the cloud database '{dbName}' on '{server}'.");
        }

        var isLocalHost = string.Equals(hostPart, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(hostPart, ".", StringComparison.OrdinalIgnoreCase)
            || hostPart.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase)
            || string.Equals(hostPart, Environment.MachineName, StringComparison.OrdinalIgnoreCase);

        if (!isLocalHost)
        {
            throw new InvalidOperationException(
                $"SAFETY ABORT: Test database server '{server}' is not local (localhost, ., (localdb), or '{Environment.MachineName}').");
        }

        if (!dbName.EndsWith("_Test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"SAFETY ABORT: Initial Catalog must end with '_Test', got '{builder.InitialCatalog}'.");
        }
    }

    private static string FindTestSettingsPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "testsettings.local.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }
        throw new FileNotFoundException("Could not locate testsettings.local.json.");
    }
}
