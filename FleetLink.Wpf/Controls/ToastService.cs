using System;

namespace FleetLink.Wpf.Controls;

public enum ToastKind
{
    Success,
    Warning,
    Error
}

public static class ToastService
{
    private static Action<string, ToastKind>? _handler;

    public static bool IsAttached => _handler is not null;

    public static void Register(Action<string, ToastKind> handler) => _handler = handler;

    public static void Unregister(Action<string, ToastKind> handler)
    {
        if (_handler == handler)
        {
            _handler = null;
        }
    }

    public static void Success(string message) => _handler?.Invoke(message, ToastKind.Success);
    public static void Warning(string message) => _handler?.Invoke(message, ToastKind.Warning);
    public static void Error(string message) => _handler?.Invoke(message, ToastKind.Error);
}
