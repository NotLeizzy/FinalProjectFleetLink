using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;
using Microsoft.Win32;

namespace FleetLink.Wpf.Pages;

public partial class ReportsPage : UserControl
{
    private sealed record ReportOption(ReportType Type, string DisplayName);
    private sealed record VehicleOptionFilter(int? VehicleId, string DisplayName);
    private sealed record EnumFilterOption<T>(T? Value, string DisplayName) where T : struct, Enum;

    private readonly ReportsService _reportsService = new();
    private readonly ReportType? _initialReport;
    private ReportResult? _currentReport;
    private bool _loading;

    public event Action<string>? ActionChanged;

    public ReportsPage(ReportType? initialReport = null)
    {
        _initialReport = initialReport;
        InitializeComponent();
        Header.Title = "Reports";
        Header.Subtitle = "Generate and export operational, maintenance, and fleet reports.";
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
    }

    private static List<ReportOption> BuildReportOptions()
    {
        var role = Session.CurrentUser?.Role;
        var options = new List<ReportOption>();
        if (role != Role.FuelFinanceClerk)
        {
            options.AddRange(
            [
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
                new(ReportType.ExpiringDocuments, "Expiring documents")
            ]);
        }

        if (role is Role.FuelFinanceClerk or Role.FleetManager)
        {
            options.Add(new(ReportType.FuelUsage, "Fuel log list"));
            options.Add(new(ReportType.FuelConsumptionSummary, "Fuel cost summary per vehicle"));
            if (Session.IsHeadOffice)
            {
                options.Add(new(ReportType.MonthlyFuelCostPerBranch, "Monthly fuel cost per branch"));
            }
            options.Add(new(ReportType.AbnormalFuelReport, "Abnormal fuel report"));
            options.Add(new(ReportType.FuelCostPerTrip, "Fuel cost per trip"));
        }

        return options;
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

    private void ReportComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateFilterState();
    }

    private async void BranchComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        await ServiceCallHelper.RunAsync(Window.GetWindow(this)!, LoadVehicleOptionsAsync, Busy, "Reports Error");
    }

    private async void RunButton_Click(object sender, RoutedEventArgs e)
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
        Busy.IsBusy = true;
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
            Busy.IsBusy = false;
        }
    }

    private void BindReport(ReportResult report)
    {
        ReportGrid.Columns.Clear();
        for (var i = 0; i < report.Columns.Count; i++)
        {
            ReportGrid.Columns.Add(new DataGridTextColumn
            {
                Header = report.Columns[i],
                Binding = new Binding($"[{i}]"),
                Width = new DataGridLength(1, DataGridLengthUnitType.Star)
            });
        }
        ReportGrid.ItemsSource = report.Rows;
        ReportTitleSummary.Text = report.Title;
        RowCountSummary.Text = $"Rows: {report.Rows.Count:N0}";
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentReport is null) return;
        var owner = Window.GetWindow(this)!;

        var dialog = new SaveFileDialog
        {
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            DefaultExt = "csv",
            AddExtension = true,
            FileName = _currentReport.Title.Replace(' ', '_') + ".csv"
        };
        if (dialog.ShowDialog(owner) != true) return;

        try
        {
            var utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
            using var writer = new StreamWriter(dialog.FileName, false, utf8WithBom);
            writer.WriteLine(string.Join(",", _currentReport.Columns.Select(EscapeCsvValue)));
            foreach (var row in _currentReport.Rows)
            {
                writer.WriteLine(string.Join(",", row.Select(EscapeCsvValue)));
            }

            ToastService.Success("Report exported.");
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Report Export");
            ToastService.Error("The report could not be exported: " + ExceptionHelper.ToFriendlyMessage(ex));
        }
    }

    private static string EscapeCsvValue(string value)
    {
        if (value.Contains('"') || value.Contains(',') || value.Contains('\r') || value.Contains('\n'))
        {
            return '"' + value.Replace("\"", "\"\"") + '"';
        }
        return value;
    }
}
