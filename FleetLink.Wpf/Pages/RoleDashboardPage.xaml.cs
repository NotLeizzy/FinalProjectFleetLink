using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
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
    private IReadOnlyList<CostBarPoint> _lastCosts = [];
    private string _chartBarHex = "#14507A";
    private bool _loading;

    private sealed record KpiDisplay(string Label, string Value, string Icon, Module? TargetModule, object? Filter = null)
    {
        public Cursor CardCursor => TargetModule.HasValue ? Cursors.Hand : Cursors.Arrow;
    }

    private sealed record CostBarPoint(string Label, decimal Cost);

    private sealed record FuelRecentDisplay(
        DateTime FuelDate,
        string PlateNo,
        string TripDisplay,
        decimal Liters,
        decimal TotalCost,
        string KmPerLiterDisplay,
        string AbnormalText,
        string BranchName);

    private sealed record FuelAbnormalDisplay(
        DateTime FuelDate,
        string PlateNo,
        string ActualKmPerLiterDisplay,
        decimal ExpectedKmPerLiter,
        string DiffPercentDisplay,
        decimal TotalCost,
        string BranchName);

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
        PrimaryListGrid.AutoGenerateColumns = false;
        SecondaryListGrid.AutoGenerateColumns = false;
        QuickActionsPanel.Children.Clear();

        if (_role == Role.Dispatcher)
        {
            ChartCard.Visibility = Visibility.Collapsed;

            PrimaryListTitle.Text = "Trips needing dispatch";
            PrimaryListEmpty.Message = "No scheduled trips departing within the next 24 hours.";
            AddNumericColumn(PrimaryListGrid, "Trip", nameof(DispatchQueueItem.TripId), 0.7, 70, new FriendlyNumberConverter());
            AddColumn(PrimaryListGrid, "Vehicle", nameof(DispatchQueueItem.VehiclePlate), 1.0, 95);
            AddColumn(PrimaryListGrid, "Driver", nameof(DispatchQueueItem.DriverName), 1.2, 115);
            AddColumn(PrimaryListGrid, "Departure", nameof(DispatchQueueItem.PlannedDeparture), 1.2, 145, new FriendlyDateTimeConverter());
            AddNumericColumn(PrimaryListGrid, "Shipments", nameof(DispatchQueueItem.ShipmentCount), 0.8, 85, new FriendlyNumberConverter());
            AddColumn(PrimaryListGrid, "Branch", nameof(DispatchQueueItem.BranchName), 1.0, 105, new EmptyTextConverter());

            SecondaryListTitle.Text = "Late trips";
            SecondaryListEmpty.Message = "No in-transit trips are past their planned arrival.";
            AddNumericColumn(SecondaryListGrid, "Trip", nameof(LateTripItem.TripId), 0.7, 70, new FriendlyNumberConverter());
            AddColumn(SecondaryListGrid, "Vehicle", nameof(LateTripItem.VehiclePlate), 1.0, 95);
            AddColumn(SecondaryListGrid, "Driver", nameof(LateTripItem.DriverName), 1.2, 115);
            AddColumn(SecondaryListGrid, "Planned Arrival", nameof(LateTripItem.PlannedArrival), 1.2, 145, new FriendlyDateTimeConverter());
            AddNumericColumn(SecondaryListGrid, "Shipments", nameof(LateTripItem.ShipmentCount), 0.8, 85, new FriendlyNumberConverter());
            AddColumn(SecondaryListGrid, "Branch", nameof(LateTripItem.BranchName), 1.0, 105, new EmptyTextConverter());

            AddQuickAction("Shipments", Module.Shipments);
            AddQuickAction("Trips", Module.Trips);
            AddQuickAction("Dispatch", Module.Dispatch);
        }
        else if (_role == Role.MaintenanceOfficer)
        {
            ChartCard.Visibility = Visibility.Visible;
            ChartTitle.Text = "Maintenance cost per month - last 6 months";
            _chartBarHex = "#F5A623";

            PrimaryListTitle.Text = "Vehicles to service";
            PrimaryListEmpty.Message = "No vehicles currently have overdue or due-soon maintenance.";
            AddColumn(PrimaryListGrid, "Plate No", nameof(MaintenanceUrgencyItem.PlateNo), 0.9, 95);
            AddColumn(PrimaryListGrid, "Type", nameof(MaintenanceUrgencyItem.MaintenanceType), 0.9, 95);
            AddColumn(PrimaryListGrid, "Due State", nameof(MaintenanceUrgencyItem.DueState), 0.8, 90);
            AddColumn(PrimaryListGrid, "Due Date", nameof(MaintenanceUrgencyItem.ScheduledDate), 1.0, 115, new FriendlyDateTimeConverter());
            AddNumericColumn(PrimaryListGrid, "Due Odo", nameof(MaintenanceUrgencyItem.DueOdometer), 0.8, 85, new FriendlyNumberConverter());
            AddNumericColumn(PrimaryListGrid, "Current Odo", nameof(MaintenanceUrgencyItem.CurrentOdometer), 0.9, 95, new FriendlyNumberConverter());
            AddNumericColumn(PrimaryListGrid, "Days Late", nameof(MaintenanceUrgencyItem.DaysOverdue), 0.7, 80, new FriendlyNumberConverter());
            AddNumericColumn(PrimaryListGrid, "Km Late", nameof(MaintenanceUrgencyItem.KmOverdue), 0.7, 80, new FriendlyNumberConverter());
            AddColumn(PrimaryListGrid, "Branch", nameof(MaintenanceUrgencyItem.BranchName), 1.0, 105, new EmptyTextConverter());

            SecondaryListTitle.Text = "Currently in the workshop";
            SecondaryListEmpty.Message = "No vehicles are currently in maintenance.";
            AddColumn(SecondaryListGrid, "Plate No", nameof(MaintenanceWorkshopItem.PlateNo), 1.0, 100);
            AddColumn(SecondaryListGrid, "Type", nameof(MaintenanceWorkshopItem.MaintenanceType), 1.0, 100);
            AddColumn(SecondaryListGrid, "Scheduled", nameof(MaintenanceWorkshopItem.ScheduledDate), 1.0, 115, new FriendlyDateTimeConverter());
            AddColumn(SecondaryListGrid, "Branch", nameof(MaintenanceWorkshopItem.BranchName), 1.1, 115, new EmptyTextConverter());

            AddQuickAction("Maintenance", Module.Maintenance);
        }
        else
        {
            ChartCard.Visibility = Visibility.Visible;
            ChartTitle.Text = "Fuel cost per month - last 6 months";
            _chartBarHex = "#14507A";

            PrimaryListTitle.Text = "Recent fuel entries (last 10)";
            PrimaryListEmpty.Message = "No fuel entries recorded yet.";
            AddColumn(PrimaryListGrid, "Date", nameof(FuelRecentDisplay.FuelDate), 1.3, 150, new FriendlyDateTimeConverter());
            AddColumn(PrimaryListGrid, "Plate No", nameof(FuelRecentDisplay.PlateNo), 0.9, 95);
            AddColumn(PrimaryListGrid, "Trip", nameof(FuelRecentDisplay.TripDisplay), 0.7, 75);
            AddNumericColumn(PrimaryListGrid, "Liters", nameof(FuelRecentDisplay.Liters), 0.7, 75, new FriendlyNumberConverter());
            AddNumericColumn(PrimaryListGrid, "Total Cost", nameof(FuelRecentDisplay.TotalCost), 0.9, 95, new FriendlyCurrencyConverter());
            AddNumericColumn(PrimaryListGrid, "Km/L", nameof(FuelRecentDisplay.KmPerLiterDisplay), 0.7, 70);
            AddColumn(PrimaryListGrid, "Abnormal", nameof(FuelRecentDisplay.AbnormalText), 0.7, 80);
            AddColumn(PrimaryListGrid, "Branch", nameof(FuelRecentDisplay.BranchName), 1.0, 105, new EmptyTextConverter());

            SecondaryListTitle.Text = "Abnormal fuel logs (last 10)";
            SecondaryListEmpty.Message = "No abnormal fuel logs recorded.";
            AddColumn(SecondaryListGrid, "Date", nameof(FuelAbnormalDisplay.FuelDate), 1.3, 150, new FriendlyDateTimeConverter());
            AddColumn(SecondaryListGrid, "Plate No", nameof(FuelAbnormalDisplay.PlateNo), 0.9, 95);
            AddNumericColumn(SecondaryListGrid, "Actual Km/L", nameof(FuelAbnormalDisplay.ActualKmPerLiterDisplay), 0.8, 90);
            AddNumericColumn(SecondaryListGrid, "Expected", nameof(FuelAbnormalDisplay.ExpectedKmPerLiter), 0.8, 85, new FriendlyNumberConverter());
            AddNumericColumn(SecondaryListGrid, "Diff %", nameof(FuelAbnormalDisplay.DiffPercentDisplay), 0.7, 75);
            AddNumericColumn(SecondaryListGrid, "Total Cost", nameof(FuelAbnormalDisplay.TotalCost), 0.9, 95, new FriendlyCurrencyConverter());
            AddColumn(SecondaryListGrid, "Branch", nameof(FuelAbnormalDisplay.BranchName), 1.0, 105, new EmptyTextConverter());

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
            MinWidth = 110
        };
        button.Click += (_, _) => NavigateRequested?.Invoke(targetModule, null);
        QuickActionsPanel.Children.Add(button);
    }

    private static void AddColumn(DataGrid grid, string header, string path, double starWeight, double minWidth, System.Windows.Data.IValueConverter? converter = null)
    {
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            Binding = new System.Windows.Data.Binding(path) { Converter = converter },
            Width = new DataGridLength(starWeight, DataGridLengthUnitType.Star),
            MinWidth = minWidth
        });
    }

    private void AddNumericColumn(DataGrid grid, string header, string path, double starWeight, double minWidth, System.Windows.Data.IValueConverter? converter = null)
    {
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            HeaderStyle = (Style)FindResource("RightAlignedHeaderStyle"),
            ElementStyle = (Style)FindResource("RightAlignedCellStyle"),
            Binding = new System.Windows.Data.Binding(path) { Converter = converter },
            Width = new DataGridLength(starWeight, DataGridLengthUnitType.Star),
            MinWidth = minWidth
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
                    new("Pending Shipments", s.Kpis.PendingShipments.ToString("N0"), "\uE7B8", Module.Shipments),
                    new("Scheduled Today", s.Kpis.TripsScheduledToday.ToString("N0"), "\uE787", Module.Trips),
                    new("Trips In Transit", s.Kpis.TripsInTransit.ToString("N0"), "\uE707", Module.Trips, TripStatus.InTransit),
                    new("Completed Today", s.Kpis.CompletedToday.ToString("N0"), "\uE73E", Module.Trips, TripStatus.Completed)
                ]);
                BindLists(s.TripsNeedingDispatch, s.LateTrips);
                _lastCosts = [];
            }
            else if (_role == Role.MaintenanceOfficer)
            {
                var s = await _maintenance.GetSnapshotAsync(option.BranchId);
                ct.ThrowIfCancellationRequested();
                KpiItems.ItemsSource = new ObservableCollection<KpiDisplay>(
                [
                    new("Overdue", s.Kpis.Overdue.ToString("N0"), "\uE7BA", Module.Maintenance, true),
                    new("In Progress", s.Kpis.InProgress.ToString("N0"), "\uE90F", Module.Maintenance, MaintenanceStatus.InProgress),
                    new("Completed This Month", s.Kpis.CompletedThisMonth.ToString("N0"), "\uE73E", Module.Maintenance, MaintenanceStatus.Completed)
                ]);
                BindLists(s.VehiclesToService, s.CurrentlyInWorkshop);
                _lastCosts = s.MonthlyCosts.Select(item => new CostBarPoint(item.Month, item.Cost)).ToList();
                DrawCostChart(_lastCosts);
            }
            else
            {
                var s = await _fuel.GetSnapshotAsync(option.BranchId);
                ct.ThrowIfCancellationRequested();
                KpiItems.ItemsSource = new ObservableCollection<KpiDisplay>(
                [
                    new("Fuel Entries Today", s.Kpis.FuelEntriesToday.ToString("N0"), "\uE787", Module.FuelMonitor),
                    new("Liters This Month", $"{s.Kpis.LitersThisMonth:N2} L", "\uE83A", Module.FuelMonitor),
                    new("Fuel Cost This Month", $"₱{s.Kpis.FuelCostThisMonth:N2}", "\uE9D2", Module.FuelMonitor),
                    new("Abnormal Flags (30d)", s.Kpis.AbnormalLogsLast30Days.ToString("N0"), "\uE7BA", Module.FuelMonitor, true)
                ]);
                var recentRows = s.RecentEntries.Select(item => new FuelRecentDisplay(
                    item.FuelDate,
                    item.PlateNo,
                    item.TripId.HasValue ? $"Trip {item.TripId.Value}" : "-",
                    item.Liters,
                    item.TotalCost,
                    item.KmPerLiter?.ToString("0.##", CultureInfo.InvariantCulture) ?? "-",
                    item.IsAbnormal ? "Yes" : "No",
                    item.BranchName)).ToList();
                var abnormalRows = s.AbnormalEntries.Select(item => new FuelAbnormalDisplay(
                    item.FuelDate,
                    item.PlateNo,
                    item.ActualKmPerLiter?.ToString("0.##", CultureInfo.InvariantCulture) ?? "-",
                    item.ExpectedKmPerLiter,
                    item.PercentDifference.HasValue ? $"{item.PercentDifference.Value:+0.0;-0.0;0.0}%" : "-",
                    item.TotalCost,
                    item.BranchName)).ToList();
                BindLists(recentRows, abnormalRows);
                _lastCosts = s.MonthlyCosts.Select(item => new CostBarPoint(item.Month, item.Cost)).ToList();
                DrawCostChart(_lastCosts);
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

    private void BindLists<TPrimary, TSecondary>(IReadOnlyList<TPrimary> primaryItems, IReadOnlyList<TSecondary> secondaryItems)
    {
        PrimaryListGrid.ItemsSource = primaryItems;
        var hasPrimary = primaryItems.Count > 0;
        PrimaryListGrid.Visibility = hasPrimary ? Visibility.Visible : Visibility.Collapsed;
        PrimaryListEmpty.Visibility = hasPrimary ? Visibility.Collapsed : Visibility.Visible;

        SecondaryListGrid.ItemsSource = secondaryItems;
        var hasSecondary = secondaryItems.Count > 0;
        SecondaryListGrid.Visibility = hasSecondary ? Visibility.Visible : Visibility.Collapsed;
        SecondaryListEmpty.Visibility = hasSecondary ? Visibility.Collapsed : Visibility.Visible;
    }

    private void DrawCostChart(IReadOnlyList<CostBarPoint> points)
    {
        CostChart.Children.Clear();
        var max = points.Count == 0 ? 0m : points.Max(x => x.Cost);
        NoChartDataText.Visibility = max <= 0m ? Visibility.Visible : Visibility.Collapsed;
        if (max <= 0m) return;

        var width = Math.Max(260, CostChart.ActualWidth);
        var height = Math.Max(140, CostChart.ActualHeight);
        var slot = width / points.Count;
        var fillBrush = (SolidColorBrush)new BrushConverter().ConvertFromString(_chartBarHex)!;

        for (var i = 0; i < points.Count; i++)
        {
            var cost = Math.Max(0m, points[i].Cost);
            var barHeight = (height - 44) * (double)(cost / max);
            var barWidth = Math.Max(24, Math.Min(56, slot * 0.45));
            var left = i * slot + (slot - barWidth) / 2;

            var valueLabel = new TextBlock
            {
                Text = cost > 0m ? $"₱{cost:N0}" : "₱0",
                Width = slot,
                TextAlignment = TextAlignment.Center,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = (SolidColorBrush)FindResource("NavyBrush")
            };
            Canvas.SetLeft(valueLabel, i * slot);
            Canvas.SetTop(valueLabel, Math.Max(0, height - barHeight - 40));
            CostChart.Children.Add(valueLabel);

            var bar = new Rectangle
            {
                Width = barWidth,
                Height = barHeight,
                RadiusX = 6,
                RadiusY = 6,
                Fill = fillBrush
            };
            Canvas.SetLeft(bar, left);
            Canvas.SetTop(bar, height - barHeight - 22);
            CostChart.Children.Add(bar);

            var label = new TextBlock
            {
                Text = points[i].Label,
                Width = slot,
                TextAlignment = TextAlignment.Center,
                FontSize = 12,
                Foreground = (SolidColorBrush)FindResource("MutedBrush")
            };
            Canvas.SetLeft(label, i * slot);
            Canvas.SetTop(label, height - 18);
            CostChart.Children.Add(label);
        }

        var axis = new Line
        {
            X1 = 0,
            Y1 = height - 22,
            X2 = width,
            Y2 = height - 22,
            Stroke = (SolidColorBrush)FindResource("BorderBrush"),
            StrokeThickness = 1
        };
        CostChart.Children.Add(axis);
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

    private void KpiCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: KpiDisplay { TargetModule: Module targetModule } kpi })
        {
            NavigateRequested?.Invoke(targetModule, kpi.Filter);
        }
    }

    private void CostChart_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_lastCosts.Count > 0)
        {
            DrawCostChart(_lastCosts);
        }
    }

    private async void BranchComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) await RefreshAsync();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshAsync();
}
