using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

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
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(640, 520);
        Font = AppTheme.BodyFont;
        BackColor = AppTheme.PageBackground;
        Padding = new Padding(AppTheme.SpacingLG);
        InitializeControls();
        Load += async (_, _) => await LoadVehiclesAsync();
    }

    private void InitializeControls()
    {
        var card = new RoundedCard
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingXL)
        };

        var title = new Label
        {
            Text = Text,
            Dock = DockStyle.Top,
            Height = 36,
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 11,
            BackColor = Color.Transparent
        };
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

        expectedLabel.ForeColor = AppTheme.TextPrimary;
        previousLabel.ForeColor = AppTheme.TextPrimary;
        priceLabel.ForeColor = AppTheme.TextPrimary;
        efficiencyLabel.Font = AppTheme.BodyBoldFont;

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

        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, AppTheme.SpacingSM, 0, 0)
        };
        var save = new Button { Text = "Save", Width = 104, Height = 34, Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0) };
        var cancel = new Button { Text = "Cancel", Width = 104, Height = 34, DialogResult = DialogResult.Cancel };
        save.Click += Save_Click;
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 0, 10);
        layout.SetColumnSpan(buttons, 2);

        card.Controls.Add(layout);
        card.Controls.Add(title);
        Controls.Add(card);
        AcceptButton = save;
        CancelButton = cancel;
        ThemeApplier.Apply(this);
    }

    private static void AddRow(TableLayoutPanel layout, int row, string label, Control control)
    {
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 7, 0, 0)
        }, 0, row);
        control.Dock = DockStyle.Fill;
        control.Margin = new Padding(0, 5, 0, 5);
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
            Ui.Error("Fuel vehicles could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Fuel");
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
        catch (Exception ex) { Ui.Error("Trips could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Fuel"); }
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
            Ui.Error("Previous fuel log could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Fuel");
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
            efficiencyLabel.ForeColor = AppTheme.TextPrimary;
            return;
        }
        try
        {
            var km = FuelEfficiencyCalculator.ComputeKmPerLiter(previousOdometer, decimal.ToInt32(odometerInput.Value), litersInput.Value);
            var abnormal = FuelEfficiencyCalculator.IsAbnormal(km, vehicle.ExpectedKmPerLiter, FuelSettings.AbnormalTolerance);
            efficiencyLabel.Text = km.HasValue ? $"{km:0.##} km/L - {(abnormal ? "Abnormal" : "Normal")}" : "- (first log)";
            efficiencyLabel.ForeColor = abnormal ? AppTheme.ErrorText : AppTheme.SuccessText;
        }
        catch
        {
            efficiencyLabel.Text = "Invalid odometer";
            efficiencyLabel.ForeColor = AppTheme.ErrorText;
        }
    }

    private async void Save_Click(object? sender, EventArgs e)
    {
        if (vehicleComboBox.SelectedItem is not FuelLogVehicleOption) { Ui.Warn("Vehicle is required.", "Validation Error"); return; }
        var request = Request;
        FuelLogAddResult result;
        try { result = existing is null
                ? await service.AddAsync(request)
                : await service.UpdateAsync(existing.FuelLogId, request); }
        catch (Exception ex) { Ui.Warn(ExceptionHelper.ToFriendlyMessage(ex), "Fuel"); return; }
        if (!result.Success && result.Warnings is { Count: > 0 } warnings)
        {
            if (Ui.Confirm(string.Join("\n", warnings) + "\n\nContinue saving?", "Fuel warnings") != DialogResult.Yes) return;
            try { result = existing is null
                    ? await service.AddAsync(request, confirmWarnings: true)
                    : await service.UpdateAsync(existing.FuelLogId, request, confirmWarnings: true); }
            catch (Exception ex) { Ui.Warn(ExceptionHelper.ToFriendlyMessage(ex), "Fuel"); return; }
        }
        if (!result.Success) { Ui.Warn(result.ErrorMessage, "Fuel"); return; }
        if (result.IsAbnormal) Ui.Warn($"Abnormal fuel use: {result.KmPerLiter:0.##} km/L vs expected {result.ExpectedKmPerLiter:0.##} km/L", "Abnormal fuel use");
        DialogResult = DialogResult.OK;
    }
}
