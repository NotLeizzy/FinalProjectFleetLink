using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using FinalProjectFleetLink.Models;

namespace FleetLink.Wpf.Controls;

public partial class StatusChip : UserControl
{
    public static readonly DependencyProperty StatusCodeProperty = DependencyProperty.Register(nameof(StatusCode), typeof(int), typeof(StatusChip), new PropertyMetadata(0, OnStatusChanged));
    public static readonly DependencyProperty StatusTypeProperty = DependencyProperty.Register(nameof(StatusType), typeof(Type), typeof(StatusChip), new PropertyMetadata(null, OnStatusChanged));
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(nameof(IsActive), typeof(bool?), typeof(StatusChip), new PropertyMetadata(null, OnStatusChanged));
    public static readonly DependencyProperty ActiveTextProperty = DependencyProperty.Register(nameof(ActiveText), typeof(string), typeof(StatusChip), new PropertyMetadata("Active", OnStatusChanged));
    public static readonly DependencyProperty InactiveTextProperty = DependencyProperty.Register(nameof(InactiveText), typeof(string), typeof(StatusChip), new PropertyMetadata("Inactive", OnStatusChanged));
    public static readonly DependencyProperty ChipBackgroundProperty = DependencyProperty.Register(nameof(ChipBackground), typeof(Brush), typeof(StatusChip), new PropertyMetadata(Brushes.LightGray));
    public static readonly DependencyProperty ChipForegroundProperty = DependencyProperty.Register(nameof(ChipForeground), typeof(Brush), typeof(StatusChip), new PropertyMetadata(Brushes.DimGray));

    public int StatusCode { get => (int)GetValue(StatusCodeProperty); set => SetValue(StatusCodeProperty, value); }
    public Type? StatusType { get => (Type?)GetValue(StatusTypeProperty); set => SetValue(StatusTypeProperty, value); }
    public bool? IsActive { get => (bool?)GetValue(IsActiveProperty); set => SetValue(IsActiveProperty, value); }
    public string ActiveText { get => (string)GetValue(ActiveTextProperty); set => SetValue(ActiveTextProperty, value); }
    public string InactiveText { get => (string)GetValue(InactiveTextProperty); set => SetValue(InactiveTextProperty, value); }
    public string StatusName { get => (string)GetValue(StatusNameProperty); private set => SetValue(StatusNamePropertyKey, value); }
    public Brush ChipBackground { get => (Brush)GetValue(ChipBackgroundProperty); private set => SetValue(ChipBackgroundProperty, value); }
    public Brush ChipForeground { get => (Brush)GetValue(ChipForegroundProperty); private set => SetValue(ChipForegroundProperty, value); }

    private static readonly DependencyPropertyKey StatusNamePropertyKey = DependencyProperty.RegisterReadOnly(nameof(StatusName), typeof(string), typeof(StatusChip), new PropertyMetadata("Unknown"));
    public static readonly DependencyProperty StatusNameProperty = StatusNamePropertyKey.DependencyProperty;

    public StatusChip()
    {
        InitializeComponent();
        StatusType = typeof(VehicleStatus);
    }

    private static void OnStatusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not StatusChip chip)
        {
            return;
        }

        if (chip.IsActive.HasValue)
        {
            var active = chip.IsActive.Value;
            chip.StatusName = active ? chip.ActiveText : chip.InactiveText;
            chip.ChipBackground = new SolidColorBrush(active ? Color.FromRgb(220, 252, 231) : Color.FromRgb(241, 245, 249));
            chip.ChipForeground = new SolidColorBrush(active ? Color.FromRgb(22, 101, 52) : Color.FromRgb(71, 85, 105));
            return;
        }

        if (chip.StatusType is not null)
        {
            var enumValue = Enum.ToObject(chip.StatusType, chip.StatusCode);
            var name = Enum.IsDefined(chip.StatusType, enumValue) ? enumValue.ToString() : "Unknown";
            chip.StatusName = name ?? "Unknown";
            var lower = chip.StatusName.ToLowerInvariant();
            chip.ChipBackground = lower.Contains("inactive") || lower.Contains("cancel") ? new SolidColorBrush(Color.FromRgb(254, 226, 226)) : lower.Contains("complete") || lower.Contains("available") || lower == "active" || lower == "delivered" ? new SolidColorBrush(Color.FromRgb(220, 252, 231)) : lower.Contains("progress") || lower.Contains("trip") || lower.Contains("transit") ? new SolidColorBrush(Color.FromRgb(219, 234, 254)) : new SolidColorBrush(Color.FromRgb(254, 243, 199));
            chip.ChipForeground = lower.Contains("inactive") || lower.Contains("cancel") ? new SolidColorBrush(Color.FromRgb(185, 28, 28)) : lower.Contains("complete") || lower.Contains("available") || lower == "active" || lower == "delivered" ? new SolidColorBrush(Color.FromRgb(22, 101, 52)) : lower.Contains("progress") || lower.Contains("trip") || lower.Contains("transit") ? new SolidColorBrush(Color.FromRgb(30, 64, 175)) : new SolidColorBrush(Color.FromRgb(146, 64, 14));
        }
    }
}

public sealed class StatusCodeToNameConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int code && parameter is Type enumType && enumType.IsEnum)
        {
            var enumValue = Enum.ToObject(enumType, code);
            return Enum.IsDefined(enumType, enumValue) ? enumValue.ToString()! : "Unknown";
        }
        return "Unknown";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
