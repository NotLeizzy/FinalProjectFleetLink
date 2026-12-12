using System.Windows;
using FinalProjectFleetLink.Helpers;

namespace FleetLink.Wpf.Controls;

public static class MessageDialog
{
    public static MessageBoxResult Info(Window owner, string message, string title = "Information") => Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Information);
    public static MessageBoxResult Success(Window owner, string message, string title = "Success") => Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Information);
    public static MessageBoxResult Warning(Window owner, string message, string title = "Warning") => Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
    public static MessageBoxResult Error(Window owner, string message, string title = "Error") => Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Error);
    public static MessageBoxResult Confirm(Window owner, string message, string title = "Confirm") => Show(owner, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question);

    private static MessageBoxResult Show(Window owner, string message, string title, MessageBoxButton buttons, MessageBoxImage image) =>
        MessageBox.Show(owner, SecretRedactor.Redact(message), title, buttons, image);
}
