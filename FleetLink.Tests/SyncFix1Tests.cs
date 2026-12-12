using System.Net.Sockets;
using FinalProjectFleetLink;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Helpers;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace FleetLink.Tests;

public sealed class SyncFix1Tests
{
    [Theory]
    [InlineData(18456, CloudFailureKind.LoginFailed)]
    [InlineData(4060, CloudFailureKind.LoginFailed)]
    [InlineData(-1, CloudFailureKind.NetworkUnreachable)]
    [InlineData(53, CloudFailureKind.NetworkUnreachable)]
    [InlineData(258, CloudFailureKind.NetworkUnreachable)]
    [InlineData(10060, CloudFailureKind.NetworkUnreachable)]
    [InlineData(10061, CloudFailureKind.NetworkUnreachable)]
    [InlineData(11001, CloudFailureKind.NetworkUnreachable)]
    [InlineData(-2, CloudFailureKind.Timeout)]
    [InlineData(2627, CloudFailureKind.Other)]
    [InlineData(50000, CloudFailureKind.Other)]
    public void ClassifySqlErrorNumber_MapsAllExpectedCodes(int sqlNumber, CloudFailureKind expected)
    {
        Assert.Equal(expected, CloudFailureClassifier.ClassifySqlErrorNumber(sqlNumber));
    }

    [Fact]
    public void ClassifyException_HandlesSocketTimeoutMissingSettingAndOther()
    {
        Assert.Equal(
            CloudFailureKind.MissingSetting,
            CloudFailureClassifier.Classify(new CloudConfigurationException("missing")));

        Assert.Equal(
            CloudFailureKind.NetworkUnreachable,
            CloudFailureClassifier.Classify(new InvalidOperationException("wrapped", new SocketException((int)SocketError.HostNotFound))));

        Assert.Equal(
            CloudFailureKind.NetworkUnreachable,
            CloudFailureClassifier.Classify(new AggregateException(new SocketException((int)SocketError.ConnectionRefused))));

        Assert.Equal(
            CloudFailureKind.Timeout,
            CloudFailureClassifier.Classify(new TimeoutException("timed out")));

        Assert.Equal(
            CloudFailureKind.Timeout,
            CloudFailureClassifier.Classify(new OperationCanceledException(), timeoutTriggered: true));

        Assert.Equal(
            CloudFailureKind.Other,
            CloudFailureClassifier.Classify(new InvalidOperationException("unexpected")));
    }

    [Fact]
    public void ClassifierUserMessages_MatchExactPlainEnglishReasons()
    {
        Assert.Equal(
            "Cloud login was rejected. Check the cloud connection setting.",
            CloudFailureClassifier.GetUserMessage(CloudFailureKind.LoginFailed));
        Assert.Equal(
            "No internet or the cloud server is unreachable.",
            CloudFailureClassifier.GetUserMessage(CloudFailureKind.NetworkUnreachable));
        Assert.Equal(
            "The cloud took too long to answer.",
            CloudFailureClassifier.GetUserMessage(CloudFailureKind.Timeout));
        Assert.Equal(
            "The cloud connection setting is missing.",
            CloudFailureClassifier.GetUserMessage(CloudFailureKind.MissingSetting));
    }

    [Fact]
    public void CloudSqlExecutionStrategy_OnlyRetriesNetworkAndTimeout_Max3()
    {
        Assert.Equal(3, CloudSqlExecutionStrategy.CloudMaxRetryCount);
        Assert.True(CloudFailureClassifier.IsRetryableFailure(CloudFailureKind.NetworkUnreachable));
        Assert.True(CloudFailureClassifier.IsRetryableFailure(CloudFailureKind.Timeout));
        Assert.False(CloudFailureClassifier.IsRetryableFailure(CloudFailureKind.LoginFailed));
        Assert.False(CloudFailureClassifier.IsRetryableFailure(CloudFailureKind.MissingSetting));
        Assert.False(CloudFailureClassifier.IsRetryableFailure(CloudFailureKind.Other));

        var strategy = new CloudSqlExecutionStrategy(null!);
        Assert.True(strategy.ShouldRetryException(new SocketException((int)SocketError.TimedOut)));
        Assert.True(strategy.ShouldRetryException(new TimeoutException()));
        Assert.False(strategy.ShouldRetryException(new CloudConfigurationException("missing")));
        Assert.False(strategy.ShouldRetryException(new InvalidOperationException("other")));
    }

    [Fact]
    public void SecretRedactor_RemovesSensitiveValuesAndPreservesNonSecretText()
    {
        var raw = "Data Source=cloud.host.net,1433;Initial Catalog=db81959;User Id=admin_user;Password=Sup3r!Secret;Encrypt=True;";
        var redacted = SecretRedactor.Redact(raw);

        Assert.DoesNotContain("cloud.host.net", redacted);
        Assert.DoesNotContain("admin_user", redacted);
        Assert.DoesNotContain("Sup3r!Secret", redacted);
        Assert.Contains("Initial Catalog=db81959", redacted);
        Assert.Contains("Encrypt=True", redacted);
        Assert.Contains("Data Source=[REDACTED]", redacted);
        Assert.Contains("User Id=[REDACTED]", redacted);
        Assert.Contains("Password=[REDACTED]", redacted);

        var altKeys = "Failed opening uid=bob_uid; pwd=\"my;semi\"; userid=jdoe; data source='srv\\inst'";
        var altRedacted = SecretRedactor.Redact(altKeys);
        Assert.DoesNotContain("bob_uid", altRedacted);
        Assert.DoesNotContain("my;semi", altRedacted);
        Assert.DoesNotContain("jdoe", altRedacted);
        Assert.DoesNotContain("srv\\inst", altRedacted);

        Assert.Equal("Invalid password provided.", SecretRedactor.Redact("Invalid password provided."));
        Assert.Equal(string.Empty, SecretRedactor.Redact(null));
    }

    [Fact]
    public void DbConnections_UnparsableCloudSetting_ReturnsNullWithoutThrowing()
    {
        var original = Environment.GetEnvironmentVariable(DbConnections.CloudConnectionEnvVar);
        try
        {
            Environment.SetEnvironmentVariable(DbConnections.CloudConnectionEnvVar, "not_a_valid_connection_string_without_equals");
            Assert.Null(new DbConnections().TryGetCloudConnectionString());

            Environment.SetEnvironmentVariable(DbConnections.CloudConnectionEnvVar, "Initial Catalog=db81959;");
            Assert.Null(new DbConnections().TryGetCloudConnectionString());
        }
        finally
        {
            Environment.SetEnvironmentVariable(DbConnections.CloudConnectionEnvVar, original);
        }
    }

    [Fact]
    public async Task SyncCoordinator_CloudBlocked_StopsAutomaticSyncsAndThrottlesManualFor5Minutes()
    {
        var now = new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
        var syncCalls = 0;

        using var coordinator = new SyncCoordinator(
            _ =>
            {
                syncCalls++;
                return Task.FromResult(new SyncResult(
                    SyncRunStatus.CloudBlocked,
                    0,
                    0,
                    0,
                    0,
                    now,
                    CloudFailureClassifier.LoginFailedMessage,
                    CloudFailureKind.LoginFailed));
            },
            _ => Task.FromResult<(DateTime?, int)?>(null),
            () => now,
            hookNetworkEvents: false);

        coordinator.Start();

        // First manual attempt triggers CloudBlocked
        var first = await coordinator.SyncNowAsync();
        Assert.Equal(SyncRunStatus.CloudBlocked, first.Status);
        Assert.Equal(SyncConnectionState.CloudBlocked, coordinator.CurrentState.ConnectionState);
        Assert.Equal(CloudFailureClassifier.LoginFailedMessage, coordinator.CurrentState.Reason);
        Assert.Equal(1, syncCalls);

        // Automatic triggers must do NOTHING while CloudBlocked
        Assert.False(coordinator.TriggerSyncAfterLogin());
        Assert.False(coordinator.TriggerSyncOnExit());
        Assert.False(coordinator.HandleConnectivityReturned());
        Assert.Equal(1, syncCalls);

        // Manual retry 2 minutes later is throttled without hitting cloud
        now = now.AddMinutes(2);
        var throttled = await coordinator.SyncNowAsync();
        Assert.Equal(SyncRunStatus.CloudBlocked, throttled.Status);
        Assert.True(throttled.IsThrottled);
        Assert.Equal("Please wait 3 minutes.", throttled.Message);
        Assert.Equal(1, syncCalls);

        // Manual retry after 5 minutes is allowed once
        now = now.AddMinutes(3);
        var allowed = await coordinator.SyncNowAsync();
        Assert.Equal(SyncRunStatus.CloudBlocked, allowed.Status);
        Assert.False(allowed.IsThrottled);
        Assert.Equal(2, syncCalls);
    }
}
