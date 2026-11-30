using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using ScottPlot.WinForms;
using FinalProjectFleetLink.UI;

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
    private readonly Dictionary<string, StatCard> values = new();
    private bool loading;

    public FuelDashboardControl()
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
            Text = "Fuel & Finance Dashboard",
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
        branchComboBox.SelectedIndexChanged += async (_, _) => { if (!loading) await RefreshAsync(); };
        refreshButton.Text = $"{Icons.Refresh} Refresh";
        refreshButton.Width = 105;
        refreshButton.Height = 32;
        refreshButton.Location = Session.IsHeadOffice ? new Point(294, 4) : new Point(0, 4);
        refreshButton.Click += async (_, _) => await RefreshAsync();
        if (!Session.IsHeadOffice)
        {
            branchLabel.Visible = false;
            branchComboBox.Visible = false;
        }
        filters.Controls.AddRange([branchLabel, branchComboBox, refreshButton]);

        cardsPanel.Dock = DockStyle.Top;
        cardsPanel.Height = 114;
        cardsPanel.WrapContents = true;
        cardsPanel.AutoScroll = true;
        cardsPanel.BackColor = Color.Transparent;
        cardsPanel.Padding = new Padding(0, AppTheme.SpacingXS, 0, AppTheme.SpacingSM);
        AddCard("Fuel entries today", nameof(FuelDashboardKpis.FuelEntriesToday), Icons.Fuel, AppTheme.InfoText);
        AddCard("Liters this month", nameof(FuelDashboardKpis.LitersThisMonth), Icons.Fuel, AppTheme.NavyMedium);
        AddCard("Fuel cost this month", nameof(FuelDashboardKpis.FuelCostThisMonth), Icons.Reports, AppTheme.AmberAccent);
        AddCard("Avg km/L this month", nameof(FuelDashboardKpis.AverageKmPerLiterThisMonth), Icons.Vehicles, AppTheme.SuccessText);
        AddCard("Abnormal (30 days)", nameof(FuelDashboardKpis.AbnormalLogsLast30Days), Icons.Warning, AppTheme.ErrorText);
        AddCard("No log (14 days)", nameof(FuelDashboardKpis.VehiclesWithoutRecentFuel), Icons.Info, AppTheme.WarningText);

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
                e.CellStyle.BackColor = AppTheme.ErrorBackground;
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
                e.CellStyle.BackColor = AppTheme.ErrorBackground;
            }
        };

        var lists = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Padding = new Padding(0, AppTheme.SpacingSM, 0, AppTheme.SpacingSM)
        };
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        lists.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var recentCard = RoundedCard.CreateSection("Recent fuel entries (last 10)", recentGrid);
        recentCard.Margin = new Padding(0, 0, AppTheme.SpacingSM, 0);
        var abnormalCard = RoundedCard.CreateSection("Abnormal fuel logs (last 10)", abnormalGrid);
        abnormalCard.Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0);

        lists.Controls.Add(recentCard, 0, 0);
        lists.Controls.Add(abnormalCard, 1, 0);

        costChart.Dock = DockStyle.Fill;
        costChart.BackColor = Color.White;
        var chartCard = RoundedCard.CreateSection("Fuel cost per month - last 6 months", costChart);
        chartCard.Dock = DockStyle.Bottom;
        chartCard.Height = 235;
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
            Ui.Error("Fuel dashboard could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Fuel Dashboard");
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
            Ui.Error("Fuel dashboard could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Fuel Dashboard");
        }
        finally
        {
            refreshButton.Enabled = true;
        }
    }

    private void UpdateCards(FuelDashboardKpis kpis)
    {
        values[nameof(kpis.FuelEntriesToday)].Value = kpis.FuelEntriesToday.ToString("N0");
        values[nameof(kpis.LitersThisMonth)].Value = $"{kpis.LitersThisMonth:N2} L";
        values[nameof(kpis.FuelCostThisMonth)].Value = $"₱{kpis.FuelCostThisMonth:N2}";
        values[nameof(kpis.AverageKmPerLiterThisMonth)].Value = kpis.AverageKmPerLiterThisMonth?.ToString("0.##") ?? "-";
        values[nameof(kpis.AbnormalLogsLast30Days)].Value = kpis.AbnormalLogsLast30Days.ToString("N0");
        values[nameof(kpis.VehiclesWithoutRecentFuel)].Value = kpis.VehiclesWithoutRecentFuel.ToString("N0");
    }

    private void UpdateChart(IReadOnlyList<FuelCostMonth> months)
    {
        costChart.Plot.Clear();
        costChart.Plot.Add.Bars(months.Select((item, index) => new ScottPlot.Bar
        {
            Position = index,
            Value = (double)item.Cost,
            FillColor = ScottPlot.Color.FromHex("#14507A")
        }).ToArray());
        costChart.Plot.Axes.Bottom.SetTicks(months.Select((_, index) => (double)index).ToArray(), months.Select(item => item.Month).ToArray());
        costChart.Plot.YLabel("Cost (₱)");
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
            Size = new Size(194, 94)
        };
        cardsPanel.Controls.Add(card);
        values[key] = card;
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
