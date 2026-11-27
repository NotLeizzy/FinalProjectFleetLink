using System.Text;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;

namespace FinalProjectFleetLink.Controls;

public sealed class ReportsControl : UserControl
{
    private sealed record ReportOption(ReportType Type, string DisplayName);

    private readonly ReportsService reportsService = new();
    private readonly ComboBox reportComboBox = new();
    private readonly ComboBox branchComboBox = new();
    private readonly DateTimePicker startDatePicker = new();
    private readonly DateTimePicker endDatePicker = new();
    private readonly ComboBox expiryWindowComboBox = new();
    private readonly ComboBox vehicleComboBox = new();
    private readonly ComboBox maintenanceTypeComboBox = new();
    private readonly ComboBox maintenanceStatusComboBox = new();
    private readonly Label startDateLabel = new();
    private readonly Label endDateLabel = new();
    private readonly Label daysLabel = new();
    private readonly Label vehicleLabel = new();
    private readonly Label typeLabel = new();
    private readonly Label statusLabel = new();
    private readonly Button runButton = new();
    private readonly Button exportButton = new();
    private readonly DataGridView reportGrid = new();
    private ReportResult? currentReport;
    private bool loading;

    public ReportsControl()
    {
        Dock = DockStyle.Fill;
        BackColor = UiStyles.ContentBackground;
        InitializeControls();
        Load += ReportsControl_Load;
    }

    private void InitializeControls()
    {
        var titleLabel = new Label
        {
            Text = "Reports",
            Dock = DockStyle.Top,
            Height = 36,
            Font = new Font(UiStyles.DefaultFont, FontStyle.Bold),
            ForeColor = UiStyles.Text
        };
        var filterPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 122
        };
        var reportLabel = CreateFilterLabel("Report", 0);
        reportComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        reportComboBox.Width = 230;
        reportComboBox.Location = new Point(55, 0);
        reportComboBox.SelectedIndexChanged += (_, _) => UpdateDateFilterState();

        var branchLabel = CreateFilterLabel("Branch", 295);
        branchComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        branchComboBox.Width = 170;
        branchComboBox.Location = new Point(345, 0);
        branchComboBox.SelectedIndexChanged += async (_, _) => { if (!loading) await LoadVehicleOptionsAsync(); };
        if (!Session.IsHeadOffice)
        {
            branchLabel.Visible = false;
            branchComboBox.Visible = false;
        }

        startDateLabel.Text = "From";
        startDateLabel.AutoSize = true;
        startDateLabel.Location = new Point(525, 5);
        startDatePicker.Format = DateTimePickerFormat.Short;
        startDatePicker.Width = 105;
        startDatePicker.Location = new Point(560, 0);
        startDatePicker.Value = DateTime.Today.AddDays(-30);

        endDateLabel.Text = "To";
        endDateLabel.AutoSize = true;
        endDateLabel.Location = new Point(675, 5);
        endDatePicker.Format = DateTimePickerFormat.Short;
        endDatePicker.Width = 105;
        endDatePicker.Location = new Point(700, 0);
        endDatePicker.Value = DateTime.Today;

        daysLabel.Text = "Days";
        daysLabel.AutoSize = true;
        daysLabel.Location = new Point(815, 5);
        expiryWindowComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        expiryWindowComboBox.Width = 75;
        expiryWindowComboBox.Location = new Point(850, 0);
        expiryWindowComboBox.DataSource = new[] { 30, 60, 90 };

        vehicleLabel.Text = "Vehicle";
        vehicleLabel.AutoSize = true;
        vehicleLabel.Location = new Point(0, 44);
        vehicleComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        vehicleComboBox.Width = 160;
        vehicleComboBox.Location = new Point(55, 40);

        typeLabel.Text = "Type";
        typeLabel.AutoSize = true;
        typeLabel.Location = new Point(230, 44);
        maintenanceTypeComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        maintenanceTypeComboBox.Width = 140;
        maintenanceTypeComboBox.Location = new Point(270, 40);

        statusLabel.Text = "Status";
        statusLabel.AutoSize = true;
        statusLabel.Location = new Point(425, 44);
        maintenanceStatusComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        maintenanceStatusComboBox.Width = 140;
        maintenanceStatusComboBox.Location = new Point(470, 40);

        runButton.Text = "Run report";
        runButton.Width = 105;
        runButton.Height = 30;
        runButton.Location = new Point(0, 80);
        runButton.BackColor = UiStyles.SidebarActive;
        runButton.ForeColor = Color.White;
        runButton.FlatStyle = FlatStyle.Flat;
        runButton.FlatAppearance.BorderSize = 0;
        runButton.Click += async (_, _) => await RunReportAsync();

        exportButton.Text = "Export to CSV";
        exportButton.Width = 120;
        exportButton.Height = 30;
        exportButton.Location = new Point(115, 80);
        exportButton.FlatStyle = FlatStyle.Flat;
        exportButton.Enabled = false;
        exportButton.Click += ExportButton_Click;

        filterPanel.Controls.AddRange([
            reportLabel, reportComboBox, branchLabel, branchComboBox,
            startDateLabel, startDatePicker, endDateLabel, endDatePicker,
            daysLabel, expiryWindowComboBox,
            vehicleLabel, vehicleComboBox,
            typeLabel, maintenanceTypeComboBox,
            statusLabel, maintenanceStatusComboBox,
            runButton, exportButton
        ]);

        ConfigureGrid();
        Controls.Add(reportGrid);
        Controls.Add(filterPanel);
        Controls.Add(titleLabel);
    }

    private static Label CreateFilterLabel(string text, int left) => new()
    {
        Text = text,
        AutoSize = true,
        Location = new Point(left, 5)
    };

    private void ConfigureGrid()
    {
        reportGrid.Dock = DockStyle.Fill;
        reportGrid.ReadOnly = true;
        reportGrid.AllowUserToAddRows = false;
        reportGrid.AllowUserToDeleteRows = false;
        reportGrid.AllowUserToResizeRows = false;
        reportGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        reportGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        reportGrid.MultiSelect = false;
        reportGrid.RowHeadersVisible = false;
        reportGrid.BackgroundColor = Color.White;
        reportGrid.BorderStyle = BorderStyle.None;
    }

    private async void ReportsControl_Load(object? sender, EventArgs e)
    {
        try
        {
            loading = true;
            reportComboBox.DataSource = BuildReportOptions();
            reportComboBox.DisplayMember = nameof(ReportOption.DisplayName);
            reportComboBox.ValueMember = nameof(ReportOption.Type);

            var branches = await BranchFilterService.GetOptionsAsync(Module.Reports);
            branchComboBox.DataSource = branches.ToList();
            branchComboBox.DisplayMember = nameof(BranchFilterOption.DisplayName);
            branchComboBox.ValueMember = nameof(BranchFilterOption.BranchId);
            await LoadVehicleOptionsAsync();
            maintenanceTypeComboBox.DataSource = Enum.GetValues<MaintenanceType>().Select(item => new EnumFilterOption<MaintenanceType>(item, EnumDisplay.ToDisplayName(item))).Prepend(new EnumFilterOption<MaintenanceType>(null, "All types")).ToList();
            maintenanceTypeComboBox.DisplayMember = nameof(EnumFilterOption<MaintenanceType>.DisplayName);
            maintenanceStatusComboBox.DataSource = Enum.GetValues<MaintenanceStatus>().Select(item => new EnumFilterOption<MaintenanceStatus>(item, EnumDisplay.ToDisplayName(item))).Prepend(new EnumFilterOption<MaintenanceStatus>(null, "All statuses")).ToList();
            maintenanceStatusComboBox.DisplayMember = nameof(EnumFilterOption<MaintenanceStatus>.DisplayName);
            UpdateDateFilterState();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Report filters could not be loaded.\n" + ex.Message,
                "Reports Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            loading = false;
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
        var branchId = branchComboBox.SelectedItem is BranchFilterOption branch ? branch.BranchId : (Session.IsHeadOffice ? null : Session.CurrentUser?.BranchId);
        var vehicles = await reportsService.GetVehicleOptionsAsync(branchId);
        vehicleComboBox.DataSource = vehicles
            .Select(item => new VehicleOptionFilter(item.VehicleId, item.PlateNo))
            .Prepend(new VehicleOptionFilter(null, "All vehicles"))
            .ToList();
        vehicleComboBox.DisplayMember = nameof(VehicleOptionFilter.DisplayName);
        vehicleComboBox.ValueMember = nameof(VehicleOptionFilter.VehicleId);
    }

    private void UpdateDateFilterState()
    {
        if (reportComboBox.SelectedItem is not ReportOption option)
        {
            return;
        }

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
        startDateLabel.Enabled = dateFilterEnabled;
        endDateLabel.Enabled = dateFilterEnabled;
        startDatePicker.Enabled = dateFilterEnabled;
        endDatePicker.Enabled = dateFilterEnabled;
        daysLabel.Enabled = expiryFilterEnabled;
        expiryWindowComboBox.Enabled = expiryFilterEnabled;
        vehicleLabel.Enabled = vehicleFilterEnabled;
        vehicleComboBox.Enabled = vehicleFilterEnabled;
        typeLabel.Enabled = maintenanceFilterEnabled;
        statusLabel.Enabled = maintenanceFilterEnabled;
        maintenanceTypeComboBox.Enabled = maintenanceFilterEnabled;
        maintenanceStatusComboBox.Enabled = maintenanceFilterEnabled;
        if (expiryFilterEnabled)
        {
            endDatePicker.Value = DateTime.Today.AddDays(30);
        }
    }

    private async Task RunReportAsync()
    {
        if (loading || reportComboBox.SelectedItem is not ReportOption report
            || branchComboBox.SelectedItem is not BranchFilterOption branch)
        {
            return;
        }

        runButton.Enabled = false;
        try
        {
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
            currentReport = await reportsService.GetReportAsync(
                report.Type,
                branch.BranchId,
                usesDateRange ? startDatePicker.Value.Date : null,
                usesExpiryWindow
                    ? DateTime.Today.AddDays((int)(expiryWindowComboBox.SelectedItem ?? 30))
                    : usesDateRange ? endDatePicker.Value.Date : null,
                usesVehicle && vehicleComboBox.SelectedItem is VehicleOptionFilter vehicle ? vehicle.VehicleId : null,
                report.Type == ReportType.MaintenanceHistory && maintenanceTypeComboBox.SelectedItem is EnumFilterOption<MaintenanceType> type ? type.Value : null,
                report.Type == ReportType.MaintenanceHistory && maintenanceStatusComboBox.SelectedItem is EnumFilterOption<MaintenanceStatus> status ? status.Value : null);
            BindReport(currentReport);
            exportButton.Enabled = true;
        }
        catch (Exception ex)
        {
            currentReport = null;
            exportButton.Enabled = false;
            MessageBox.Show(
                "The report could not be loaded.\n" + ex.Message,
                "Report Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            runButton.Enabled = true;
        }
    }

    private sealed record VehicleOptionFilter(int? VehicleId, string DisplayName);
    private sealed record EnumFilterOption<T>(T? Value, string DisplayName) where T : struct, Enum;

    private void BindReport(ReportResult report)
    {
        reportGrid.Columns.Clear();
        foreach (var column in report.Columns)
        {
            reportGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = column,
                Name = column,
                FillWeight = Math.Max(50, column.Length * 8)
            });
        }

        foreach (var row in report.Rows)
        {
            reportGrid.Rows.Add(row.ToArray());
        }
    }

    private void ExportButton_Click(object? sender, EventArgs e)
    {
        if (currentReport is null)
        {
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            DefaultExt = "csv",
            AddExtension = true,
            FileName = currentReport.Title.Replace(' ', '_') + ".csv"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
            using var writer = new StreamWriter(dialog.FileName, false, utf8WithBom);
            writer.WriteLine(string.Join(",", currentReport.Columns.Select(EscapeCsvValue)));
            foreach (var row in currentReport.Rows)
            {
                writer.WriteLine(string.Join(",", row.Select(EscapeCsvValue)));
            }

            MessageBox.Show(
                "The report was exported successfully.",
                "Export Complete",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "The report could not be exported.\n" + ex.Message,
                "Export Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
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
