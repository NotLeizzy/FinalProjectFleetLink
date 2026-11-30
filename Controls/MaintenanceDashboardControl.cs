using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using ScottPlot.WinForms;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Controls;

public sealed class MaintenanceDashboardControl : UserControl
{
    private readonly MaintenanceDashboardService service = new();
    private readonly ComboBox branchComboBox = new();
    private readonly Button refreshButton = new();
    private readonly FlowLayoutPanel cardsPanel = new();
    private readonly DataGridView serviceGrid = new();
    private readonly DataGridView workshopGrid = new();
    private readonly FormsPlot costChart = new();
    private readonly Dictionary<string, StatCard> values = new();
    private bool loading;

    public MaintenanceDashboardControl()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;
        InitializeControls();
        Load += async (_, _) => await LoadDashboardAsync();
    }

    private void InitializeControls()
    {
        var title = new Label
        {
            Text = "Maintenance Dashboard",
            Dock = DockStyle.Top,
            Height = 36,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        var filters = new Panel
        {
            Dock = DockStyle.Top,
            Height = 48,
            BackColor = Color.Transparent
        };
        filters.Controls.Add(new Label
        {
            Text = "Branch:",
            AutoSize = true,
            Font = AppTheme.BodyBoldFont,
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(0, 10)
        });
        branchComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        branchComboBox.Width = 220;
        branchComboBox.Location = new Point(62, 5);
        branchComboBox.SelectedIndexChanged += async (_, _) => { if (!loading) await LoadDashboardAsync(); };
        refreshButton.Text = $"{Icons.Refresh} Refresh";
        refreshButton.Width = 105;
        refreshButton.Height = 32;
        refreshButton.Location = new Point(294, 4);
        refreshButton.Click += async (_, _) => await LoadDashboardAsync();
        filters.Controls.AddRange([branchComboBox, refreshButton]);

        cardsPanel.Dock = DockStyle.Top;
        cardsPanel.Height = 114;
        cardsPanel.WrapContents = true;
        cardsPanel.AutoScroll = true;
        cardsPanel.BackColor = Color.Transparent;
        cardsPanel.Padding = new Padding(0, AppTheme.SpacingXS, 0, AppTheme.SpacingSM);
        AddCard("Overdue", nameof(MaintenanceDashboardKpis.Overdue), Icons.Warning, AppTheme.ErrorText);
        AddCard("Due within 7 days", nameof(MaintenanceDashboardKpis.DueWithinSevenDays), Icons.Calendar, AppTheme.WarningText);
        AddCard("Due within 500 km", nameof(MaintenanceDashboardKpis.DueWithinFiveHundredKm), Icons.Vehicles, AppTheme.AmberAccent);
        AddCard("In Progress", nameof(MaintenanceDashboardKpis.InProgress), Icons.Maintenance, AppTheme.InfoText);
        AddCard("Completed this month", nameof(MaintenanceDashboardKpis.CompletedThisMonth), Icons.Check, AppTheme.SuccessText);
        AddCard("Cost this month", nameof(MaintenanceDashboardKpis.CostThisMonth), Icons.Reports, AppTheme.NavyMedium);

        ConfigureGrid(serviceGrid);
        ConfigureGrid(workshopGrid);
        serviceGrid.AutoGenerateColumns = false;
        AddColumn(serviceGrid, "Plate", nameof(MaintenanceUrgencyRow.Plate));
        AddColumn(serviceGrid, "Type", nameof(MaintenanceUrgencyRow.Type));
        AddColumn(serviceGrid, "Due date", nameof(MaintenanceUrgencyRow.DueDate));
        AddColumn(serviceGrid, "Due odometer", nameof(MaintenanceUrgencyRow.DueOdometer));
        AddColumn(serviceGrid, "Current odometer", nameof(MaintenanceUrgencyRow.CurrentOdometer));
        AddColumn(serviceGrid, "Due state", nameof(MaintenanceUrgencyRow.DueState));
        AddColumn(serviceGrid, "Days overdue", nameof(MaintenanceUrgencyRow.DaysOverdue));
        AddColumn(serviceGrid, "Km overdue", nameof(MaintenanceUrgencyRow.KmOverdue));
        workshopGrid.AutoGenerateColumns = false;
        AddColumn(workshopGrid, "Plate", nameof(WorkshopRow.Plate));
        AddColumn(workshopGrid, "Type", nameof(WorkshopRow.Type));
        AddColumn(workshopGrid, "Start date", nameof(WorkshopRow.StartDate));
        serviceGrid.CellFormatting += (_, e) => { if (e.RowIndex >= 0 && serviceGrid.Rows[e.RowIndex].DataBoundItem is MaintenanceUrgencyRow row) e.CellStyle.BackColor = MaintenanceDueHelper.GetRowColor(row.DueState); };

        var lists = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Padding = new Padding(0, AppTheme.SpacingSM, 0, AppTheme.SpacingSM)
        };
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        lists.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var serviceCard = RoundedCard.CreateSection("Vehicles to service", serviceGrid);
        serviceCard.Margin = new Padding(0, 0, AppTheme.SpacingSM, 0);
        var workshopCard = RoundedCard.CreateSection("Currently in the workshop", workshopGrid);
        workshopCard.Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0);

        lists.Controls.Add(serviceCard, 0, 0);
        lists.Controls.Add(workshopCard, 1, 0);

        costChart.Dock = DockStyle.Fill;
        costChart.BackColor = Color.White;
        var chartCard = RoundedCard.CreateSection("Maintenance cost per month - last 6 months", costChart);
        chartCard.Dock = DockStyle.Bottom;
        chartCard.Height = 230;
        chartCard.Margin = new Padding(0, AppTheme.SpacingSM, 0, 0);

        Controls.Add(lists);
        Controls.Add(chartCard);
        Controls.Add(cardsPanel);
        Controls.Add(filters);
        Controls.Add(title);
    }

    private async Task LoadDashboardAsync()
    {
        try
        {
            loading = true;
            var options = await BranchFilterService.GetOptionsAsync(Module.Maintenance);
            branchComboBox.DataSource = options.ToList();
            branchComboBox.DisplayMember = nameof(BranchFilterOption.DisplayName);
            branchComboBox.ValueMember = nameof(BranchFilterOption.BranchId);
            loading = false;
            if (branchComboBox.SelectedItem is BranchFilterOption option)
            {
                refreshButton.Enabled = false;
                var snapshot = await service.GetSnapshotAsync(option.BranchId);
                UpdateCards(snapshot.Kpis);
                serviceGrid.DataSource = snapshot.VehiclesToService.Select(item => new MaintenanceUrgencyRow(item)).ToList();
                workshopGrid.DataSource = snapshot.CurrentlyInWorkshop.Select(item => new WorkshopRow(item)).ToList();
                UpdateChart(snapshot.MonthlyCosts);
            }
        }
        catch (Exception ex)
        {
            Ui.Error("Maintenance dashboard could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Maintenance Dashboard");
        }
        finally
        {
            loading = false;
            refreshButton.Enabled = true;
        }
    }

    private void UpdateCards(MaintenanceDashboardKpis kpis)
    {
        values[nameof(kpis.Overdue)].Value = kpis.Overdue.ToString();
        values[nameof(kpis.DueWithinSevenDays)].Value = kpis.DueWithinSevenDays.ToString();
        values[nameof(kpis.DueWithinFiveHundredKm)].Value = kpis.DueWithinFiveHundredKm.ToString();
        values[nameof(kpis.InProgress)].Value = kpis.InProgress.ToString();
        values[nameof(kpis.CompletedThisMonth)].Value = kpis.CompletedThisMonth.ToString();
        values[nameof(kpis.CostThisMonth)].Value = kpis.CostThisMonth.ToString("0.##");
    }

    private void UpdateChart(IReadOnlyList<MaintenanceCostMonth> months)
    {
        costChart.Plot.Clear();
        costChart.Plot.Add.Bars(months.Select((item, index) => new ScottPlot.Bar
        {
            Position = index,
            Value = (double)item.Cost,
            FillColor = ScottPlot.Color.FromHex("#F5A623")
        }).ToArray());
        costChart.Plot.Axes.Bottom.SetTicks(months.Select((_, index) => (double)index).ToArray(), months.Select(item => item.Month).ToArray());
        costChart.Plot.Axes.Margins(bottom: 0, top: 0.12);
        costChart.Refresh();
    }

    private void AddCard(string title, string key, string iconGlyph, Color accentColor)
    {
        var card = new StatCard
        {
            Title = title,
            Value = "-",
            IconGlyph = iconGlyph,
            AccentColor = accentColor,
            Size = new Size(184, 94)
        };
        cardsPanel.Controls.Add(card);
        values[key] = card;
    }

    private static void ConfigureGrid(DataGridView grid) { grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.RowHeadersVisible = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; grid.BackgroundColor = Color.White; grid.BorderStyle = BorderStyle.None; }
    private static void AddColumn(DataGridView grid, string header, string property) => grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = property });

    private sealed class MaintenanceUrgencyRow(MaintenanceUrgencyItem item)
    {
        public string Plate { get; } = item.PlateNo;
        public string Type { get; } = item.MaintenanceType.ToString();
        public string DueDate { get; } = item.ScheduledDate.ToString("yyyy-MM-dd");
        public string DueOdometer { get; } = item.DueOdometer?.ToString("N0") ?? "";
        public string CurrentOdometer { get; } = item.CurrentOdometer.ToString("N0");
        public MaintenanceDueState DueState { get; } = item.DueState;
        public int DaysOverdue { get; } = item.DaysOverdue;
        public int KmOverdue { get; } = item.KmOverdue;
    }

    private sealed class WorkshopRow(MaintenanceWorkshopItem item)
    {
        public string Plate { get; } = item.PlateNo;
        public string Type { get; } = item.MaintenanceType.ToString();
        public string StartDate { get; } = item.ScheduledDate.ToString("yyyy-MM-dd");
    }
}
