using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;
using ScottPlot.WinForms;

namespace FinalProjectFleetLink.Forms;

public sealed class VehicleFuelHistoryForm : Form
{
    private readonly FuelMonitorService service = new();
    private readonly int vehicleId;
    private readonly string plateNo;
    private readonly DataGridView grid = new();
    private readonly Label summaryLabel = new();
    private readonly FormsPlot chart = new();

    public VehicleFuelHistoryForm(int vehicleId, string plateNo)
    {
        this.vehicleId = vehicleId;
        this.plateNo = plateNo;
        Text = $"Vehicle Fuel History - {plateNo}";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1100, 680);
        MinimumSize = new Size(900, 560);
        Font = AppTheme.BodyFont;
        BackColor = AppTheme.PageBackground;
        Padding = new Padding(AppTheme.SpacingLG);
        InitializeControls();
        Load += async (_, _) => await LoadAsync();
    }

    private void InitializeControls()
    {
        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 62,
            BackColor = Color.Transparent
        };
        var title = new Label
        {
            Text = $"Vehicle fuel history - {plateNo}",
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        summaryLabel.Dock = DockStyle.Top;
        summaryLabel.Height = 24;
        summaryLabel.Font = AppTheme.BodySmall;
        summaryLabel.ForeColor = AppTheme.TextSecondary;
        summaryLabel.BackColor = Color.Transparent;
        headerPanel.Controls.Add(summaryLabel);
        headerPanel.Controls.Add(title);

        chart.Dock = DockStyle.Fill;
        chart.BackColor = Color.White;
        var chartCard = RoundedCard.CreateSection("Fuel efficiency history", chart);
        chartCard.Dock = DockStyle.Bottom;
        chartCard.Height = 260;

        var spacer = new Panel { Dock = DockStyle.Bottom, Height = AppTheme.SpacingMD, BackColor = Color.Transparent };

        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.RowHeadersVisible = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].Cells["Abnormal"].Value?.ToString() == "Yes")
            {
                e.CellStyle.BackColor = AppTheme.ErrorBackground;
            }
        };

        var gridCard = new RoundedCard
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingLG)
        };
        gridCard.Controls.Add(grid);

        Controls.Add(gridCard);
        Controls.Add(spacer);
        Controls.Add(chartCard);
        Controls.Add(headerPanel);
        ThemeApplier.Apply(this);
    }

    private async Task LoadAsync()
    {
        try
        {
            var result = await service.GetVehicleHistoryAsync(vehicleId);
            if (result is null) { summaryLabel.Text = "Vehicle was not found or is outside your branch scope."; return; }
            grid.DataSource = result.Rows.Select(row => new
            {
                Date = row.FuelDate.ToString("yyyy-MM-dd HH:mm"),
                Trip = row.TripId.HasValue ? $"Trip {row.TripId.Value}" : "-",
                Liters = row.Liters.ToString("0.##"),
                TotalCost = $"₱{row.TotalCost:N2}",
                CostPerLiter = row.CostPerLiter.HasValue ? $"₱{row.CostPerLiter.Value:N2}" : "-",
                Odometer = row.Odometer.ToString("N0"),
                KmPerLiter = row.KmPerLiter?.ToString("0.##") ?? "-",
                ExpectedKmPerLiter = row.ExpectedKmPerLiter.ToString("0.##"),
                Abnormal = row.IsAbnormal ? "Yes" : "No",
                row.RecordedBy
            }).ToList();
            summaryLabel.Text = $"Vehicle: {result.PlateNo}    Expected km/L: {result.ExpectedKmPerLiter:0.##}    Average km/L: {result.Rows.Where(row => row.KmPerLiter.HasValue).Select(row => row.KmPerLiter!.Value).DefaultIfEmpty().Average():0.##}";
            UpdateChart(result);
        }
        catch (Exception ex) { Ui.Error("Fuel history could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Fuel History"); }
    }

    private void UpdateChart(FuelHistoryResult result)
    {
        var points = result.Rows.Where(row => row.KmPerLiter.HasValue).OrderBy(row => row.FuelDate).ToList();
        chart.Plot.Clear();
        if (points.Count > 0)
        {
            var actual = chart.Plot.Add.Scatter(
                points.Select((_, index) => (double)index).ToArray(),
                points.Select(row => (double)row.KmPerLiter!.Value).ToArray());
            actual.LegendText = "Actual km/L";
            var expectedLine = chart.Plot.Add.HorizontalLine((double)result.ExpectedKmPerLiter);
            expectedLine.LegendText = $"Expected ({result.ExpectedKmPerLiter:0.##} km/L)";
            chart.Plot.ShowLegend();
            chart.Plot.Axes.Bottom.SetTicks(
                points.Select((_, index) => (double)index).ToArray(),
                points.Select(row => row.FuelDate.ToString("MM-dd")).ToArray());
        }
        else
        {
            var expectedLine = chart.Plot.Add.HorizontalLine((double)result.ExpectedKmPerLiter);
            expectedLine.LegendText = $"Expected ({result.ExpectedKmPerLiter:0.##} km/L)";
            chart.Plot.ShowLegend();
        }
        chart.Plot.YLabel("Km/L");
        chart.Refresh();
    }
}
