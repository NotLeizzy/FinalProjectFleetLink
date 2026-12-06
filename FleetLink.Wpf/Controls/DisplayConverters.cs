using System.Globalization;
using System.Windows.Data;
using FinalProjectFleetLink.Models;

namespace FleetLink.Wpf.Controls;

public sealed class FriendlyRoleConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is Role role)
        {
            return FormatRole(role);
        }

        if (value is int roleInt && Enum.IsDefined(typeof(Role), roleInt))
        {
            return FormatRole((Role)roleInt);
        }

        if (value is string roleStr && Enum.TryParse<Role>(roleStr, ignoreCase: true, out var parsed))
        {
            return FormatRole(parsed);
        }

        return value?.ToString() ?? "—";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;

    public static string FormatRole(Role role) => role switch
    {
        Role.Administrator => "Administrator",
        Role.FleetManager => "Fleet Manager",
        Role.Dispatcher => "Dispatcher",
        Role.MaintenanceOfficer => "Maintenance Officer",
        Role.FuelFinanceClerk => "Fuel/Finance Clerk",
        _ => role.ToString()
    };
}

public sealed class FriendlyDateTimeConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            DateTime dt when dt != default => dt.ToString("dd MMM yyyy, h:mm tt", CultureInfo.InvariantCulture),
            DateOnly d when d != default => d.ToString("dd MMM yyyy", CultureInfo.InvariantCulture),
            _ => "—"
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class EmptyTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var text = value?.ToString();
        return string.IsNullOrWhiteSpace(text) ? "—" : text;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class FriendlyNumberConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var format = parameter as string;
        return value switch
        {
            null => "—",
            int i => i.ToString(format ?? "N0", CultureInfo.InvariantCulture),
            long l => l.ToString(format ?? "N0", CultureInfo.InvariantCulture),
            decimal m => m.ToString(format ?? "#,##0.##", CultureInfo.InvariantCulture),
            double d => d.ToString(format ?? "#,##0.##", CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "—"
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class FriendlyCurrencyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            null => "—",
            decimal m => $"₱{m.ToString("N2", CultureInfo.InvariantCulture)}",
            double d => $"₱{d.ToString("N2", CultureInfo.InvariantCulture)}",
            int i => $"₱{i.ToString("N2", CultureInfo.InvariantCulture)}",
            _ => value.ToString() ?? "—"
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
