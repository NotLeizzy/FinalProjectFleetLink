using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;
using FleetLink.Wpf.Helpers;

namespace FleetLink.Wpf.Pages;

public partial class ReportsPage : UserControl
{
    private sealed record ReportOption(ReportType Type, string DisplayName);
    private sealed record VehicleOptionFilter(int? VehicleId, string DisplayName);
    private sealed record EnumFilterOption<T>(T? Value, string DisplayName) where T : struct, Enum;

    private readonly ReportsService _reportsService = new();
    private readonly ReportType? _initialReport;
    private ReportResult? _currentReport;
    private string _currentBranchLabel = "All branches";
    private string _currentDateRangeLabel = "All dates";
    private bool _loading;

    public event Action<string>? ActionChanged;

    public ReportsPage(ReportType? initialReport = null)
    {
        _initialReport = initialReport;
        InitializeComponent();
        Header.Title = "Reports";
        Header.Subtitle = "Generate and export operational, maintenance, and fleet reports.";
        StartDatePicker.DisplayDateEnd = DateTime.Today;
        EndDatePicker.DisplayDateEnd = DateTime.Today;
        StartDatePicker.SelectedDate = DateTime.Today.AddDays(-30);
        EndDatePicker.SelectedDate = DateTime.Today;
        ExpiryWindowComboBox.ItemsSource = new[] { 30, 60, 90 };
        ExpiryWindowComboBox.SelectedIndex = 0;

        if (!Session.IsHeadOffice)
        {
            BranchLabel.Visibility = Visibility.Collapsed;
            BranchComboBox.Visibility = Visibility.Collapsed;
        }

        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        ActionChanged?.Invoke("Reports");
        try
        {
            _loading = true;
            ReportComboBox.ItemsSource = BuildReportOptions();
            ReportComboBox.DisplayMemberPath = nameof(ReportOption.DisplayName);
            ReportComboBox.SelectedValuePath = nameof(ReportOption.Type);
            if (_initialReport.HasValue)
            {
                ReportComboBox.SelectedValue = _initialReport.Value;
            }
            if (ReportComboBox.SelectedIndex < 0 && ReportComboBox.Items.Count > 0)
            {
                ReportComboBox.SelectedIndex = 0;
            }

            var branches = await BranchFilterService.GetOptionsAsync(Module.Reports);
            BranchComboBox.ItemsSource = branches.ToList();
            BranchComboBox.DisplayMemberPath = nameof(BranchFilterOption.DisplayName);
            BranchComboBox.SelectedValuePath = nameof(BranchFilterOption.BranchId);
            if (BranchComboBox.Items.Count > 0)
            {
                BranchComboBox.SelectedIndex = 0;
            }

            await LoadVehicleOptionsAsync();

            MaintenanceTypeComboBox.ItemsSource = Enum.GetValues<MaintenanceType>()
                .Select(item => new EnumFilterOption<MaintenanceType>(item, item.ToString()))
                .Prepend(new EnumFilterOption<MaintenanceType>(null, "All types"))
                .ToList();
            MaintenanceTypeComboBox.DisplayMemberPath = nameof(EnumFilterOption<MaintenanceType>.DisplayName);
            MaintenanceTypeComboBox.SelectedIndex = 0;

            MaintenanceStatusComboBox.ItemsSource = Enum.GetValues<MaintenanceStatus>()
                .Select(item => new EnumFilterOption<MaintenanceStatus>(item, item.ToString()))
                .Prepend(new EnumFilterOption<MaintenanceStatus>(null, "All statuses"))
                .ToList();
            MaintenanceStatusComboBox.DisplayMemberPath = nameof(EnumFilterOption<MaintenanceStatus>.DisplayName);
            MaintenanceStatusComboBox.SelectedIndex = 0;

            UpdateFilterState();
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Reports Load");
            MessageDialog.Error(Window.GetWindow(this)!, "Report filters could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Reports Error");
        }
        finally
        {
            _loading = false;
        }

        await RunReportAsync();
    }

    private static List<ReportOption> BuildReportOptions()
    {
        var user = Session.CurrentUser;
        if (user is null) return [];

        var allOptions = new List<ReportOption>
        {
            new(ReportType.VehicleList, "Vehicle list"),
            new(ReportType.DriverList, "Driver list"),
            new(ReportType.TripsSummary, "Trips summary"),
            new(ReportType.MaintenanceHistory, "Maintenance history"),
            new(ReportType.MaintenanceCostPerVehicle, "Maintenance cost per vehicle"),
            new(ReportType.OverdueUpcomingMaintenance, "Overdue and upcoming maintenance"),
            new(ReportType.VehiclesWithoutRecentMaintenance, "Vehicles without maintenance in 6 months"),
            new(ReportType.UserAccounts, "User accounts"),
            new(ReportType.CurrentAssignments, "Current assignments"),
            new(ReportType.AssignmentHistory, "Assignment history"),
            new(ReportType.ExpiringDocuments, "Expiring documents"),
            new(ReportType.FuelUsage, "Fuel log list"),
            new(ReportType.FuelConsumptionSummary, "Fuel cost summary per vehicle"),
            new(ReportType.MonthlyFuelCostPerBranch, "Monthly fuel cost per branch"),
            new(ReportType.AbnormalFuelReport, "Abnormal fuel report"),
            new(ReportType.FuelCostPerTrip, "Fuel cost per trip")
        };

        return allOptions
            .Where(option => ReportsService.IsReportAllowed(user.Role, option.Type, user.IsHeadOffice))
            .ToList();
    }

    private async Task LoadVehicleOptionsAsync()
    {
        var branchId = BranchComboBox.SelectedItem is BranchFilterOption branch
            ? branch.BranchId
            : (Session.IsHeadOffice ? null : Session.CurrentUser?.BranchId);
        var vehicles = await _reportsService.GetVehicleOptionsAsync(branchId);
        VehicleComboBox.ItemsSource = vehicles
            .Select(item => new VehicleOptionFilter(item.VehicleId, item.PlateNo))
            .Prepend(new VehicleOptionFilter(null, "All vehicles"))
            .ToList();
        VehicleComboBox.DisplayMemberPath = nameof(VehicleOptionFilter.DisplayName);
        VehicleComboBox.SelectedValuePath = nameof(VehicleOptionFilter.VehicleId);
        VehicleComboBox.SelectedIndex = 0;
    }

    private void UpdateFilterState()
    {
        if (ReportComboBox.SelectedItem is not ReportOption option) return;

        var dateFilterEnabled = option.Type is ReportType.TripsSummary
            or ReportType.FuelUsage
            or ReportType.MaintenanceHistory
            or ReportType.MaintenanceCostPerVehicle
            or ReportType.AssignmentHistory
            or ReportType.FuelConsumptionSummary
            or ReportType.MonthlyFuelCostPerBranch
            or ReportType.AbnormalFuelReport
            or ReportType.FuelCostPerTrip;
        var expiryFilterEnabled = option.Type == ReportType.ExpiringDocuments;
        var vehicleFilterEnabled = option.Type is ReportType.MaintenanceHistory
            or ReportType.FuelUsage
            or ReportType.FuelConsumptionSummary
            or ReportType.AbnormalFuelReport
            or ReportType.FuelCostPerTrip;
        var maintenanceFilterEnabled = option.Type == ReportType.MaintenanceHistory;

        StartDateLabel.IsEnabled = StartDatePicker.IsEnabled = dateFilterEnabled;
        EndDateLabel.IsEnabled = EndDatePicker.IsEnabled = dateFilterEnabled;
        DaysLabel.IsEnabled = ExpiryWindowComboBox.IsEnabled = expiryFilterEnabled;
        VehicleLabel.IsEnabled = VehicleComboBox.IsEnabled = vehicleFilterEnabled;
        TypeLabel.IsEnabled = MaintenanceTypeComboBox.IsEnabled = maintenanceFilterEnabled;
        StatusLabel.IsEnabled = MaintenanceStatusComboBox.IsEnabled = maintenanceFilterEnabled;
    }

    private void DateFilterChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is DatePicker picker && picker.SelectedDate is DateTime dt && dt.Date > DateTime.Today)
        {
            picker.SelectedDate = DateTime.Today;
        }
    }

    private async void ReportComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateFilterState();
        if (!_loading)
        {
            await RunReportAsync();
        }
    }

    private async void BranchComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        await ServiceCallHelper.RunAsync(Window.GetWindow(this)!, LoadVehicleOptionsAsync, Busy, "Reports Error");
    }

    private async void RunButton_Click(object sender, RoutedEventArgs e) => await RunReportAsync();

    private async Task RunReportAsync()
    {
        if (_loading || ReportComboBox.SelectedItem is not ReportOption report ||
            BranchComboBox.SelectedItem is not BranchFilterOption branch)
        {
            return;
        }

        var usesDateRange = report.Type is ReportType.TripsSummary
            or ReportType.FuelUsage
            or ReportType.MaintenanceHistory
            or ReportType.MaintenanceCostPerVehicle
            or ReportType.AssignmentHistory
            or ReportType.FuelConsumptionSummary
            or ReportType.MonthlyFuelCostPerBranch
            or ReportType.AbnormalFuelReport
            or ReportType.FuelCostPerTrip;
        var usesExpiryWindow = report.Type == ReportType.ExpiringDocuments;
        var usesVehicle = report.Type is ReportType.MaintenanceHistory
            or ReportType.FuelUsage
            or ReportType.FuelConsumptionSummary
            or ReportType.AbnormalFuelReport
            or ReportType.FuelCostPerTrip;

        var owner = Window.GetWindow(this)!;
        Busy.BeginBusy();
        try
        {
            _currentReport = await _reportsService.GetReportAsync(
                report.Type,
                branch.BranchId,
                usesDateRange ? StartDatePicker.SelectedDate?.Date : null,
                usesExpiryWindow
                    ? DateTime.Today.AddDays((int)(ExpiryWindowComboBox.SelectedItem ?? 30))
                    : usesDateRange ? EndDatePicker.SelectedDate?.Date : null,
                usesVehicle && VehicleComboBox.SelectedItem is VehicleOptionFilter vehicle ? vehicle.VehicleId : null,
                report.Type == ReportType.MaintenanceHistory && MaintenanceTypeComboBox.SelectedItem is EnumFilterOption<MaintenanceType> type ? type.Value : null,
                report.Type == ReportType.MaintenanceHistory && MaintenanceStatusComboBox.SelectedItem is EnumFilterOption<MaintenanceStatus> status ? status.Value : null);

            _currentBranchLabel = branch.BranchId is null ? "All branches" : branch.DisplayName;
            _currentDateRangeLabel = FormatDateRangeLabel(usesDateRange, usesExpiryWindow);

            BindReport(_currentReport);
            ExportButton.IsEnabled = true;
            ActionChanged?.Invoke(report.DisplayName);
        }
        catch (Exception ex)
        {
            _currentReport = null;
            ExportButton.IsEnabled = false;
            ReportGrid.Columns.Clear();
            ReportGrid.ItemsSource = null;
            ReportTitleSummary.Text = "Report could not be loaded";
            RowCountSummary.Text = "Rows: 0";
            ExceptionHelper.Log(ex, "Report Error");
            MessageDialog.Error(owner, "The report could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Report Error");
        }
        finally
        {
            Busy.EndBusy();
        }
    }

    private void BindReport(ReportResult report)
    {
        ReportGrid.Columns.Clear();
        var emptyConverter = new EmptyTextConverter();
        for (var i = 0; i < report.Columns.Count; i++)
        {
            var header = report.Columns[i];
            var isNumeric = header.Equals("Trip ID", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Cost", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Odometer", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Liters", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Km/L", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Distance", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Capacity", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Difference", StringComparison.OrdinalIgnoreCase)
                || header.Equals("Services", StringComparison.OrdinalIgnoreCase)
                || header.Equals("Entries", StringComparison.OrdinalIgnoreCase)
                || header.Equals("Fuel Logs", StringComparison.OrdinalIgnoreCase);

            var column = new DataGridTextColumn
            {
                Header = header,
                Binding = new Binding($"[{i}]") { Converter = emptyConverter },
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                MinWidth = 95
            };
            if (isNumeric)
            {
                column.HeaderStyle = (Style)FindResource("RightAlignedHeaderStyle");
                column.ElementStyle = (Style)FindResource("RightAlignedCellStyle");
            }
            ReportGrid.Columns.Add(column);
        }
        ReportGrid.ItemsSource = report.Rows;
        ReportTitleSummary.Text = report.Title;
        RowCountSummary.Text = $"Rows: {report.Rows.Count:N0}";
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentReport is null) return;
        ReportPdfExporter.ExportWithDialog(Window.GetWindow(this)!, _currentReport, _currentBranchLabel, _currentDateRangeLabel);
    }

    private string FormatDateRangeLabel(bool usesDateRange, bool usesExpiryWindow)
    {
        if (usesExpiryWindow)
        {
            var days = (int)(ExpiryWindowComboBox.SelectedItem ?? 30);
            return $"Next {days} days (until {DateTime.Today.AddDays(days):yyyy-MM-dd})";
        }

        if (!usesDateRange)
        {
            return "All dates";
        }

        var start = StartDatePicker.SelectedDate?.Date;
        var end = EndDatePicker.SelectedDate?.Date;
        return (start, end) switch
        {
            (not null, not null) => $"{start.Value:yyyy-MM-dd} to {end.Value:yyyy-MM-dd}",
            (not null, null) => $"From {start.Value:yyyy-MM-dd}",
            (null, not null) => $"Up to {end.Value:yyyy-MM-dd}",
            _ => "All dates"
        };
    }
}
