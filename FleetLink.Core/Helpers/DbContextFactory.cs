using FinalProjectFleetLink.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FinalProjectFleetLink.Helpers;

public static class DbContextFactory
{
    private const int CloudReachabilityTimeoutSeconds = 5;

    public static FleetLinkDbContext Create() => CreateLocal();

    public static FleetLinkDbContext CreateLocal()
    {
        var options = new DbContextOptionsBuilder<FleetLinkDbContext>()
            .UseSqlServer(new DbConnections().ConnectionString)
            .Options;

        return new FleetLinkDbContext(options);
    }

    public static FleetLinkDbContext CreateCloud()
    {
        var options = new DbContextOptionsBuilder<FleetLinkDbContext>()
            .UseSqlServer(
                new DbConnections().GetCloudConnectionString(),
                sql => sql.CommandTimeout(15).ExecutionStrategy(deps => new CloudSqlExecutionStrategy(deps)))
            .Options;

        return new FleetLinkDbContext(options);
    }

    public static async Task<CloudProbeResult> ProbeCloudAsync(CancellationToken cancellationToken = default)
    {
        var cloudConnectionString = new DbConnections().TryGetCloudConnectionString();
        if (string.IsNullOrWhiteSpace(cloudConnectionString))
        {
            return new CloudProbeResult(
                IsReachable: false,
                FailureKind: CloudFailureKind.MissingSetting,
                Reason: CloudFailureClassifier.MissingSettingMessage);
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(CloudReachabilityTimeoutSeconds));

        try
        {
            var builder = new SqlConnectionStringBuilder(cloudConnectionString)
            {
                ConnectTimeout = CloudReachabilityTimeoutSeconds
            };

            await using var connection = new SqlConnection(builder.ConnectionString);
            await connection.OpenAsync(timeoutCts.Token).ConfigureAwait(false);

            await using var command = connection.CreateCommand();
            command.CommandTimeout = CloudReachabilityTimeoutSeconds;
            command.CommandText = "SELECT 1";
            await command.ExecuteScalarAsync(timeoutCts.Token).ConfigureAwait(false);
            return new CloudProbeResult(IsReachable: true, FailureKind: CloudFailureKind.None, Reason: null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            var timedOut = timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested;
            var kind = CloudFailureClassifier.Classify(ex, timedOut);
            return new CloudProbeResult(
                IsReachable: false,
                FailureKind: kind,
                Reason: CloudFailureClassifier.GetUserMessage(kind));
        }
    }

    public static async Task<bool> IsCloudReachableAsync(CancellationToken cancellationToken = default)
    {
        var probe = await ProbeCloudAsync(cancellationToken).ConfigureAwait(false);
        return probe.IsReachable;
    }
}
