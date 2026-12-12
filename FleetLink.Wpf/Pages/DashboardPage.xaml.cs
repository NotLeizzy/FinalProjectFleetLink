using System.Collections.ObjectModel;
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

public partial class DashboardPage : UserControl
{
    private readonly DashboardService _service = new();
    private IReadOnlyList<VehicleStatusCount> _lastStatuses = [];
    private CancellationTokenSource? _loadCts;
    private bool _loading;

    private sealed record KpiDisplay(string Label, string Value, string Icon, Module? TargetModule, object? Filter = null)
    {
        public Cursor CardCursor => TargetModule.HasValue ? Cursors.Hand : Cursors.Arrow;
    }

    public event Action<Module, object?>? NavigateRequested;

    public DashboardPage()
    {
        InitializeComponent();
        ConfigureTable();
        ConfigureQuickActions();
        Loaded += async (_, _) => await LoadAsync();
    }

    private void ConfigureTable()
    {
        ExpiringGrid.AutoGenerateColumns = false;
        ExpiringGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Type",
            Binding = new System.Windows.Data.Binding(nameof(ExpiringItem.RecordType)),
            Width = new DataGridLength(0.9, DataGridLengthUnitType.Star),
            MinWidth = 95
        });
        ExpiringGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Name",
            Binding = new System.Windows.Data.Binding(nameof(ExpiringItem.Name)) { Converter = new EmptyTextConverter() },
            Width = new DataGridLength(1.4, DataGridLengthUnitType.Star),
            MinWidth = 130
        });
        ExpiringGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Branch",
            Binding = new System.Windows.Data.Binding(nameof(ExpiringItem.Branch)) { Converter = new EmptyTextConverter() },
            Width = new DataGridLength(1.0, DataGridLengthUnitType.Star),
            MinWidth = 110
        });
        ExpiringGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Expiry",
            Binding = new System.Windows.Data.Binding(nameof(ExpiringItem.ExpiryDate)) { Converter = new FriendlyDateTimeConverter() },
            Width = new DataGridLength(0.9, DataGridLengthUnitType.Star),
            MinWidth = 115
        });

        AbnormalFuelGrid.AutoGenerateColumns = false;
        AbnormalFuelGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Date",
            Binding = new System.Windows.Data.Binding(nameof(AbnormalFuelItem.FuelDate)) { Converter = new FriendlyDateTimeConverter() },
            Width = new DataGridLength(1.3, DataGridLengthUnitType.Star),
            MinWidth = 155
        });
        AbnormalFuelGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Plate No.",
            Binding = new System.Windows.Data.Binding(nameof(AbnormalFuelItem.PlateNo)),
            Width = new DataGridLength(0.9, DataGridLengthUnitType.Star),
            MinWidth = 100
        });
        AbnormalFuelGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Branch",
            Binding = new System.Windows.Data.Binding(nameof(AbnormalFuelItem.Branch)) { Converter = new EmptyTextConverter() },
            Width = new DataGridLength(1.1, DataGridLengthUnitType.Star),
            MinWidth = 115
        });
        AbnormalFuelGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Liters",
            HeaderStyle = (Style)FindResource("RightAlignedHeaderStyle"),
            ElementStyle = (Style)FindResource("RightAlignedCellStyle"),
            Binding = new System.Windows.Data.Binding(nameof(AbnormalFuelItem.Liters)) { Converter = new FriendlyNumberConverter() },
            Width = new DataGridLength(0.8, DataGridLengthUnitType.Star),
            MinWidth = 85
        });
        AbnormalFuelGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Total Cost",
            HeaderStyle = (Style)FindResource("RightAlignedHeaderStyle"),
            ElementStyle = (Style)FindResource("RightAlignedCellStyle"),
            Binding = new System.Windows.Data.Binding(nameof(AbnormalFuelItem.TotalCost)) { Converter = new FriendlyCurrencyConverter() },
            Width = new DataGridLength(0.9, DataGridLengthUnitType.Star),
            MinWidth = 100
        });
        AbnormalFuelGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Odometer",
            HeaderStyle = (Style)FindResource("RightAlignedHeaderStyle"),
            ElementStyle = (Style)FindResource("RightAlignedCellStyle"),
            Binding = new System.Windows.Data.Binding(nameof(AbnormalFuelItem.Odometer)) { Converter = new FriendlyNumberConverter() },
            Width = new DataGridLength(0.9, DataGridLengthUnitType.Star),
            MinWidth = 95
        });
    }

    private void ConfigureQuickActions()
    {
        QuickActionsPanel.Children.Clear();
        var isAdmin = Session.CurrentUser?.Role == Role.Administrator;
        AbnormalFuelCard.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;
        if (isAdmin)
        {
            Header.Subtitle = "Calm system-wide overview across branches";
            AddQuickAction("Users", Module.Users);
            AddQuickAction("Branches", Module.Branches);
            AddQuickAction("Reports", Module.Reports);
        }
        else
        {
            Header.Subtitle = $"Branch operations overview | {(Session.IsHeadOffice ? "All branches" : Session.CurrentUser?.FullName)}";
            AddQuickAction("Vehicles", Module.Vehicles);
            AddQuickAction("Assignments", Module.Assignments);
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

    private async Task LoadAsync()
    {
        Busy.BeginBusy();
        try
        {
            _loading = true;
            BranchComboBox.ItemsSource = await BranchFilterService.GetOptionsAsync(Module.Dashboard);
            BranchComboBox.DisplayMemberPath = nameof(BranchFilterOption.DisplayName);
            BranchComboBox.SelectedValuePath = nameof(BranchFilterOption.BranchId);
            if (BranchComboBox.Items.Count > 0)
            {
                BranchComboBox.SelectedIndex = 0;
            }
            if (!Session.IsHeadOffice)
            {
                BranchComboBox.IsEnabled = false;
            }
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
            var snapshot = await _service.GetSnapshotAsync(option.BranchId);
            ct.ThrowIfCancellationRequested();

            HideInlineError();
            var role = Session.CurrentUser?.Role ?? Role.FleetManager;
            var isAdmin = role == Role.Administrator;
            AbnormalFuelCard.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;
            Module? IfAccessible(Module module) => Permissions.CanAccess(role, module) ? module : null;

            KpiItems.ItemsSource = isAdmin
                ? new ObservableCollection<KpiDisplay>(
                [
                    new("Total Vehicles", snapshot.Kpis.TotalVehicles.ToString(), "\uE804", Module.Vehicles),
                    new("Active Drivers", snapshot.Kpis.ActiveDrivers.ToString(), "\uE716", Module.Drivers, DriverStatus.Active),
                    new("Trips Today", snapshot.Kpis.TripsToday.ToString(), "\uE707", Module.Reports, ReportType.TripsSummary),
                    new("Maintenance Due", snapshot.Kpis.MaintenanceDue.ToString(), "\uE90F", Module.Reports, ReportType.OverdueUpcomingMaintenance)
                ])
                : new ObservableCollection<KpiDisplay>(
                [
                    new("Total Vehicles", snapshot.Kpis.TotalVehicles.ToString("N0"), "\uE804", IfAccessible(Module.Vehicles)),
                    new("Vehicles Without Driver", snapshot.Kpis.VehiclesWithoutCurrentDriver.ToString("N0"), "\uE8AB", IfAccessible(Module.Assignments)),
                    new("Trips In Transit", snapshot.Kpis.TripsInTransit.ToString("N0"), "\uE806", IfAccessible(Module.Reports), ReportType.TripsSummary),
                    new("Maintenance Due", snapshot.Kpis.MaintenanceDue.ToString("N0"), "\uE90F", IfAccessible(Module.Reports), ReportType.OverdueUpcomingMaintenance)
                ]);

            ExpiringGrid.ItemsSource = snapshot.ExpiringItems;
            var hasExpiring = snapshot.ExpiringItems.Count > 0;
            ExpiringGrid.Visibility = hasExpiring ? Visibility.Visible : Visibility.Collapsed;
            ExpiringEmpty.Visibility = hasExpiring ? Visibility.Collapsed : Visibility.Visible;

            if (!isAdmin)
            {
                AbnormalFuelGrid.ItemsSource = snapshot.RecentAbnormalFuelLogs;
                var hasAbnormal = snapshot.RecentAbnormalFuelLogs.Count > 0;
                AbnormalFuelGrid.Visibility = hasAbnormal ? Visibility.Visible : Visibility.Collapsed;
                AbnormalFuelEmpty.Visibility = hasAbnormal ? Visibility.Collapsed : Visibility.Visible;
            }

            _lastStatuses = snapshot.VehicleStatuses;
            DrawChart(_lastStatuses);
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

    private void DrawChart(IReadOnlyList<VehicleStatusCount> statuses)
    {
        StatusChart.Children.Clear();
        var max = statuses.Count == 0 ? 0 : statuses.Max(x => x.Count);
        NoDataText.Visibility = max <= 0 ? Visibility.Visible : Visibility.Collapsed;
        if (max <= 0) return;

        var width = Math.Max(220, StatusChart.ActualWidth);
        var height = Math.Max(140, StatusChart.ActualHeight);
        var slot = width / statuses.Count;
        var colors = new[] { "#2E9D68", "#D98B0B", "#2F80B7", "#D64545" };

        for (var i = 0; i < statuses.Count; i++)
        {
            var count = Math.Max(0, statuses[i].Count);
            var barHeight = (height - 42) * count / (double)max;
            var barWidth = Math.Max(24, Math.Min(56, slot * 0.5));
            var left = i * slot + (slot - barWidth) / 2;

            var valueLabel = new TextBlock
            {
                Text = count.ToString(),
                Width = slot,
                TextAlignment = TextAlignment.Center,
                FontWeight = FontWeights.SemiBold,
                Foreground = (SolidColorBrush)FindResource("NavyBrush")
            };
            Canvas.SetLeft(valueLabel, i * slot);
            Canvas.SetTop(valueLabel, Math.Max(0, height - barHeight - 40));
            StatusChart.Children.Add(valueLabel);

            var bar = new Rectangle
            {
                Width = barWidth,
                Height = barHeight,
                RadiusX = 6,
                RadiusY = 6,
                Fill = (SolidColorBrush)new BrushConverter().ConvertFromString(colors[i % colors.Length])!
            };
            Canvas.SetLeft(bar, left);
            Canvas.SetTop(bar, height - barHeight - 22);
            StatusChart.Children.Add(bar);

            var label = new TextBlock
            {
                Text = statuses[i].Status,
                Width = slot,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
                Foreground = (SolidColorBrush)FindResource("MutedBrush")
            };
            Canvas.SetLeft(label, i * slot);
            Canvas.SetTop(label, height - 18);
            StatusChart.Children.Add(label);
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
        StatusChart.Children.Add(axis);
    }

    private void KpiCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: KpiDisplay { TargetModule: Module targetModule } kpi })
        {
            NavigateRequested?.Invoke(targetModule, kpi.Filter);
        }
    }

    private void StatusChart_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_lastStatuses.Count > 0)
        {
            DrawChart(_lastStatuses);
        }
    }

    private async void BranchComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) await RefreshAsync();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshAsync();
}
