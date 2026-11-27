using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;

namespace FinalProjectFleetLink.Forms;

public sealed class FuelLogForm : Form
{
    private readonly FuelMonitorService service = new();
    private readonly ComboBox vehicleComboBox = new();
    private readonly ComboBox tripComboBox = new();
    private readonly DateTimePicker fuelDatePicker = new();
    private readonly NumericUpDown litersInput = new();
    private readonly NumericUpDown totalCostInput = new();
    private readonly NumericUpDown odometerInput = new();
    private readonly Label expectedLabel = new();
    private readonly Label previousLabel = new();
    private readonly Label priceLabel = new();
    private readonly Label efficiencyLabel = new();
    private readonly FuelLogEditItem? existing;
    private IReadOnlyList<FuelLogVehicleOption> vehicles = [];
    private int? previousOdometer;
    private bool loading;
    private sealed record TripChoice(int? TripId, string DisplayName, FuelLogTripOption? Trip);

    public FuelLogRequest Request => new(
        ((FuelLogVehicleOption)vehicleComboBox.SelectedItem!).VehicleId,
        tripComboBox.SelectedItem is TripChoice trip ? trip.TripId : null,
        fuelDatePicker.Value,
        litersInput.Value,
        totalCostInput.Value,
        decimal.ToInt32(odometerInput.Value));

    public FuelLogForm(FuelLogEditItem? existing = null)
    {
        this.existing = existing;
        Text = existing is null ? "Record Fuel Usage" : "Edit Fuel Usage";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(620, 430);
        Font = UiStyles.DefaultFont;
        InitializeControls();
        Load += async (_, _) => await LoadVehiclesAsync();
    }

    private void InitializeControls()
    {
        var title = new Label { Text = Text, Dock = DockStyle.Top, Height = 38, Font = new Font(UiStyles.DefaultFont, FontStyle.Bold), ForeColor = UiStyles.Text };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 10, Padding = new Padding(12) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(layout, 0, "Vehicle", vehicleComboBox);
        AddRow(layout, 1, "Trip (optional)", tripComboBox);
        AddRow(layout, 2, "Fuel date and time", fuelDatePicker);
        AddRow(layout, 3, "Liters", litersInput);
        AddRow(layout, 4, "Total cost", totalCostInput);
        AddRow(layout, 5, "Odometer", odometerInput);
        AddRow(layout, 6, "Expected km/L", expectedLabel);
        AddRow(layout, 7, "Previous fuel log", previousLabel);
        AddRow(layout, 8, "Cost per liter", priceLabel);
        AddRow(layout, 9, "Computed km/L", efficiencyLabel);
        vehicleComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        vehicleComboBox.SelectedIndexChanged += async (_, _) => { if (!loading) await VehicleChangedAsync(); };
        tripComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        fuelDatePicker.Format = DateTimePickerFormat.Custom;
        fuelDatePicker.CustomFormat = "yyyy-MM-dd HH:mm";
        var now = DateTime.Now;
        fuelDatePicker.Value = existing?.FuelDate ?? new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0);
        ConfigureDecimal(litersInput, 2, 0.01m);
        ConfigureDecimal(totalCostInput, 2, 0.01m);
        ConfigureInteger(odometerInput);
        if (existing is not null)
        {
            vehicleComboBox.Enabled = false;
            litersInput.Value = existing.Liters;
            totalCostInput.Value = existing.TotalCost;
            odometerInput.Value = existing.Odometer;
        }
        litersInput.ValueChanged += (_, _) => UpdateHelpers();
        totalCostInput.ValueChanged += (_, _) => UpdateHelpers();
        odometerInput.ValueChanged += (_, _) => UpdateHelpers();
        fuelDatePicker.ValueChanged += async (_, _) =>
        {
            if (!loading && vehicleComboBox.SelectedItem is FuelLogVehicleOption vehicle)
            {
                await UpdatePreviousAsync(vehicle.VehicleId);
            }
        };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = new Button { Text = "Save", Width = 95, Height = 34 };
        var cancel = new Button { Text = "Cancel", Width = 95, Height = 34, DialogResult = DialogResult.Cancel };
        save.Click += Save_Click;
        buttons.Controls.Add(cancel); buttons.Controls.Add(save);
        layout.Controls.Add(buttons, 1, 10);
        layout.RowCount = 11;
        Controls.Add(layout); Controls.Add(title);
        AcceptButton = save; CancelButton = cancel;
    }

    private static void AddRow(TableLayoutPanel layout, int row, string label, Control control)
    {
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 7, 0, 0) }, 0, row);
        control.Dock = DockStyle.Fill;
        layout.Controls.Add(control, 1, row);
    }

    private static void ConfigureDecimal(NumericUpDown input, int places, decimal increment)
    {
        input.DecimalPlaces = places; input.Increment = increment; input.Minimum = 0; input.Maximum = 999999999;
    }

    private static void ConfigureInteger(NumericUpDown input)
    {
        input.Minimum = 0; input.Maximum = 999999999; input.DecimalPlaces = 0;
    }

    private async Task LoadVehiclesAsync()
    {
        try
        {
            loading = true;
            vehicles = await service.GetFuelLogVehicleOptionsAsync();
            vehicleComboBox.DataSource = vehicles.ToList();
            vehicleComboBox.DisplayMember = nameof(FuelLogVehicleOption.PlateNo);
            vehicleComboBox.ValueMember = nameof(FuelLogVehicleOption.VehicleId);
            if (existing is not null) vehicleComboBox.SelectedValue = existing.VehicleId;
            loading = false;
            await VehicleChangedAsync();
        }
        catch (Exception ex)
        {
            loading = false;
            MessageBox.Show("Fuel vehicles could not be loaded.\n" + ex.Message, "Fuel", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task VehicleChangedAsync()
    {
        if (vehicleComboBox.SelectedItem is not FuelLogVehicleOption vehicle) return;
        expectedLabel.Text = $"{vehicle.ExpectedKmPerLiter:0.##} km/L";
        if (existing is null) odometerInput.Value = vehicle.CurrentOdometer;
        try
        {
            var trips = await service.GetFuelLogTripOptionsAsync(vehicle.VehicleId);
            var choices = new[] { new TripChoice(null, "No trip", null) }
                .Concat(trips.Select(trip => new TripChoice(trip.TripId, $"Trip {trip.TripId}: {trip.PlannedDeparture:yyyy-MM-dd HH:mm} ({trip.Status})", trip)))
                .ToList();
            tripComboBox.DataSource = choices;
            tripComboBox.DisplayMember = nameof(TripChoice.DisplayName);
            if (existing?.TripId is int tripId) tripComboBox.SelectedItem = choices.FirstOrDefault(choice => choice.TripId == tripId);
        }
        catch (Exception ex) { MessageBox.Show("Trips could not be loaded.\n" + ex.Message, "Fuel", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        await UpdatePreviousAsync(vehicle.VehicleId);
    }

    private async Task UpdatePreviousAsync(int vehicleId)
    {
        try
        {
            var previous = await service.GetPreviousFuelLogAsync(vehicleId, fuelDatePicker.Value, existing?.FuelLogId);
            previousOdometer = previous.Odometer;
            previousLabel.Text = previous.Odometer.HasValue
                ? $"{previous.Odometer:N0} km on {previous.FuelDate:yyyy-MM-dd HH:mm}"
                : "None (first log)";
        }
        catch (Exception ex)
        {
            previousOdometer = null;
            previousLabel.Text = "Unavailable";
            MessageBox.Show("Previous fuel log could not be loaded.\n" + ex.Message, "Fuel", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        UpdateHelpers();
    }

    private void UpdateHelpers()
    {
        priceLabel.Text = litersInput.Value > 0
            ? $"₱{totalCostInput.Value / litersInput.Value:N2} per liter"
            : "-";
        if (vehicleComboBox.SelectedItem is not FuelLogVehicleOption vehicle || litersInput.Value <= 0)
        {
            efficiencyLabel.Text = "-";
            efficiencyLabel.ForeColor = UiStyles.Text;
            return;
        }
        try
        {
            var km = FuelEfficiencyCalculator.ComputeKmPerLiter(previousOdometer, decimal.ToInt32(odometerInput.Value), litersInput.Value);
            var abnormal = FuelEfficiencyCalculator.IsAbnormal(km, vehicle.ExpectedKmPerLiter, FuelSettings.AbnormalTolerance);
            efficiencyLabel.Text = km.HasValue ? $"{km:0.##} km/L - {(abnormal ? "Abnormal" : "Normal")}" : "- (first log)";
            efficiencyLabel.ForeColor = abnormal ? Color.Firebrick : Color.ForestGreen;
        }
        catch
        {
            efficiencyLabel.Text = "Invalid odometer";
            efficiencyLabel.ForeColor = Color.Firebrick;
        }
    }

    private async void Save_Click(object? sender, EventArgs e)
    {
        if (vehicleComboBox.SelectedItem is not FuelLogVehicleOption) { MessageBox.Show("Vehicle is required."); return; }
        var request = Request;
        FuelLogAddResult result;
        try { result = existing is null
                ? await service.AddAsync(request)
                : await service.UpdateAsync(existing.FuelLogId, request); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Fuel", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        if (!result.Success && result.Warnings is { Count: > 0 } warnings)
        {
            if (MessageBox.Show(string.Join("\n", warnings) + "\n\nContinue saving?", "Fuel warnings", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try { result = existing is null
                    ? await service.AddAsync(request, confirmWarnings: true)
                    : await service.UpdateAsync(existing.FuelLogId, request, confirmWarnings: true); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Fuel", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        }
        if (!result.Success) { MessageBox.Show(result.ErrorMessage, "Fuel", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        if (result.IsAbnormal) MessageBox.Show($"Abnormal fuel use: {result.KmPerLiter:0.##} km/L vs expected {result.ExpectedKmPerLiter:0.##} km/L", "Abnormal fuel use", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        DialogResult = DialogResult.OK;
    }
}
