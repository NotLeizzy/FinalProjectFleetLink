using System;
using System.Threading.Tasks;
using System.Windows;
using FinalProjectFleetLink.Helpers;

namespace FleetLink.Wpf.Controls;

public static class ServiceCallHelper
{
    public static async Task<bool> RunAsync(Window? owner, Func<Task> serviceCall, BusyOverlay busyOverlay, string errorTitle = "Operation failed")
    {
        ArgumentNullException.ThrowIfNull(serviceCall);
        ArgumentNullException.ThrowIfNull(busyOverlay);
        busyOverlay.BeginBusy();
        try
        {
            await serviceCall();
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, errorTitle);
            var message = ExceptionHelper.ToFriendlyMessage(ex);
            if (ToastService.IsAttached) ToastService.Error(message);
            else if (owner is not null) MessageDialog.Error(owner, message, errorTitle);
            return false;
        }
        finally
        {
            busyOverlay.EndBusy();
        }
    }

    public static async Task<T?> RunAsync<T>(Window? owner, Func<Task<T>> serviceCall, BusyOverlay busyOverlay, string errorTitle = "Operation failed")
    {
        ArgumentNullException.ThrowIfNull(serviceCall);
        ArgumentNullException.ThrowIfNull(busyOverlay);
        busyOverlay.BeginBusy();
        try
        {
            return await serviceCall();
        }
        catch (OperationCanceledException)
        {
            return default;
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, errorTitle);
            var message = ExceptionHelper.ToFriendlyMessage(ex);
            if (ToastService.IsAttached) ToastService.Error(message);
            else if (owner is not null) MessageDialog.Error(owner, message, errorTitle);
            return default;
        }
        finally
        {
            busyOverlay.EndBusy();
        }
    }
}
