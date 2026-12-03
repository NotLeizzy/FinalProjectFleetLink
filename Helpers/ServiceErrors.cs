using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace FinalProjectFleetLink.Helpers;

public sealed class FriendlyServiceException : Exception
{
    public FriendlyServiceException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

public static class ServiceErrors
{
    public static FriendlyServiceException Database(string operation, Exception exception)
    {
        var message = exception switch
        {
            DbUpdateException => $"Unable to {operation}. The changes could not be saved. Please try again.",
            SqlException => $"Unable to {operation}. The database is temporarily unavailable. Please try again.",
            _ => $"Unable to {operation}. Please try again."
        };

        return new FriendlyServiceException(message, exception);
    }

    public static async Task ExecuteDatabaseAsync(
        Func<Task> operation,
        string operationDescription)
    {
        try
        {
            await operation();
        }
        catch (FriendlyServiceException)
        {
            throw;
        }
        catch (Exception exception) when (exception is DbUpdateException or SqlException)
        {
            throw Database(operationDescription, exception);
        }
    }

    public static async Task<T> ExecuteDatabaseAsync<T>(
        Func<Task<T>> operation,
        string operationDescription)
    {
        try
        {
            return await operation();
        }
        catch (FriendlyServiceException)
        {
            throw;
        }
        catch (Exception exception) when (exception is DbUpdateException or SqlException)
        {
            throw Database(operationDescription, exception);
        }
    }
}
