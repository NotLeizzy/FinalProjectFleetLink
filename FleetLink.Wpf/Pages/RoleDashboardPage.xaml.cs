using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public partial class RoleDashboardPage : UserControl
{
    private readonly Role _role;
    private readonly DispatcherDashboardService _dispatcher = new();
    private readonly MaintenanceDashboardService _maintenance = new();
    private readonly FuelDashboardService _fuel = new();
    private CancellationTokenSource? _loadCts;
    private bool _loading;

    private sealed record KpiDisplay(string Label, string Value, string Icon, Module TargetModule, object? Filter = null);

    public event Action<Module, object?>? NavigateRequested;

    public RoleDashboardPage(Role role)
    {
        _role = role;
        InitializeComponent();
        Header.Title = role switch
        {
            Role.Dispatcher => "Dispatch dashboard",
            Role.MaintenanceOfficer => "Maintenance dashboard",
            _ => "Fuel dashboard"
        };
        Header.Subtitle = Session.IsHeadOffice
            ? "Current operational activity"
            : $"Branch operations | {Session.CurrentUser?.FullName}";
        ConfigureLayout();
        Loaded += async (_, _) => await LoadAsync();
    }

    private void ConfigureLayout()
    {
        ListGrid.AutoGenerateColumns = false;
        QuickActionsPanel.Children.Clear();

        if (_role == Role.Dispatcher)
        {
            ListCard.Visibility = Visibility.Collapsed;
            AddQuickAction("Shipments", Module.Shipments);
            AddQuickAction("Trips", Module.Trips);
            AddQuickAction("Dispatch", Module.Dispatch);
        }
        else if (_role == Role.MaintenanceOfficer)
        {
            ListTitle.Text = "Vehicles with maintenance due";
            Add(ListGrid, "Plate No", nameof(MaintenanceUrgencyItem.PlateNo), 110);
            Add(ListGrid, "What is Due", nameof(MaintenanceUrgencyItem.MaintenanceType), 120);
            Add(ListGrid, "Due State", nameof(MaintenanceUrgencyItem.DueState), 110);
            Add(ListGrid, "Due Date", nameof(MaintenanceUrgencyItem.ScheduledDate), 110, "yyyy-MM-dd");
            Add(ListGrid, "Branch", nameof(MaintenanceUrgencyItem.BranchName), -1);
            AddQuickAction("Maintenance", Module.Maintenance);
        }
        else
        {
            ListTitle.Text = "Recent abnormal fuel logs";
            Add(ListGrid, "Date", nameof(FuelDashboardAbnormalEntry.FuelDate), 140, "yyyy-MM-dd HH:mm");
            Add(ListGrid, "Plate No", nameof(FuelDashboardAbnormalEntry.PlateNo), 110);
            Add(ListGrid, "Branch", nameof(FuelDashboardAbnormalEntry.BranchName), -1);
            Add(ListGrid, "Liters", nameof(FuelDashboardAbnormalEntry.Liters), 95, "0.##");
            Add(ListGrid, "Total Cost", nameof(FuelDashboardAbnormalEntry.TotalCost), 110, "₱#,##0.00");
            Add(ListGrid, "Actual Km/L", nameof(FuelDashboardAbnormalEntry.ActualKmPerLiter), 100, "0.##");
            AddQuickAction("Fuel Logs", Module.FuelMonitor);
            AddQuickAction("Reports", Module.Reports);
        }
    }

    private void AddQuickAction(string label, Module targetModule)
    {
        var button = new Button
        {
            Content = label,
            Style = (Style)FindResource("SecondaryButtonStyle"),
            MinWidth = 110,
            Height = 36
        };
        button.Click += (_, _) => NavigateRequested?.Invoke(targetModule, null);
        QuickActionsPanel.Children.Add(button);
    }

    private static void Add(DataGrid grid, string header, string path, double width, string? format = null)
    {
        var binding = new System.Windows.Data.Binding(path);
        if (format is not null) binding.StringFormat = format;
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            Binding = binding,
            Width = width < 0 ? new DataGridLength(1, DataGridLengthUnitType.Star) : new DataGridLength(width)
        });
    }

    private async Task LoadAsync()
    {
        Busy.BeginBusy();
        try
        {
            _loading = true;
            BranchComboBox.ItemsSource = await BranchFilterService.GetOptionsAsync(Module.Dashboard);
            BranchComboBox.DisplayMemberPath = nameof(BranchFilterOption.DisplayName);
            BranchComboBox.SelectedValuePath = nameof(BranchFilterOption.BranchId);
            if (BranchComboBox.Items.Count > 0) BranchComboBox.SelectedIndex = 0;
            if (!Session.IsHeadOffice) BranchComboBox.IsEnabled = false;
            HideInlineError();
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Dashboard Load");
            ShowInlineError("Dashboard filters could not be loaded: " + ExceptionHelper.ToFriendlyMessage(ex));
        }
        finally
        {
            _loading = false;
            Busy.EndBusy();
        }
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (BranchComboBox.SelectedItem is not BranchFilterOption option) return;

        _loadCts?.Cancel();
        _loadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _loadCts = cts;
        var ct = cts.Token;

        Busy.BeginBusy();
        try
        {
            if (_role == Role.Dispatcher)
            {
                var s = await _dispatcher.GetSnapshotAsync(option.BranchId);
                ct.ThrowIfCancellationRequested();
                KpiItems.ItemsSource = new ObservableCollection<KpiDisplay>(
                [
                    new("Trips Today", s.Kpis.TripsScheduledToday.ToString(), "\uE787", Module.Trips),
                    new("Trips In Transit", s.Kpis.TripsInTransit.ToString(), "\uE707", Module.Trips, TripStatus.InTransit),
                    new("Available Vehicles", s.Kpis.VehiclesAvailable.ToString(), "\uE804", Module.Trips),
                    new("Active Drivers", s.Kpis.DriversActive.ToString(), "\uE716", Module.Trips)
                ]);
            }
            else if (_role == Role.MaintenanceOfficer)
            {
                var s = await _maintenance.GetSnapshotAsync(option.BranchId);
                ct.ThrowIfCancellationRequested();
                KpiItems.ItemsSource = new ObservableCollection<KpiDisplay>(
                [
                    new("In Maintenance", s.Kpis.InProgress.ToString(), "\uE90F", Module.Maintenance, MaintenanceStatus.InProgress),
                    new("Maintenance Due", s.VehiclesToService.Count.ToString(), "\uE7BA", Module.Maintenance, true)
                ]);
                BindList(s.VehiclesToService);
            }
            else
            {
                var s = await _fuel.GetSnapshotAsync(option.BranchId);
                ct.ThrowIfCancellationRequested();
                KpiItems.ItemsSource = new ObservableCollection<KpiDisplay>(
                [
                    new("Abnormal Fuel Flags", s.Kpis.AbnormalLogsLast30Days.ToString("N0"), "\uE7BA", Module.FuelMonitor, true),
                    new("Liters This Month", $"{s.Kpis.LitersThisMonth:N2} L", "\uE83A", Module.FuelMonitor),
                    new("Fuel Cost This Month", $"₱{s.Kpis.FuelCostThisMonth:N2}", "\uE9D2", Module.FuelMonitor)
                ]);
                BindList(s.AbnormalEntries);
            }
            HideInlineError();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Dashboard Error");
            ShowInlineError("Dashboard could not be loaded: " + ExceptionHelper.ToFriendlyMessage(ex));
        }
        finally
        {
            Busy.EndBusy();
        }
    }

    private void ShowInlineError(string message)
    {
        InlineErrorText.Text = message;
        InlineErrorBanner.Visibility = Visibility.Visible;
    }

    private void HideInlineError()
    {
        InlineErrorText.Text = string.Empty;
        InlineErrorBanner.Visibility = Visibility.Collapsed;
    }

    private void BindList<T>(IReadOnlyList<T> items)
    {
        ListGrid.ItemsSource = items;
        var hasItems = items.Count > 0;
        ListGrid.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
        ListEmpty.Visibility = hasItems ? Visibility.Collapsed : Visibility.Visible;
    }

    private void KpiCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: KpiDisplay kpi })
        {
            NavigateRequested?.Invoke(kpi.TargetModule, kpi.Filter);
        }
    }

    private async void BranchComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) await RefreshAsync();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshAsync();
}
