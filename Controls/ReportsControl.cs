using System.Text;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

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
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;
        InitializeControls();
        Load += ReportsControl_Load;
    }

    private void InitializeControls()
    {
        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 62,
            BackColor = Color.Transparent
        };
        var titleLabel = new Label
        {
            Text = "Reports",
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        var subtitleLabel = new Label
        {
            Text = "Generate and export operational, maintenance, and fleet reports.",
            Dock = DockStyle.Top,
            Height = 22,
            Font = AppTheme.BodySmall,
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent
        };
        headerPanel.Controls.Add(subtitleLabel);
        headerPanel.Controls.Add(titleLabel);

        var filterCard = new RoundedCard
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingLG, AppTheme.SpacingMD, AppTheme.SpacingLG, AppTheme.SpacingMD)
        };

        var filterFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };

        var reportLabel = CreateFilterLabel("Report");
        reportComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        reportComboBox.Width = 230;
        reportComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        reportComboBox.SelectedIndexChanged += (_, _) => UpdateDateFilterState();

        var branchLabel = CreateFilterLabel("Branch");
        branchComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        branchComboBox.Width = 170;
        branchComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        branchComboBox.SelectedIndexChanged += async (_, _) => { if (!loading) await LoadVehicleOptionsAsync(); };
        if (!Session.IsHeadOffice)
        {
            branchLabel.Visible = false;
            branchComboBox.Visible = false;
        }

        startDateLabel.Text = "From";
        startDateLabel.AutoSize = true;
        startDateLabel.ForeColor = AppTheme.TextSecondary;
        startDateLabel.BackColor = Color.Transparent;
        startDateLabel.Margin = new Padding(0, 8, 4, 6);
        startDatePicker.Format = DateTimePickerFormat.Short;
        startDatePicker.Width = 110;
        startDatePicker.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        startDatePicker.Value = DateTime.Today.AddDays(-30);

        endDateLabel.Text = "To";
        endDateLabel.AutoSize = true;
        endDateLabel.ForeColor = AppTheme.TextSecondary;
        endDateLabel.BackColor = Color.Transparent;
        endDateLabel.Margin = new Padding(0, 8, 4, 6);
        endDatePicker.Format = DateTimePickerFormat.Short;
        endDatePicker.Width = 110;
        endDatePicker.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        endDatePicker.Value = DateTime.Today;

        daysLabel.Text = "Days";
        daysLabel.AutoSize = true;
        daysLabel.ForeColor = AppTheme.TextSecondary;
        daysLabel.BackColor = Color.Transparent;
        daysLabel.Margin = new Padding(0, 8, 4, 6);
        expiryWindowComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        expiryWindowComboBox.Width = 75;
        expiryWindowComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        expiryWindowComboBox.DataSource = new[] { 30, 60, 90 };

        vehicleLabel.Text = "Vehicle";
        vehicleLabel.AutoSize = true;
        vehicleLabel.ForeColor = AppTheme.TextSecondary;
        vehicleLabel.BackColor = Color.Transparent;
        vehicleLabel.Margin = new Padding(0, 8, 4, 6);
        vehicleComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        vehicleComboBox.Width = 160;
        vehicleComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);

        typeLabel.Text = "Type";
        typeLabel.AutoSize = true;
        typeLabel.ForeColor = AppTheme.TextSecondary;
        typeLabel.BackColor = Color.Transparent;
        typeLabel.Margin = new Padding(0, 8, 4, 6);
        maintenanceTypeComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        maintenanceTypeComboBox.Width = 140;
        maintenanceTypeComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);

        statusLabel.Text = "Status";
        statusLabel.AutoSize = true;
        statusLabel.ForeColor = AppTheme.TextSecondary;
        statusLabel.BackColor = Color.Transparent;
        statusLabel.Margin = new Padding(0, 8, 4, 6);
        maintenanceStatusComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        maintenanceStatusComboBox.Width = 140;
        maintenanceStatusComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);

        runButton.Text = $"{Icons.Reports} Run report";
        runButton.Tag = "primary";
        runButton.Width = 120;
        runButton.Height = 32;
        runButton.Margin = new Padding(0, 2, AppTheme.SpacingSM, 2);
        runButton.Click += async (_, _) => await RunReportAsync();

        exportButton.Text = $"{Icons.Save} Export to CSV";
        exportButton.Width = 135;
        exportButton.Height = 32;
        exportButton.Margin = new Padding(0, 2, 0, 2);
        exportButton.Enabled = false;
        exportButton.Click += ExportButton_Click;

        filterFlow.Controls.AddRange([
            reportLabel, reportComboBox, branchLabel, branchComboBox,
            startDateLabel, startDatePicker, endDateLabel, endDatePicker,
            daysLabel, expiryWindowComboBox,
            vehicleLabel, vehicleComboBox,
            typeLabel, maintenanceTypeComboBox,
            statusLabel, maintenanceStatusComboBox,
            runButton, exportButton
        ]);
        filterCard.Controls.Add(filterFlow);

        var spacer = new Panel { Dock = DockStyle.Top, Height = AppTheme.SpacingMD, BackColor = Color.Transparent };

        ConfigureGrid();
        var gridCard = new RoundedCard
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingLG)
        };
        gridCard.Controls.Add(reportGrid);

        Controls.Add(gridCard);
        Controls.Add(spacer);
        Controls.Add(filterCard);
        Controls.Add(headerPanel);
    }

    private static Label CreateFilterLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = AppTheme.TextSecondary,
        BackColor = Color.Transparent,
        Margin = new Padding(0, 8, 4, 6)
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
            Ui.Error("Report filters could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Reports Error");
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
            Ui.Error("The report could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Report Error");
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

            Ui.Info("The report was exported successfully.", "Export Complete");
        }
        catch (Exception ex)
        {
            Ui.Error("The report could not be exported.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Export Error");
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
