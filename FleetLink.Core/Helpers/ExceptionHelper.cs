using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FinalProjectFleetLink.Helpers;

public static class ExceptionHelper
{
    public const string GenericFriendlyMessage =
        "Something went wrong. The problem was recorded. Please try again or contact your administrator.";

    public static string ToFriendlyMessage(Exception ex)
    {
        if (ex is DbUpdateException dbEx && TryFindSqlException(dbEx, out var dbSqlEx))
        {
            var mapped = MapSqlNumber(dbSqlEx.Number);
            if (mapped is not null)
            {
                return mapped;
            }
        }

        if (TryFindSqlException(ex, out var sqlEx))
        {
            var mapped = MapSqlNumber(sqlEx.Number);
            if (mapped is not null)
            {
                return mapped;
            }
        }

        return SecretRedactor.Redact(ex.Message);
    }

    public static void Log(Exception? ex, string source)
    {
        if (ex is null)
        {
            return;
        }

        try
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var logDir = Path.Combine(appData, "FleetLink", "logs");
            Directory.CreateDirectory(logDir);

            var logFile = Path.Combine(logDir, $"error-{DateTime.Now:yyyyMMdd}.log");
            var user = Session.CurrentUser;
            var userId = user?.UserId.ToString() ?? "anonymous";
            var role = user?.Role.ToString() ?? "none";

            var safeMessage = SecretRedactor.Redact(ex.Message);
            var safeDetails = SecretRedactor.Redact(ex.ToString());
            var entry =
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Source={source} UserId={userId} Role={role}{Environment.NewLine}" +
                $"Message: {safeMessage}{Environment.NewLine}" +
                $"StackTrace:{Environment.NewLine}{safeDetails}{Environment.NewLine}" +
                new string('-', 60) + Environment.NewLine;

            File.AppendAllText(logFile, entry);
        }
        catch
        {
            // Never throw from the logger.
        }
    }

    private static string? MapSqlNumber(int number) => number switch
    {
        2601 or 2627 => "This value already exists",
        547 => "This record is used by other records and cannot be removed",
        -2 => "The server took too long to respond",
        53 or 4060 or 18456 or 10060 => "Cannot reach the database. Check your connection.",
        _ => null
    };

    private static bool TryFindSqlException(Exception? ex, out SqlException sqlException)
    {
        while (ex is not null)
        {
            if (ex is SqlException sql)
            {
                sqlException = sql;
                return true;
            }
            ex = ex.InnerException;
        }

        sqlException = null!;
        return false;
    }
}
