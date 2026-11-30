using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using ScottPlot.WinForms;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Controls;

public sealed class DashboardControl : UserControl
{
    private readonly DashboardService dashboardService = new();
    private readonly ComboBox branchComboBox = new();
    private readonly Button refreshButton = new();
    private readonly FlowLayoutPanel cardsPanel = new();
    private readonly DataGridView expiringGrid = new();
    private readonly DataGridView abnormalFuelGrid = new();
    private readonly FormsPlot statusChart = new();
    private readonly Dictionary<string, StatCard> kpiValues = new();
    private bool loading;

    public DashboardControl()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;
        InitializeControls();
        Load += DashboardControl_Load;
    }

    private void InitializeControls()
    {
        var filterPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 48,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 0, 0, AppTheme.SpacingSM)
        };
        var branchLabel = new Label
        {
            Text = "Branch:",
            AutoSize = true,
            Font = AppTheme.BodyBoldFont,
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(0, 10)
        };
        branchComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        branchComboBox.Width = 220;
        branchComboBox.Location = new Point(62, 5);
        branchComboBox.SelectedIndexChanged += async (_, _) =>
        {
            if (!loading)
            {
                await RefreshAsync();
            }
        };
        refreshButton.Text = $"{Icons.Refresh} Refresh";
        refreshButton.Width = 105;
        refreshButton.Height = 32;
        refreshButton.Location = new Point(294, 4);
        refreshButton.Click += async (_, _) => await RefreshAsync();
        filterPanel.Controls.AddRange([branchLabel, branchComboBox, refreshButton]);

        cardsPanel.Dock = DockStyle.Top;
        cardsPanel.Height = 224;
        cardsPanel.AutoScroll = true;
        cardsPanel.WrapContents = true;
        cardsPanel.BackColor = Color.Transparent;
        cardsPanel.Padding = new Padding(0, AppTheme.SpacingXS, 0, AppTheme.SpacingSM);
        AddKpiCard("Total Vehicles", "TotalVehicles", Icons.Vehicles, AppTheme.NavyMedium);
        AddKpiCard("Available", "AvailableVehicles", Icons.Check, AppTheme.SuccessText);
        AddKpiCard("On Trip", "VehiclesOnTrip", Icons.Trips, AppTheme.AmberAccent);
        AddKpiCard("In Maintenance", "VehiclesInMaintenance", Icons.Maintenance, AppTheme.WarningText);
        AddKpiCard("Active Drivers", "ActiveDrivers", Icons.Drivers, AppTheme.SuccessText);
        AddKpiCard("Drivers On Leave", "DriversOnLeave", Icons.Calendar, AppTheme.TextSecondary);
        AddKpiCard("Vehicles Without Driver", "VehiclesWithoutCurrentDriver", Icons.Warning, AppTheme.WarningText);
        AddKpiCard("Drivers Without Vehicle", "DriversWithoutCurrentVehicle", Icons.Users, AppTheme.WarningText);
        AddKpiCard("Trips Today", "TripsToday", Icons.Dispatch, AppTheme.InfoText);
        AddKpiCard("Trips In Transit", "TripsInTransit", Icons.Truck, AppTheme.AmberAccent);
        AddKpiCard("Abnormal Fuel Flags", "AbnormalFuelFlags", Icons.Fuel, AppTheme.ErrorText);
        AddKpiCard("Maintenance Due", "MaintenanceDue", Icons.Maintenance, AppTheme.ErrorText);
        AddKpiCard("Registrations Expiring", "RegistrationsExpiring", Icons.Info, AppTheme.WarningText);
        AddKpiCard("Licenses Expiring", "LicensesExpiring", Icons.Assignments, AppTheme.WarningText);

        ConfigureGrid(expiringGrid);
        ConfigureGrid(abnormalFuelGrid);

        var listsPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        listsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        listsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        listsPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var expiringCard = RoundedCard.CreateSection("Expiring soon", expiringGrid);
        expiringCard.Margin = new Padding(0, 0, AppTheme.SpacingSM, 0);
        var abnormalCard = RoundedCard.CreateSection("Recent abnormal fuel logs", abnormalFuelGrid);
        abnormalCard.Margin = new Padding(AppTheme.SpacingSM, 0, AppTheme.SpacingSM, 0);

        listsPanel.Controls.Add(expiringCard, 0, 0);
        listsPanel.Controls.Add(abnormalCard, 1, 0);

        statusChart.Dock = DockStyle.Fill;
        statusChart.BackColor = Color.White;
        var chartCard = RoundedCard.CreateSection("Vehicles by status", statusChart);
        chartCard.Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0);

        var bottomPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Padding = new Padding(0, AppTheme.SpacingSM, 0, 0)
        };
        bottomPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        bottomPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        bottomPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        bottomPanel.Controls.Add(listsPanel, 0, 0);
        bottomPanel.Controls.Add(chartCard, 1, 0);

        Controls.Add(bottomPanel);
        Controls.Add(cardsPanel);
        Controls.Add(filterPanel);
    }

    private void AddKpiCard(string title, string key, string iconGlyph, Color accentColor)
    {
        var card = new StatCard
        {
            Title = title,
            Value = "-",
            IconGlyph = iconGlyph,
            AccentColor = accentColor,
            Size = new Size(176, 94)
        };
        cardsPanel.Controls.Add(card);
        kpiValues[key] = card;
    }

    private static void ConfigureGrid(DataGridView grid)
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.AutoGenerateColumns = true;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.RowHeadersVisible = false;
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
    }

    private async void DashboardControl_Load(object? sender, EventArgs e)
    {
        try
        {
            loading = true;
            var options = await BranchFilterService.GetOptionsAsync(Module.Dashboard);
            branchComboBox.DataSource = options.ToList();
            branchComboBox.DisplayMember = nameof(BranchFilterOption.DisplayName);
            branchComboBox.ValueMember = nameof(BranchFilterOption.BranchId);
        }
        catch (Exception ex)
        {
            Ui.Error("Dashboard filters could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Dashboard Error");
        }
        finally
        {
            loading = false;
        }

        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (IsDisposed || !IsHandleCreated || branchComboBox.SelectedItem is not BranchFilterOption option)
        {
            return;
        }

        refreshButton.Enabled = false;
        try
        {
            var snapshot = await dashboardService.GetSnapshotAsync(option.BranchId);
            UpdateKpis(snapshot.Kpis);
            expiringGrid.DataSource = snapshot.ExpiringItems.Select(item => new
            {
                Type = item.RecordType,
                Name = item.Name,
                item.Branch,
                Expiry = item.ExpiryDate.ToString("yyyy-MM-dd")
            }).ToList();
            abnormalFuelGrid.DataSource = snapshot.RecentAbnormalFuelLogs.Select(log => new
            {
                Date = log.FuelDate.ToString("yyyy-MM-dd HH:mm"),
                log.PlateNo,
                log.Branch,
                Liters = log.Liters.ToString("0.##"),
                Cost = log.TotalCost.ToString("0.##"),
                log.Odometer
            }).ToList();
            UpdateChart(snapshot.VehicleStatuses);
        }
        catch (Exception ex)
        {
            Ui.Error("Dashboard data could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Dashboard Error");
        }
        finally
        {
            refreshButton.Enabled = true;
        }
    }

    private void UpdateKpis(DashboardKpis kpis)
    {
        kpiValues[nameof(kpis.TotalVehicles)].Value = kpis.TotalVehicles.ToString();
        kpiValues[nameof(kpis.AvailableVehicles)].Value = kpis.AvailableVehicles.ToString();
        kpiValues[nameof(kpis.VehiclesOnTrip)].Value = kpis.VehiclesOnTrip.ToString();
        kpiValues[nameof(kpis.VehiclesInMaintenance)].Value = kpis.VehiclesInMaintenance.ToString();
        kpiValues[nameof(kpis.ActiveDrivers)].Value = kpis.ActiveDrivers.ToString();
        kpiValues[nameof(kpis.DriversOnLeave)].Value = kpis.DriversOnLeave.ToString();
        kpiValues[nameof(kpis.VehiclesWithoutCurrentDriver)].Value = kpis.VehiclesWithoutCurrentDriver.ToString();
        kpiValues[nameof(kpis.DriversWithoutCurrentVehicle)].Value = kpis.DriversWithoutCurrentVehicle.ToString();
        kpiValues[nameof(kpis.TripsToday)].Value = kpis.TripsToday.ToString();
        kpiValues[nameof(kpis.TripsInTransit)].Value = kpis.TripsInTransit.ToString();
        kpiValues[nameof(kpis.AbnormalFuelFlags)].Value = kpis.AbnormalFuelFlags.ToString();
        kpiValues[nameof(kpis.MaintenanceDue)].Value = kpis.MaintenanceDue.ToString();
        kpiValues[nameof(kpis.RegistrationsExpiring)].Value = kpis.RegistrationsExpiring.ToString();
        kpiValues[nameof(kpis.LicensesExpiring)].Value = kpis.LicensesExpiring.ToString();
    }

    private void UpdateChart(IReadOnlyList<VehicleStatusCount> statuses)
    {
        statusChart.Plot.Clear();
        var bars = statuses
            .Select((status, index) => new ScottPlot.Bar
            {
                Position = index,
                Value = status.Count,
                FillColor = ScottPlot.Color.FromHex("#14507A")
            })
            .ToArray();
        statusChart.Plot.Add.Bars(bars);
        statusChart.Plot.Axes.Bottom.SetTicks(
            statuses.Select((_, index) => (double)index).ToArray(),
            statuses.Select(status => status.Status).ToArray());
        statusChart.Plot.Axes.Margins(bottom: 0, top: 0.1);
        statusChart.Refresh();
    }
}
