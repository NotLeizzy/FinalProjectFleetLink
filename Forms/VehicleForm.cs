using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Forms;

public sealed class VehicleForm : Form
{
    private readonly VehicleService vehicleService;
    private int? vehicleId;

    private readonly TextBox plateTextBox = new();
    private readonly ComboBox typeCombo = new();
    private readonly TextBox makeModelTextBox = new();
    private readonly NumericUpDown capacityNumeric = new();
    private readonly DateTimePicker regExpiryPicker = new();
    private readonly NumericUpDown kmPerLiterNumeric = new();
    private readonly NumericUpDown odometerNumeric = new();
    private readonly ComboBox branchCombo = new();
    private readonly ComboBox statusCombo = new();
    private readonly Button saveButton = new();
    private readonly Button cancelButton = new();

    public VehicleForm(VehicleService vehicleService, object? existing = null)
    {
        this.vehicleService = vehicleService;
        InitializeForm(existing);
        saveButton.Click += SaveButton_Click;
        cancelButton.Click += (_, _) => DialogResult = DialogResult.Cancel;
        Load += async (_, _) => await LoadBranchesAsync(existing);
    }

    private void InitializeForm(object? existing)
    {
        bool isEdit = existing is not null;
        Text = isEdit ? "Edit Vehicle" : "Add Vehicle";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(560, 490);
        Font = AppTheme.BodyFont;
        BackColor = AppTheme.PageBackground;
        Padding = new Padding(AppTheme.SpacingLG);

        var card = new RoundedCard
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingXL)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 10,
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 9; i++)
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // button row

        // Plate No
        plateTextBox.CharacterCasing = CharacterCasing.Upper;
        plateTextBox.MaxLength = 15;

        // Vehicle Type combo
        typeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        foreach (VehicleType vt in Enum.GetValues(typeof(VehicleType)))
            typeCombo.Items.Add(new EnumItem<VehicleType>(vt, VehicleService.ToVehicleTypeName((int)vt)));
        typeCombo.SelectedIndex = 0;

        // Make / Model
        makeModelTextBox.MaxLength = 100;

        // Capacity
        capacityNumeric.DecimalPlaces = 2;
        capacityNumeric.Maximum = 999999;
        capacityNumeric.Minimum = 0;

        // Reg expiry
        regExpiryPicker.Format = DateTimePickerFormat.Short;

        // Km/L
        kmPerLiterNumeric.DecimalPlaces = 2;
        kmPerLiterNumeric.Maximum = 99999;
        kmPerLiterNumeric.Minimum = 0;

        // Odometer
        odometerNumeric.Maximum = 9999999;
        odometerNumeric.Minimum = 0;

        // Branch combo — populated on Load
        branchCombo.DropDownStyle = ComboBoxStyle.DropDownList;

        // Status combo
        statusCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        foreach (VehicleStatus vs in Enum.GetValues(typeof(VehicleStatus)))
            statusCombo.Items.Add(new EnumItem<VehicleStatus>(vs, VehicleService.ToStatusName((int)vs)));
        statusCombo.SelectedIndex = 0;
        statusCombo.Visible = isEdit; // only show on edit

        // Fill from existing
        if (existing is not null)
        {
            // existing is the anonymous SelectedVehicle record from the grid
            var t = existing.GetType();
            vehicleId = (int?)t.GetProperty("VehicleId")?.GetValue(existing);
            plateTextBox.Text = t.GetProperty("PlateNo")?.GetValue(existing)?.ToString() ?? "";
            makeModelTextBox.Text = t.GetProperty("MakeModel")?.GetValue(existing)?.ToString() ?? "";

            var typeCode = (int)(t.GetProperty("VehicleTypeCode")?.GetValue(existing) ?? 0);
            SelectEnumCombo<VehicleType>(typeCombo, typeCode);

            var cap = (decimal)(t.GetProperty("CapacityKg")?.GetValue(existing) ?? 0m);
            capacityNumeric.Value = Math.Min(cap, capacityNumeric.Maximum);

            var regStr = t.GetProperty("RegistrationExpiry")?.GetValue(existing)?.ToString();
            if (DateOnly.TryParse(regStr, out var regDate))
                regExpiryPicker.Value = regDate.ToDateTime(TimeOnly.MinValue);

            var kml = (decimal)(t.GetProperty("ExpectedKmPerLiter")?.GetValue(existing) ?? 0m);
            kmPerLiterNumeric.Value = Math.Min(kml, kmPerLiterNumeric.Maximum);

            var odo = (int)(t.GetProperty("CurrentOdometer")?.GetValue(existing) ?? 0);
            odometerNumeric.Value = Math.Min(odo, odometerNumeric.Maximum);

            var statusCode = (int)(t.GetProperty("StatusCode")?.GetValue(existing) ?? 0);
            SelectEnumCombo<VehicleStatus>(statusCombo, statusCode);
        }

        int row = 0;
        AddField(layout, row++, "Plate No.", plateTextBox);
        AddField(layout, row++, "Vehicle Type", typeCombo);
        AddField(layout, row++, "Make / Model", makeModelTextBox);
        AddField(layout, row++, "Capacity (kg)", capacityNumeric);
        AddField(layout, row++, "Reg. Expiry", regExpiryPicker);
        AddField(layout, row++, "Expected Km/L", kmPerLiterNumeric);
        AddField(layout, row++, "Odometer", odometerNumeric);
        AddField(layout, row++, "Branch", branchCombo);
        if (isEdit) AddField(layout, row++, "Status", statusCombo);

        // Buttons
        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, AppTheme.SpacingSM, 0, 0)
        };
        saveButton.Text = "Save";
        saveButton.Width = 104;
        saveButton.Height = 34;
        saveButton.Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0);
        cancelButton.Text = "Cancel";
        cancelButton.Width = 104;
        cancelButton.Height = 34;
        cancelButton.DialogResult = DialogResult.Cancel;
        buttonPanel.Controls.Add(saveButton);
        buttonPanel.Controls.Add(cancelButton);
        layout.Controls.Add(buttonPanel, 0, row);
        layout.SetColumnSpan(buttonPanel, 2);

        card.Controls.Add(layout);
        Controls.Add(card);
        AcceptButton = saveButton;
        CancelButton = cancelButton;
        ThemeApplier.Apply(this);
    }

    private async Task LoadBranchesAsync(object? existing)
    {
        try
        {
            var branches = await vehicleService.GetActiveBranchesAsync();
            branchCombo.Items.Clear();
            foreach (var b in branches)
                branchCombo.Items.Add(new BranchItem(b.BranchId, $"{b.BranchCode} – {b.BranchName}"));

            if (existing is not null)
            {
                var branchId = (int)(existing.GetType().GetProperty("BranchId")?.GetValue(existing) ?? 0);
                for (int i = 0; i < branchCombo.Items.Count; i++)
                {
                    if (branchCombo.Items[i] is BranchItem bi && bi.Id == branchId)
                    { branchCombo.SelectedIndex = i; break; }
                }
            }
            else if (branchCombo.Items.Count > 0)
            {
                branchCombo.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            Ui.Error("Branches could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Load Error");
        }
    }

    private async void SaveButton_Click(object? sender, EventArgs e)
    {
        saveButton.Enabled = false;
        try
        {
            if (branchCombo.SelectedItem is not BranchItem branch)
            {
                Ui.Warn("Please select a branch.", "Validation Error");
                return;
            }
            if (typeCombo.SelectedItem is not EnumItem<VehicleType> vtype)
            {
                Ui.Warn("Please select a vehicle type.", "Validation Error");
                return;
            }

            int statusCode = (int)VehicleStatus.Available;
            if (vehicleId.HasValue && statusCombo.SelectedItem is EnumItem<VehicleStatus> vs)
                statusCode = (int)vs.Value;

            var request = new VehicleRequest(
                branch.Id,
                plateTextBox.Text,
                (int)vtype.Value,
                makeModelTextBox.Text,
                capacityNumeric.Value,
                DateOnly.FromDateTime(regExpiryPicker.Value),
                kmPerLiterNumeric.Value,
                (int)odometerNumeric.Value,
                statusCode);

            if (vehicleId.HasValue)
                await vehicleService.UpdateAsync(vehicleId.Value, request);
            else
                await vehicleService.CreateAsync(request);

            DialogResult = DialogResult.OK;
        }
        catch (ArgumentException ex)
        {
            Ui.Warn(ExceptionHelper.ToFriendlyMessage(ex), "Validation Error");
        }
        catch (UnauthorizedAccessException ex)
        {
            Ui.Warn(ExceptionHelper.ToFriendlyMessage(ex), "Access Denied");
        }
        catch (Exception ex)
        {
            Ui.Error("The vehicle could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Save Error");
        }
        finally
        {
            saveButton.Enabled = true;
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────

    private static void AddField(TableLayoutPanel layout, int row, string labelText, Control control)
    {
        layout.Controls.Add(new Label
        {
            Text = labelText,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 8, 0, 0)
        }, 0, row);
        control.Dock = DockStyle.Fill;
        control.Margin = new Padding(0, 6, 0, 6);
        layout.Controls.Add(control, 1, row);
    }

    private static void SelectEnumCombo<T>(ComboBox combo, int code) where T : struct, Enum
    {
        for (int i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is EnumItem<T> item && Convert.ToInt32(item.Value) == code)
            { combo.SelectedIndex = i; return; }
        }
    }

    private sealed record EnumItem<T>(T Value, string Display) where T : struct, Enum
    {
        public override string ToString() => Display;
    }

    private sealed record BranchItem(int Id, string Display)
    {
        public override string ToString() => Display;
    }
}
