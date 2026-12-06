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
    private static Action<string, ToastKind, string?, Action?>? _actionHandler;

    public static bool IsAttached => _handler is not null || _actionHandler is not null;

    public static void Register(Action<string, ToastKind> handler) => _handler = handler;

    public static void Register(Action<string, ToastKind, string?, Action?> handler) => _actionHandler = handler;

    public static void Unregister(Action<string, ToastKind> handler)
    {
        if (_handler == handler)
        {
            _handler = null;
        }
    }

    public static void Unregister(Action<string, ToastKind, string?, Action?> handler)
    {
        if (_actionHandler == handler)
        {
            _actionHandler = null;
        }
    }

    public static void Success(string message) => Notify(message, ToastKind.Success, null, null);
    public static void Success(string message, string actionLabel, Action onAction) => Notify(message, ToastKind.Success, actionLabel, onAction);
    public static void Warning(string message) => Notify(message, ToastKind.Warning, null, null);
    public static void Error(string message) => Notify(message, ToastKind.Error, null, null);

    private static void Notify(string message, ToastKind kind, string? actionLabel, Action? onAction)
    {
        if (_actionHandler is not null)
        {
            _actionHandler(message, kind, actionLabel, onAction);
            return;
        }

        _handler?.Invoke(message, kind);
    }
}
