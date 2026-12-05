using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace FleetLink.Wpf.Controls;

public partial class SearchBox : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(SearchBox), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnTextChanged));
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(nameof(Placeholder), typeof(string), typeof(SearchBox), new PropertyMetadata("Search"));

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string Placeholder { get => (string)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }
    public event TextChangedEventHandler? SearchTextChanged;

    public SearchBox()
    {
        InitializeComponent();
        Input.SetBinding(TextBox.TextProperty, new Binding(nameof(Text)) { Source = this, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        Input.SetBinding(TextBox.ToolTipProperty, new Binding(nameof(Placeholder)) { Source = this });
    }

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SearchBox box && box.IsInitialized)
        {
            box.ClearButton.Visibility = string.IsNullOrEmpty(box.Text) ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private void Input_TextChanged(object sender, TextChangedEventArgs e) => SearchTextChanged?.Invoke(this, e);
    private void ClearButton_Click(object sender, RoutedEventArgs e) => Text = string.Empty;
}
