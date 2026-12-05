using System;
using System.Threading.Tasks;
using System.Windows;
using FinalProjectFleetLink.Helpers;

namespace FleetLink.Wpf.Controls;

public static class ServiceCallHelper
{
    public static async Task<bool> RunAsync(Window owner, Func<Task> serviceCall, BusyOverlay busyOverlay, string errorTitle = "Operation failed")
    {
        ArgumentNullException.ThrowIfNull(serviceCall);
        ArgumentNullException.ThrowIfNull(busyOverlay);
        busyOverlay.IsBusy = true;
        try
        {
            await serviceCall();
            return true;
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, errorTitle);
            var message = ExceptionHelper.ToFriendlyMessage(ex);
            if (ToastService.IsAttached) ToastService.Error(message);
            else MessageDialog.Error(owner, message, errorTitle);
            return false;
        }
        finally
        {
            busyOverlay.IsBusy = false;
        }
    }

    public static async Task<T?> RunAsync<T>(Window owner, Func<Task<T>> serviceCall, BusyOverlay busyOverlay, string errorTitle = "Operation failed")
    {
        ArgumentNullException.ThrowIfNull(serviceCall);
        ArgumentNullException.ThrowIfNull(busyOverlay);
        busyOverlay.IsBusy = true;
        try
        {
            return await serviceCall();
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, errorTitle);
            var message = ExceptionHelper.ToFriendlyMessage(ex);
            if (ToastService.IsAttached) ToastService.Error(message);
            else MessageDialog.Error(owner, message, errorTitle);
            return default;
        }
        finally
        {
            busyOverlay.IsBusy = false;
        }
    }
}
