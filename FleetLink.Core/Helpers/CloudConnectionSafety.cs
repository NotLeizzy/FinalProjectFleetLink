using System.Net.Sockets;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Storage;

namespace FinalProjectFleetLink.Helpers;

public enum CloudFailureKind
{
    None = 0,
    LoginFailed,
    NetworkUnreachable,
    Timeout,
    MissingSetting,
    Other
}

public sealed record CloudProbeResult(
    bool IsReachable,
    CloudFailureKind FailureKind,
    string? Reason);

public sealed class CloudConfigurationException : InvalidOperationException
{
    public CloudConfigurationException(string message)
        : base(message)
    {
    }
}

public static class SecretRedactor
{
    private const string RedactedToken = "[REDACTED]";

    private static readonly Regex SensitiveAssignmentRegex = new(
        @"(?<prefix>(?:^|[;\s,'""(\[])(?<key>Password|Pwd|User\s*Id|Uid|Data\s*Source)\s*=\s*)(?<value>""[^""]*""|'[^']*'|[^;\r\n""']*)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Redact(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        return SensitiveAssignmentRegex.Replace(
            text,
            match => $"{match.Groups["prefix"].Value}{RedactedToken}");
    }
}

public static class CloudFailureClassifier
{
    public const string LoginFailedMessage = "Cloud login was rejected. Check the cloud connection setting.";
    public const string NetworkUnreachableMessage = "No internet or the cloud server is unreachable.";
    public const string TimeoutMessage = "The cloud took too long to answer.";
    public const string MissingSettingMessage = "The cloud connection setting is missing.";
    public const string OtherFailureMessage = "Unable to reach the cloud database.";

    public static CloudFailureKind ClassifySqlErrorNumber(int errorNumber) => errorNumber switch
    {
        18456 or 4060 => CloudFailureKind.LoginFailed,
        -2 => CloudFailureKind.Timeout,
        -1 or 53 or 258 or 10060 or 10061 or 11001 => CloudFailureKind.NetworkUnreachable,
        _ => CloudFailureKind.Other
    };

    public static CloudFailureKind Classify(Exception? exception, bool timeoutTriggered = false)
    {
        if (exception is null)
        {
            return timeoutTriggered ? CloudFailureKind.Timeout : CloudFailureKind.Other;
        }

        var sawNetwork = false;
        var sawTimeout = timeoutTriggered;

        foreach (var ex in EnumerateExceptions(exception))
        {
            if (ex is CloudConfigurationException)
            {
                return CloudFailureKind.MissingSetting;
            }

            if (ex is SqlException sqlEx)
            {
                var byNumber = ClassifySqlErrorNumber(sqlEx.Number);
                if (byNumber == CloudFailureKind.LoginFailed)
                {
                    return CloudFailureKind.LoginFailed;
                }

                foreach (SqlError err in sqlEx.Errors)
                {
                    var errKind = ClassifySqlErrorNumber(err.Number);
                    if (errKind == CloudFailureKind.LoginFailed)
                    {
                        return CloudFailureKind.LoginFailed;
                    }

                    if (errKind == CloudFailureKind.NetworkUnreachable)
                    {
                        sawNetwork = true;
                    }
                    else if (errKind == CloudFailureKind.Timeout)
                    {
                        sawTimeout = true;
                    }
                }

                if (byNumber == CloudFailureKind.NetworkUnreachable)
                {
                    sawNetwork = true;
                }
                else if (byNumber == CloudFailureKind.Timeout)
                {
                    sawTimeout = true;
                }
            }
            else if (ex is SocketException)
            {
                sawNetwork = true;
            }
            else if (ex is TimeoutException)
            {
                sawTimeout = true;
            }
        }

        if (sawNetwork)
        {
            return CloudFailureKind.NetworkUnreachable;
        }

        if (sawTimeout)
        {
            return CloudFailureKind.Timeout;
        }

        return CloudFailureKind.Other;
    }

    public static string GetUserMessage(CloudFailureKind kind) => kind switch
    {
        CloudFailureKind.LoginFailed => LoginFailedMessage,
        CloudFailureKind.NetworkUnreachable => NetworkUnreachableMessage,
        CloudFailureKind.Timeout => TimeoutMessage,
        CloudFailureKind.MissingSetting => MissingSettingMessage,
        CloudFailureKind.None => "Connected to cloud database.",
        _ => OtherFailureMessage
    };

    public static bool IsBlockedFailure(CloudFailureKind kind) =>
        kind is CloudFailureKind.LoginFailed or CloudFailureKind.MissingSetting;

    public static bool IsRetryableFailure(CloudFailureKind kind) =>
        kind is CloudFailureKind.NetworkUnreachable or CloudFailureKind.Timeout;

    private static IEnumerable<Exception> EnumerateExceptions(Exception root)
    {
        var stack = new Stack<Exception>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            yield return current;

            if (current is AggregateException agg)
            {
                foreach (var inner in agg.InnerExceptions)
                {
                    stack.Push(inner);
                }
            }
            else if (current.InnerException is not null)
            {
                stack.Push(current.InnerException);
            }
        }
    }
}

/// <summary>
/// Retries at most 3 times ONLY for NetworkUnreachable and Timeout failures,
/// never retrying SQL login rejections (18456/4060) or configuration errors.
/// </summary>
public sealed class CloudSqlExecutionStrategy : Microsoft.EntityFrameworkCore.SqlServerRetryingExecutionStrategy
{
    public const int CloudMaxRetryCount = 3;

    public CloudSqlExecutionStrategy(ExecutionStrategyDependencies dependencies)
        : base(dependencies, CloudMaxRetryCount, TimeSpan.FromSeconds(5), errorNumbersToAdd: null)
    {
    }

    protected override bool ShouldRetryOn(Exception exception)
    {
        var kind = CloudFailureClassifier.Classify(exception);
        return CloudFailureClassifier.IsRetryableFailure(kind);
    }

    internal bool ShouldRetryException(Exception exception) => ShouldRetryOn(exception);
}
