using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using ScottPlot.WinForms;

namespace FinalProjectFleetLink.Controls;

public sealed class FuelDashboardControl : UserControl
{
    private readonly FuelDashboardService service = new();
    private readonly ComboBox branchComboBox = new();
    private readonly Button refreshButton = new();
    private readonly FlowLayoutPanel cardsPanel = new();
    private readonly DataGridView recentGrid = new();
    private readonly DataGridView abnormalGrid = new();
    private readonly FormsPlot costChart = new();
    private readonly Dictionary<string, Label> values = new();
    private bool loading;

    public FuelDashboardControl()
    {
        Dock = DockStyle.Fill;
        BackColor = UiStyles.ContentBackground;
        InitializeControls();
        Load += async (_, _) => await LoadDashboardAsync();
    }

    private void InitializeControls()
    {
        var title = new Label
        {
            Text = "Fuel & Finance Dashboard",
            Dock = DockStyle.Top,
            Height = 36,
            Font = new Font(UiStyles.DefaultFont, FontStyle.Bold),
            ForeColor = UiStyles.Text
        };
        var filters = new Panel { Dock = DockStyle.Top, Height = 48 };
        var branchLabel = new Label { Text = "Branch:", AutoSize = true, Location = new Point(0, 9) };
        branchComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        branchComboBox.Width = 210;
        branchComboBox.Location = new Point(58, 4);
        branchComboBox.SelectedIndexChanged += async (_, _) => { if (!loading) await RefreshAsync(); };
        refreshButton.Text = "Refresh";
        refreshButton.Width = 95;
        refreshButton.Height = 30;
        refreshButton.Location = Session.IsHeadOffice ? new Point(280, 3) : new Point(0, 3);
        refreshButton.Click += async (_, _) => await RefreshAsync();
        if (!Session.IsHeadOffice)
        {
            branchLabel.Visible = false;
            branchComboBox.Visible = false;
        }
        filters.Controls.AddRange([branchLabel, branchComboBox, refreshButton]);

        cardsPanel.Dock = DockStyle.Top;
        cardsPanel.Height = 92;
        cardsPanel.WrapContents = false;
        cardsPanel.AutoScroll = true;
        AddCard("Fuel entries today", nameof(FuelDashboardKpis.FuelEntriesToday));
        AddCard("Liters this month", nameof(FuelDashboardKpis.LitersThisMonth));
        AddCard("Fuel cost this month", nameof(FuelDashboardKpis.FuelCostThisMonth));
        AddCard("Avg km/L this month", nameof(FuelDashboardKpis.AverageKmPerLiterThisMonth));
        AddCard("Abnormal (30 days)", nameof(FuelDashboardKpis.AbnormalLogsLast30Days));
        AddCard("No log (14 days)", nameof(FuelDashboardKpis.VehiclesWithoutRecentFuel));

        ConfigureGrid(recentGrid);
        ConfigureGrid(abnormalGrid);
        recentGrid.AutoGenerateColumns = false;
        AddColumn(recentGrid, "Date", nameof(RecentDisplayRow.Date));
        AddColumn(recentGrid, "Vehicle", nameof(RecentDisplayRow.Vehicle));
        AddColumn(recentGrid, "Trip", nameof(RecentDisplayRow.Trip));
        AddColumn(recentGrid, "Liters", nameof(RecentDisplayRow.Liters));
        AddColumn(recentGrid, "Total Cost", nameof(RecentDisplayRow.TotalCost));
        AddColumn(recentGrid, "Km/L", nameof(RecentDisplayRow.KmPerLiter));
        AddColumn(recentGrid, "Abnormal", nameof(RecentDisplayRow.Abnormal));
        AddColumn(recentGrid, "Branch", nameof(RecentDisplayRow.Branch));
        recentGrid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex >= 0 && recentGrid.Rows[e.RowIndex].DataBoundItem is RecentDisplayRow row && row.Abnormal == "Yes")
            {
                e.CellStyle.BackColor = Color.MistyRose;
            }
        };

        abnormalGrid.AutoGenerateColumns = false;
        AddColumn(abnormalGrid, "Date", nameof(AbnormalDisplayRow.Date));
        AddColumn(abnormalGrid, "Vehicle", nameof(AbnormalDisplayRow.Vehicle));
        AddColumn(abnormalGrid, "Actual Km/L", nameof(AbnormalDisplayRow.ActualKmPerLiter));
        AddColumn(abnormalGrid, "Expected Km/L", nameof(AbnormalDisplayRow.ExpectedKmPerLiter));
        AddColumn(abnormalGrid, "Diff %", nameof(AbnormalDisplayRow.PercentDifference));
        AddColumn(abnormalGrid, "Cost", nameof(AbnormalDisplayRow.TotalCost));
        AddColumn(abnormalGrid, "Branch", nameof(AbnormalDisplayRow.Branch));
        abnormalGrid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                e.CellStyle.BackColor = Color.MistyRose;
            }
        };

        var lists = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(0, 8, 0, 8)
        };
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        lists.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        lists.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        lists.Controls.Add(LabelFor("Recent fuel entries (last 10)"), 0, 0);
        lists.Controls.Add(LabelFor("Abnormal fuel logs (last 10)"), 1, 0);
        lists.Controls.Add(recentGrid, 0, 1);
        lists.Controls.Add(abnormalGrid, 1, 1);

        costChart.Dock = DockStyle.Bottom;
        costChart.Height = 200;
        costChart.BackColor = Color.White;

        Controls.Add(lists);
        Controls.Add(costChart);
        Controls.Add(cardsPanel);
        Controls.Add(filters);
        Controls.Add(title);
    }

    private async Task LoadDashboardAsync()
    {
        try
        {
            loading = true;
            var options = await BranchFilterService.GetOptionsAsync(Module.Dashboard);
            branchComboBox.DataSource = options.ToList();
            branchComboBox.DisplayMember = nameof(BranchFilterOption.DisplayName);
            branchComboBox.ValueMember = nameof(BranchFilterOption.BranchId);
            loading = false;
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            loading = false;
            MessageBox.Show("Fuel dashboard could not be loaded.\n" + ex.Message, "Fuel Dashboard", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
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
            var snapshot = await service.GetSnapshotAsync(option.BranchId);
            UpdateCards(snapshot.Kpis);
            recentGrid.DataSource = snapshot.RecentEntries.Select(item => new RecentDisplayRow(item)).ToList();
            abnormalGrid.DataSource = snapshot.AbnormalEntries.Select(item => new AbnormalDisplayRow(item)).ToList();
            UpdateChart(snapshot.MonthlyCosts);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Fuel dashboard could not be loaded.\n" + ex.Message, "Fuel Dashboard", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            refreshButton.Enabled = true;
        }
    }

    private void UpdateCards(FuelDashboardKpis kpis)
    {
        values[nameof(kpis.FuelEntriesToday)].Text = kpis.FuelEntriesToday.ToString("N0");
        values[nameof(kpis.LitersThisMonth)].Text = $"{kpis.LitersThisMonth:N2} L";
        values[nameof(kpis.FuelCostThisMonth)].Text = $"₱{kpis.FuelCostThisMonth:N2}";
        values[nameof(kpis.AverageKmPerLiterThisMonth)].Text = kpis.AverageKmPerLiterThisMonth?.ToString("0.##") ?? "-";
        values[nameof(kpis.AbnormalLogsLast30Days)].Text = kpis.AbnormalLogsLast30Days.ToString("N0");
        values[nameof(kpis.VehiclesWithoutRecentFuel)].Text = kpis.VehiclesWithoutRecentFuel.ToString("N0");
    }

    private void UpdateChart(IReadOnlyList<FuelCostMonth> months)
    {
        costChart.Plot.Clear();
        costChart.Plot.Add.Bars(months.Select((item, index) => new ScottPlot.Bar { Position = index, Value = (double)item.Cost }).ToArray());
        costChart.Plot.Axes.Bottom.SetTicks(months.Select((_, index) => (double)index).ToArray(), months.Select(item => item.Month).ToArray());
        costChart.Plot.Title("Fuel cost per month - last 6 months");
        costChart.Plot.YLabel("Cost (₱)");
        costChart.Plot.Axes.Margins(bottom: 0, top: 0.12);
        costChart.Refresh();
    }

    private void AddCard(string title, string key)
    {
        var card = new Panel { Width = 175, Height = 72, BackColor = Color.White, Margin = new Padding(0, 0, 8, 8), Padding = new Padding(10) };
        card.Controls.Add(new Label { Text = title, Width = 155, Height = 26, ForeColor = Color.DimGray });
        var value = new Label { Text = "-", Width = 155, Height = 30, Top = 30, Font = new Font(UiStyles.DefaultFont, FontStyle.Bold), ForeColor = UiStyles.Text };
        card.Controls.Add(value);
        cardsPanel.Controls.Add(card);
        values[key] = value;
    }

    private static void ConfigureGrid(DataGridView grid)
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
    }

    private static void AddColumn(DataGridView grid, string header, string property)
        => grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = property });

    private static Label LabelFor(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        Font = new Font(UiStyles.DefaultFont, FontStyle.Bold),
        ForeColor = UiStyles.Text,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private sealed class RecentDisplayRow(FuelDashboardRecentEntry item)
    {
        public string Date { get; } = item.FuelDate.ToString("yyyy-MM-dd HH:mm");
        public string Vehicle { get; } = item.PlateNo;
        public string Trip { get; } = item.TripId.HasValue ? $"Trip {item.TripId.Value}" : "-";
        public string Liters { get; } = item.Liters.ToString("0.##");
        public string TotalCost { get; } = $"₱{item.TotalCost:N2}";
        public string KmPerLiter { get; } = item.KmPerLiter?.ToString("0.##") ?? "-";
        public string Abnormal { get; } = item.IsAbnormal ? "Yes" : "No";
        public string Branch { get; } = item.BranchName;
    }

    private sealed class AbnormalDisplayRow(FuelDashboardAbnormalEntry item)
    {
        public string Date { get; } = item.FuelDate.ToString("yyyy-MM-dd HH:mm");
        public string Vehicle { get; } = item.PlateNo;
        public string ActualKmPerLiter { get; } = item.ActualKmPerLiter?.ToString("0.##") ?? "-";
        public string ExpectedKmPerLiter { get; } = item.ExpectedKmPerLiter.ToString("0.##");
        public string PercentDifference { get; } = item.PercentDifference.HasValue ? $"{item.PercentDifference.Value:+0.0;-0.0;0.0}%" : "-";
        public string TotalCost { get; } = $"₱{item.TotalCost:N2}";
        public string Branch { get; } = item.BranchName;
    }
}
