using System.Windows;
using System.Windows.Input;

namespace FleetLink.Wpf.Controls;

public partial class DialogWindow : Window
{
    public Func<Task<bool>>? ValidatePrimaryAsync { get; set; }

    public DialogWindow(string title, object content, string primaryText = "OK", string cancelText = "Cancel")
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        DialogContentHost.Content = content;
        PrimaryButton.Content = primaryText;
        CancelButton.Content = cancelText;
    }

    public static bool? ShowDialog(Window owner, string title, object content, string primaryText = "OK", string cancelText = "Cancel")
    {
        var dialog = new DialogWindow(title, content, primaryText, cancelText) { Owner = owner };
        return dialog.ShowDialog();
    }

    private async void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        if (ValidatePrimaryAsync is null || await ValidatePrimaryAsync())
        {
            DialogResult = true;
        }
    }
    private void CancelButton_Click(object sender, RoutedEventArgs e) { DialogResult = false; }
    private void DialogWindow_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            e.Handled = true;
        }
    }
}
