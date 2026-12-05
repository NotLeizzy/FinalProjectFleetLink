using System.Windows;
using System.Windows.Controls;

namespace FleetLink.Wpf;

public sealed class NavigationService
{
    private readonly ContentControl _contentHost;
    private readonly TextBlock _breadcrumbPage;
    private readonly TextBlock _breadcrumbSeparator;
    private readonly TextBlock _breadcrumbAction;
    private readonly Button _backButton;
    private string _currentPageTitle = "Dashboard";

    public NavigationService(
        ContentControl contentHost,
        TextBlock breadcrumbPage,
        TextBlock breadcrumbSeparator,
        TextBlock breadcrumbAction,
        Button backButton)
    {
        _contentHost = contentHost;
        _breadcrumbPage = breadcrumbPage;
        _breadcrumbSeparator = breadcrumbSeparator;
        _breadcrumbAction = breadcrumbAction;
        _backButton = backButton;
    }

    public void Navigate(UserControl page, string pageTitle)
    {
        _currentPageTitle = pageTitle;
        _contentHost.Content = page;
        SetAction(pageTitle);
    }

    public void SetAction(string text)
    {
        _breadcrumbPage.Text = _currentPageTitle;
        var isRoot = string.IsNullOrWhiteSpace(text) ||
                     string.Equals(text, _currentPageTitle, StringComparison.OrdinalIgnoreCase);

        _breadcrumbSeparator.Visibility = isRoot ? Visibility.Collapsed : Visibility.Visible;
        _breadcrumbAction.Visibility = isRoot ? Visibility.Collapsed : Visibility.Visible;
        _backButton.Visibility = isRoot ? Visibility.Collapsed : Visibility.Visible;
        _breadcrumbAction.Text = text;
    }
}
