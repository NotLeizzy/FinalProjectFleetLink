using System.Windows;
using System.Windows.Controls;

namespace FleetLink.Wpf.Controls;

public partial class StatCard : UserControl
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(string), typeof(StatCard), new PropertyMetadata("\uE716"));
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(object), typeof(StatCard), new PropertyMetadata(null));
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(StatCard), new PropertyMetadata(string.Empty));

    public string Icon { get => (string)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public object? Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }

    public StatCard() => InitializeComponent();
}
