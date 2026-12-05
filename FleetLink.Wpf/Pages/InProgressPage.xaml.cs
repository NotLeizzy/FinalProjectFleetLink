using System.Windows.Controls;

namespace FleetLink.Wpf.Pages;

public partial class InProgressPage : UserControl
{
    public InProgressPage(string pageName)
    {
        InitializeComponent();
        PageName.Text = $"{pageName} is not available in the WPF host yet.";
    }
}
