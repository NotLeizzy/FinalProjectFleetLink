using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;
using FleetLink.Wpf.Helpers;
using FleetLink.Wpf.Pages;

namespace FleetLink.Wpf;

public partial class MainWindow : Window
{
    private readonly NavigationService _navigationService;
    private readonly DispatcherTimer _toastTimer;
    private Button? _selectedMenuButton;
    private Module? _currentModule;
    private Action? _toastAction;

    public MainWindow()
    {
        InitializeComponent();
        _navigationService = new NavigationService(ContentHost, BreadcrumbPage, BreadcrumbSeparator, BreadcrumbAction, BackButton);
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
        _toastTimer.Tick += (_, _) => HideToast();
        Loaded += MainWindow_Loaded;
        Closing += (_, _) =>
        {
            if (Session.IsLoggedIn)
            {
                App.SyncCoordinator.TriggerSyncOnExit();
            }
        };
        Closed += (_, _) =>
        {
            App.SyncCoordinator.StateChanged -= SyncCoordinator_StateChanged;
            ToastService.Unregister(ShowToast);
        };
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        ToastService.Register(ShowToast);
        App.SyncCoordinator.StateChanged += SyncCoordinator_StateChanged;
        ApplySyncSnapshot(App.SyncCoordinator.CurrentState);
        var user = Session.CurrentUser;
        if (user is null)
        {
            ReturnToLogin();
            return;
        }

        var branchName = user.IsHeadOffice ? "Head Office" : await GetBranchNameAsync(user.BranchId);
        ApplyUserProfile(user.FullName, user.Role, branchName);
        BuildMenu(user.Role);
        App.SyncCoordinator.TriggerSyncAfterLogin();
    }

    internal void ApplyUserProfile(string fullName, Role role, string branchName)
    {
        var roleName = GetRoleName(role);
        var cleanName = string.IsNullOrWhiteSpace(fullName) ? roleName : fullName.Trim();
        var isDuplicateRole = string.Equals(cleanName, roleName, StringComparison.OrdinalIgnoreCase);

        UserFullName.Text = cleanName;
        UserFullName.ToolTip = cleanName;
        UserRole.Text = roleName;
        UserRolePill.ToolTip = roleName;
        UserRolePill.Visibility = isDuplicateRole ? Visibility.Collapsed : Visibility.Visible;

        AvatarInitials.Text = HeaderAvatarInitials.Text = GetInitials(cleanName);

        var resolvedBranch = string.IsNullOrWhiteSpace(branchName) ? "Head Office" : branchName.Trim();
        UserBranch.Text = resolvedBranch;
        UserBranch.ToolTip = resolvedBranch;
        BranchChip.Text = resolvedBranch;
    }

    private void BuildMenu(Role role)
    {
        MenuPanel.Children.Clear();
        var index = 1;
        foreach (var module in Enum.GetValues<Module>())
        {
            if (!Permissions.CanAccess(role, module))
            {
                continue;
            }

            var name = GetModuleName(module);
            var button = new Button
            {
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        new TextBlock { Text = GetModuleIcon(module), FontFamily = (FontFamily)FindResource("FluentIconsFont"), FontSize = 17, Width = 30, VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center }
                    }
                },
                Tag = module,
                Style = (Style)FindResource("SidebarMenuButtonStyle"),
                ToolTip = index <= 7 ? $"{name} (Ctrl+{index})" : name,
                IsTabStop = true
            };
            AutomationProperties.SetName(button, name);
            button.Click += ModuleButton_Click;
            MenuPanel.Children.Add(button);
            index++;
        }

        if (MenuPanel.Children.Count > 0 && MenuPanel.Children[0] is Button first)
        {
            SelectModule(first);
        }
    }

    private void ModuleButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button)
        {
            SelectModule(button);
        }
    }

    private void SelectModule(Button button, object? filter = null)
    {
        if (button.Tag is not Module module)
        {
            return;
        }

        if (_selectedMenuButton is not null)
        {
            SidebarItem.SetIsSelected(_selectedMenuButton, false);
        }

        _selectedMenuButton = button;
        SidebarItem.SetIsSelected(button, true);
        _currentModule = module;
        var moduleName = GetModuleName(module);

        if (module == Module.Dashboard)
        {
            _navigationService.Navigate(CreateDashboardPage(), moduleName);
        }
        else if (module is Module.Users or Module.Branches && Session.CurrentUser?.Role == Role.Administrator)
        {
            var adminPage = new AdminListPage(module == Module.Users);
            adminPage.ActionChanged += _navigationService.SetAction;
            _navigationService.Navigate(adminPage, moduleName);
        }
        else if (module == Module.Vehicles)
        {
            var vehiclesPage = new VehiclesPage(filter as VehicleStatus?);
            vehiclesPage.ActionChanged += _navigationService.SetAction;
            _navigationService.Navigate(vehiclesPage, moduleName);
        }
        else if (module == Module.Drivers)
        {
            var driversPage = new DriversPage(filter as DriverStatus?);
            driversPage.ActionChanged += _navigationService.SetAction;
            _navigationService.Navigate(driversPage, moduleName);
        }
        else if (module == Module.Assignments)
        {
            var assignmentsPage = new AssignmentsPage();
            assignmentsPage.ActionChanged += _navigationService.SetAction;
            _navigationService.Navigate(assignmentsPage, moduleName);
        }
        else if (module == Module.Shipments)
        {
            var shipmentsPage = new ShipmentsPage();
            shipmentsPage.ActionChanged += _navigationService.SetAction;
            _navigationService.Navigate(shipmentsPage, moduleName);
        }
        else if (module == Module.Trips)
        {
            var tripsPage = new TripsPage(filter as TripStatus?);
            tripsPage.ActionChanged += _navigationService.SetAction;
            _navigationService.Navigate(tripsPage, moduleName);
        }
        else if (module == Module.Dispatch)
        {
            var dispatchPage = new DispatchPage();
            dispatchPage.ActionChanged += _navigationService.SetAction;
            _navigationService.Navigate(dispatchPage, moduleName);
        }
        else if (module == Module.Maintenance && Session.CurrentUser?.Role is Role.FleetManager or Role.MaintenanceOfficer)
        {
            var maintenancePage = new MaintenancePage(filter as MaintenanceStatus?, filter is bool b && b);
            maintenancePage.ActionChanged += _navigationService.SetAction;
            _navigationService.Navigate(maintenancePage, moduleName);
        }
        else if (module == Module.FuelMonitor && Session.CurrentUser?.Role is Role.FleetManager or Role.FuelFinanceClerk)
        {
            var fuelPage = new FuelMonitorPage(filter is bool b && b);
            fuelPage.ActionChanged += _navigationService.SetAction;
            _navigationService.Navigate(fuelPage, moduleName);
        }
        else if (module == Module.Reports)
        {
            var reportsPage = new ReportsPage(filter as ReportType?);
            reportsPage.ActionChanged += _navigationService.SetAction;
            _navigationService.Navigate(reportsPage, moduleName);
        }
        else
        {
            _navigationService.Navigate(new InProgressPage(moduleName), moduleName);
        }

        RefreshButton.Visibility = module == Module.Dashboard ? Visibility.Visible : Visibility.Collapsed;
    }

    private void NavigateToModule(Module module, object? filter)
    {
        foreach (var child in MenuPanel.Children)
        {
            if (child is Button btn && btn.Tag is Module m && m == module)
            {
                SelectModule(btn, filter);
                return;
            }
        }
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedMenuButton is not null)
        {
            SelectModule(_selectedMenuButton);
        }
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control)
        {
            return;
        }

        var index = e.Key switch
        {
            Key.D1 or Key.NumPad1 => 0,
            Key.D2 or Key.NumPad2 => 1,
            Key.D3 or Key.NumPad3 => 2,
            Key.D4 or Key.NumPad4 => 3,
            Key.D5 or Key.NumPad5 => 4,
            Key.D6 or Key.NumPad6 => 5,
            Key.D7 or Key.NumPad7 => 6,
            _ => -1
        };

        if (index >= 0 && index < MenuPanel.Children.Count && MenuPanel.Children[index] is Button btn)
        {
            SelectModule(btn);
            e.Handled = true;
        }
    }

    private void ShowToast(string message, ToastKind kind, string? actionLabel, Action? onAction)
    {
        _toastTimer.Stop();
        ToastText.Text = SecretRedactor.Redact(message);
        if (!string.IsNullOrWhiteSpace(actionLabel) && onAction is not null)
        {
            _toastAction = onAction;
            ToastActionButton.Content = actionLabel;
            ToastActionButton.Visibility = Visibility.Visible;
        }
        else
        {
            _toastAction = null;
            ToastActionButton.Visibility = Visibility.Collapsed;
        }

        ToastBanner.Background = new SolidColorBrush(kind switch
        {
            ToastKind.Success => Color.FromRgb(220, 252, 231),
            ToastKind.Warning => Color.FromRgb(254, 243, 199),
            _ => Color.FromRgb(254, 226, 226)
        });
        var fg = new SolidColorBrush(kind switch
        {
            ToastKind.Success => Color.FromRgb(22, 101, 52),
            ToastKind.Warning => Color.FromRgb(146, 64, 14),
            _ => Color.FromRgb(185, 28, 28)
        });
        ToastText.Foreground = fg;
        ToastIcon.Foreground = fg;
        ToastIcon.Text = kind switch
        {
            ToastKind.Success => "\uE73E",
            ToastKind.Warning => "\uE7BA",
            _ => "\uEA39"
        };
        ToastBanner.Visibility = Visibility.Visible;
        _toastTimer.Interval = _toastAction is not null ? TimeSpan.FromSeconds(6) : TimeSpan.FromSeconds(3.5);
        _toastTimer.Start();
    }

    private void HideToast()
    {
        _toastTimer.Stop();
        _toastAction = null;
        ToastActionButton.Visibility = Visibility.Collapsed;
        ToastBanner.Visibility = Visibility.Collapsed;
    }

    private void ToastActionButton_Click(object sender, RoutedEventArgs e)
    {
        var action = _toastAction;
        HideToast();
        action?.Invoke();
    }

    private void DismissToast_Click(object sender, RoutedEventArgs e) => HideToast();

    private void SyncCoordinator_StateChanged(object? sender, SyncStatusSnapshot snapshot)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => ApplySyncSnapshot(snapshot));
            return;
        }

        ApplySyncSnapshot(snapshot);
    }

    internal void ApplySyncSnapshot(SyncStatusSnapshot snapshot)
    {
        SyncNowButton.IsEnabled = !snapshot.IsSyncing;
        SyncNowButton.ToolTip = snapshot.IsSyncing
            ? "Syncing with cloud database..."
            : "Sync local changes with cloud database";

        var timePart = snapshot.LastSyncedUtc.HasValue
            ? snapshot.LastSyncedUtc.Value.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture)
            : null;
        var lastSyncedSummary = timePart is not null
            ? $"Last synced: {timePart}"
            : "Last synced: Never";

        string reason;
        switch (snapshot.ConnectionState)
        {
            case SyncConnectionState.Online:
                SyncStatusLabel.Text = timePart is not null ? $"Online · {timePart}" : "Online";
                SyncStatusDot.Fill = new SolidColorBrush(Color.FromRgb(46, 157, 104));
                reason = SecretRedactor.Redact(snapshot.Reason ?? "Connected to cloud database.");
                break;
            case SyncConnectionState.Syncing:
                SyncStatusLabel.Text = "Syncing...";
                SyncStatusDot.Fill = new SolidColorBrush(Color.FromRgb(245, 166, 35));
                reason = "Syncing with cloud database...";
                break;
            case SyncConnectionState.CloudBlocked:
                SyncStatusLabel.Text = timePart is not null ? $"Blocked · {timePart}" : "Blocked";
                SyncStatusDot.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                reason = SecretRedactor.Redact(
                    !string.IsNullOrWhiteSpace(snapshot.Reason)
                        ? snapshot.Reason
                        : CloudFailureClassifier.GetUserMessage(snapshot.FailureKind));
                break;
            default:
                SyncStatusLabel.Text = timePart is not null ? $"Offline · {timePart}" : "Offline";
                SyncStatusDot.Fill = new SolidColorBrush(Color.FromRgb(148, 163, 184));
                reason = SecretRedactor.Redact(
                    !string.IsNullOrWhiteSpace(snapshot.Reason)
                        ? snapshot.Reason
                        : CloudFailureClassifier.NetworkUnreachableMessage);
                break;
        }

        var conflictWord = snapshot.ConflictCount == 1 ? "conflict" : "conflicts";
        var conflictSummary = $"{snapshot.ConflictCount} {conflictWord}";
        SyncConflictText.Text = conflictSummary;
        SyncConflictText.Foreground = snapshot.ConflictCount > 0
            ? new SolidColorBrush(Color.FromRgb(255, 196, 92))
            : (Brush)FindResource("SidebarMutedBrush");

        var fullTooltip = $"{reason}\n{lastSyncedSummary} · {conflictSummary}";
        SyncStatusRow.ToolTip = fullTooltip;
        SyncStatusLabel.ToolTip = fullTooltip;
        SyncConflictText.ToolTip = fullTooltip;
    }

    private async void SyncNowButton_Click(object sender, RoutedEventArgs e)
    {
        SyncNowButton.IsEnabled = false;
        try
        {
            var result = await App.SyncCoordinator.SyncNowAsync();
            if (!IsLoaded)
            {
                return;
            }

            switch (result.Status)
            {
                case SyncRunStatus.Success when result.ConflictCount > 0:
                    ToastService.Warning($"Sync finished ({result.PushedCount} pushed, {result.PulledCount} pulled, {result.ConflictCount} conflict(s)).");
                    break;
                case SyncRunStatus.Success:
                    ToastService.Success($"Sync complete ({result.PushedCount} pushed, {result.PulledCount} pulled).");
                    break;
                case SyncRunStatus.CloudBlocked when result.IsThrottled:
                    ToastService.Warning(SecretRedactor.Redact(result.Message ?? "Please wait before trying again."));
                    break;
                case SyncRunStatus.CloudBlocked:
                    ToastService.Error(SecretRedactor.Redact(result.Message ?? CloudFailureClassifier.GetUserMessage(result.FailureKind)));
                    break;
                case SyncRunStatus.Offline:
                    ToastService.Warning(SecretRedactor.Redact(result.Message ?? CloudFailureClassifier.GetUserMessage(result.FailureKind)));
                    break;
                case SyncRunStatus.PartialFailure:
                    ToastService.Error(SecretRedactor.Redact($"Sync completed with {result.FailedCount} failed item(s) and {result.ConflictCount} conflict(s)."));
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            // Ignore cancellation on window/app close.
        }
        catch (Exception ex)
        {
            if (IsLoaded)
            {
                ToastService.Error(SecretRedactor.Redact($"Sync failed: {ex.Message}"));
            }
        }
        finally
        {
            if (IsLoaded)
            {
                SyncNowButton.IsEnabled = !App.SyncCoordinator.CurrentState.IsSyncing;
            }
        }
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentModule == Module.Dashboard && ContentHost.Content is DashboardPage dashboard)
        {
            _ = dashboard.RefreshAsync();
        }
        else if (_currentModule == Module.Dashboard && ContentHost.Content is RoleDashboardPage roleDashboard)
        {
            _ = roleDashboard.RefreshAsync();
        }
    }

    private UserControl CreateDashboardPage()
    {
        if (Session.CurrentUser?.Role is Role.Dispatcher or Role.MaintenanceOfficer or Role.FuelFinanceClerk)
        {
            var rolePage = new RoleDashboardPage(Session.CurrentUser.Role);
            rolePage.NavigateRequested += NavigateToModule;
            return rolePage;
        }

        var page = new DashboardPage();
        page.NavigateRequested += NavigateToModule;
        return page;
    }

    private void UserCardBorder_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (IsDescendantOfButton(e.OriginalSource as DependencyObject))
        {
            return;
        }

        ToggleUserCardPopup();
        e.Handled = true;
    }

    private void UserCardBorder_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (IsDescendantOfButton(e.OriginalSource as DependencyObject))
        {
            return;
        }

        UserCardPopup.IsOpen = true;
        Dispatcher.BeginInvoke(() => PopupSignOutButton.Focus(), DispatcherPriority.Input);
        e.Handled = true;
    }

    private void ToggleUserCardPopup()
    {
        UserCardPopup.IsOpen = !UserCardPopup.IsOpen;
        if (UserCardPopup.IsOpen)
        {
            Dispatcher.BeginInvoke(() => PopupSignOutButton.Focus(), DispatcherPriority.Input);
        }
    }

    private void PopupSignOutButton_Click(object sender, RoutedEventArgs e)
    {
        UserCardPopup.IsOpen = false;
        SignOutButton_Click(sender, e);
    }

    private void UserCardPopup_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            UserCardPopup.IsOpen = false;
            e.Handled = true;
        }
    }

    private static bool IsDescendantOfButton(DependencyObject? source)
    {
        var current = source;
        while (current is not null)
        {
            if (current is ButtonBase)
            {
                return true;
            }
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private void SignOutButton_Click(object sender, RoutedEventArgs e)
    {
        UserCardPopup.IsOpen = false;
        Session.Logout();
        ReturnToLogin();
    }

    private void ReturnToLogin()
    {
        var loginWindow = new LoginWindow();
        Application.Current.MainWindow = loginWindow;
        loginWindow.Show();
        Close();
    }

    private static async Task<string> GetBranchNameAsync(int? branchId)
    {
        if (!branchId.HasValue)
        {
            return "Head Office";
        }

        await using var db = DbContextFactory.Create();
        var branch = await db.Branches.FindAsync(branchId.Value);
        return branch?.BranchName ?? "Branch";
    }

    private static string GetRoleName(Role role) => role switch
    {
        Role.Administrator => "Administrator",
        Role.FleetManager => "Fleet Manager",
        Role.Dispatcher => "Dispatcher",
        Role.MaintenanceOfficer => "Maintenance Officer",
        Role.FuelFinanceClerk => "Fuel/Finance Clerk",
        _ => role.ToString()
    };

    private static string GetModuleName(Module module) => module switch
    {
        Module.Users => "Users",
        Module.Branches => "Branches",
        Module.Vehicles => "Vehicles",
        Module.Drivers => "Drivers",
        Module.Assignments => "Assignments",
        Module.Shipments => "Shipments",
        Module.Trips => "Trips",
        Module.Dispatch => "Dispatch",
        Module.Maintenance => "Maintenance",
        Module.FuelMonitor => "Fuel Monitor",
        Module.Reports => "Reports",
        _ => "Dashboard"
    };

    private static string GetModuleIcon(Module module) => module switch
    {
        Module.Users => "\uE77B",
        Module.Branches => "\uE825",
        Module.Vehicles => "\uE804",
        Module.Drivers => "\uE716",
        Module.Assignments => "\uE8AB",
        Module.Shipments => "\uE7B8",
        Module.Trips => "\uE707",
        Module.Dispatch => "\uE724",
        Module.Maintenance => "\uE90F",
        Module.FuelMonitor => "\uE83A",
        Module.Reports => "\uE9D2",
        _ => "\uE80F"
    };

    private static string GetInitials(string fullName)
    {
        var trimmed = fullName.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return "?";
        }

        var parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2
            ? $"{parts[0][0]}{parts[^1][0]}".ToUpperInvariant()
            : trimmed[..Math.Min(2, trimmed.Length)].ToUpperInvariant();
    }
}

public static class SidebarItem
{
    public static readonly DependencyProperty IsSelectedProperty = DependencyProperty.RegisterAttached(
        "IsSelected",
        typeof(bool),
        typeof(SidebarItem),
        new PropertyMetadata(false));

    public static bool GetIsSelected(DependencyObject obj) => (bool)obj.GetValue(IsSelectedProperty);
    public static void SetIsSelected(DependencyObject obj, bool value) => obj.SetValue(IsSelectedProperty, value);
}
