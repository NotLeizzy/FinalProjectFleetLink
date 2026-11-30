using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Forms;

public sealed class VehicleHistoryForm : Form
{
    private readonly MaintenanceService service = new();
    private readonly int vehicleId;
    private readonly Label summaryLabel = new();
    private readonly DataGridView grid = new();

    public VehicleHistoryForm(int vehicleId)
    {
        this.vehicleId = vehicleId;
        Text = "Vehicle Maintenance History";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(960, 520);
        MinimumSize = new Size(800, 420);
        Font = AppTheme.BodyFont;
        BackColor = AppTheme.PageBackground;
        Padding = new Padding(AppTheme.SpacingLG);
        InitializeControls();
        Load += async (_, _) => await LoadHistoryAsync();
    }

    private void InitializeControls()
    {
        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 82,
            BackColor = Color.Transparent
        };
        var title = new Label
        {
            Text = "Vehicle maintenance history",
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        summaryLabel.Dock = DockStyle.Top;
        summaryLabel.Height = 46;
        summaryLabel.Font = AppTheme.BodySmall;
        summaryLabel.ForeColor = AppTheme.TextSecondary;
        summaryLabel.BackColor = Color.Transparent;
        summaryLabel.Padding = new Padding(0, 4, 0, 0);
        headerPanel.Controls.Add(summaryLabel);
        headerPanel.Controls.Add(title);

        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.AutoGenerateColumns = false;
        AddColumn(nameof(VehicleMaintenanceHistoryItem.MaintenanceType), "Type");
        AddColumn(nameof(VehicleMaintenanceHistoryItem.ScheduledDate), "Scheduled");
        AddColumn(nameof(VehicleMaintenanceHistoryItem.CompletedDate), "Completed");
        AddColumn(nameof(VehicleMaintenanceHistoryItem.OdometerAtService), "Odometer");
        AddColumn(nameof(VehicleMaintenanceHistoryItem.Cost), "Cost");
        AddColumn(nameof(VehicleMaintenanceHistoryItem.Notes), "Notes");
        AddColumn(nameof(VehicleMaintenanceHistoryItem.Status), "Status");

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
        Controls.Add(headerPanel);
        ThemeApplier.Apply(this);
    }

    private async Task LoadHistoryAsync()
    {
        try
        {
            var history = await service.GetVehicleHistoryAsync(vehicleId);
            if (history is null)
            {
                summaryLabel.Text = "The vehicle was not found or is outside your branch scope.";
                return;
            }
            Text = $"Vehicle Maintenance History - {history.PlateNo}";
            summaryLabel.Text = $"Vehicle: {history.PlateNo} | Current odometer: {history.CurrentOdometer:N0} km | Services: {history.ServiceCount} | Total cost: {history.TotalCost:N2}\r\n"
                + $"Last completed: {history.LastCompletedServiceDate?.ToString("yyyy-MM-dd") ?? "Never"} | Next due date: {history.NextDueDate?.ToString("yyyy-MM-dd") ?? "None"} | Next due odometer: {(history.NextDueOdometer?.ToString("N0") ?? "None")}";
            grid.DataSource = history.Records.ToList();
        }
        catch (Exception ex)
        {
            Ui.Error("Vehicle history could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Maintenance");
        }
    }

    private void AddColumn(string property, string header) => grid.Columns.Add(new DataGridViewTextBoxColumn { Name = property, HeaderText = header, DataPropertyName = property });
}
