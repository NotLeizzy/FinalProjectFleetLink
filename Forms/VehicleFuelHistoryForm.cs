using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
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
        ClientSize = new Size(1100, 650);
        Font = UiStyles.DefaultFont;
        InitializeControls();
        Load += async (_, _) => await LoadAsync();
    }

    private void InitializeControls()
    {
        var title = new Label { Text = $"Vehicle fuel history - {plateNo}", Dock = DockStyle.Top, Height = 36, Font = new Font(UiStyles.DefaultFont, FontStyle.Bold), ForeColor = UiStyles.Text };
        summaryLabel.Dock = DockStyle.Top; summaryLabel.Height = 30; summaryLabel.Padding = new Padding(5);
        chart.Dock = DockStyle.Bottom; chart.Height = 260;
        grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.RowHeadersVisible = false; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].Cells["Abnormal"].Value?.ToString() == "Yes")
            {
                e.CellStyle.BackColor = Color.MistyRose;
            }
        };
        Controls.Add(grid); Controls.Add(chart); Controls.Add(summaryLabel); Controls.Add(title);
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
        catch (Exception ex) { MessageBox.Show("Fuel history could not be loaded.\n" + ex.Message, "Fuel History", MessageBoxButtons.OK, MessageBoxIcon.Error); }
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
        chart.Plot.Title("Fuel efficiency history");
        chart.Plot.YLabel("Km/L");
        chart.Refresh();
    }
}
