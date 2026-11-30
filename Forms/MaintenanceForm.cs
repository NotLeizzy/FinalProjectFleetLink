using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Forms;

public sealed class MaintenanceForm : Form
{
    private readonly MaintenanceService service = new();
    private readonly MaintenanceListItem? existing;
    private readonly MaintenanceRequest? prefill;
    private readonly ComboBox vehicleComboBox = new();
    private readonly ComboBox typeComboBox = new();
    private readonly DateTimePicker scheduledDatePicker = new();
    private readonly NumericUpDown dueOdometerInput = new();
    private readonly TextBox notesTextBox = new();
    private readonly Label vehicleInfoLabel = new();
    private readonly Button saveButton = new();
    private IReadOnlyList<MaintenanceVehicleOption> vehicles = [];

    public MaintenanceForm(MaintenanceListItem? existing = null, MaintenanceRequest? prefill = null)
    {
        this.existing = existing;
        this.prefill = prefill;
        Text = existing is null ? "Schedule Maintenance" : "Edit Maintenance";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(600, 460);
        Font = AppTheme.BodyFont;
        BackColor = AppTheme.PageBackground;
        Padding = new Padding(AppTheme.SpacingLG);
        InitializeControls(this.prefill);
        Load += async (_, _) => await LoadVehiclesAsync();
    }

    private void InitializeControls(MaintenanceRequest? prefill)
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
            RowCount = 7,
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(layout, 0, "Vehicle", vehicleComboBox);
        vehicleComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        vehicleComboBox.SelectedIndexChanged += (_, _) => UpdateVehicleInfo();
        AddRow(layout, 1, "Type", typeComboBox);
        typeComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        typeComboBox.DataSource = Enum.GetValues<MaintenanceType>().Select(value => new EnumOption<MaintenanceType>(value, EnumDisplay.ToDisplayName(value))).ToList();
        typeComboBox.DisplayMember = nameof(EnumOption<MaintenanceType>.DisplayName);
        AddRow(layout, 2, "Scheduled date", scheduledDatePicker);
        scheduledDatePicker.Format = DateTimePickerFormat.Short;
        scheduledDatePicker.Value = prefill?.ScheduledDate.ToDateTime(TimeOnly.MinValue)
            ?? (existing is null ? DateTime.Today : existing.ScheduledDate.ToDateTime(TimeOnly.MinValue));
        AddRow(layout, 3, "Due odometer (optional)", dueOdometerInput);
        dueOdometerInput.Maximum = 999999999;
        dueOdometerInput.Minimum = 0;
        dueOdometerInput.Value = prefill?.DueOdometer ?? existing?.DueOdometer ?? 0;
        AddRow(layout, 4, "Vehicle information", vehicleInfoLabel);
        vehicleInfoLabel.AutoSize = true;
        vehicleInfoLabel.ForeColor = AppTheme.TextSecondary;
        vehicleInfoLabel.BackColor = Color.Transparent;
        AddRow(layout, 5, "Notes", notesTextBox);
        notesTextBox.Multiline = true;
        notesTextBox.ScrollBars = ScrollBars.Vertical;
        notesTextBox.MaxLength = 500;
        notesTextBox.Height = 75;
        notesTextBox.Text = prefill?.Notes ?? existing?.Notes ?? string.Empty;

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
        saveButton.Text = "Save";
        saveButton.Tag = "primary";
        saveButton.Width = 104;
        saveButton.Height = 34;
        saveButton.Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0);
        var cancelButton = new Button { Text = "Cancel", Width = 104, Height = 34, DialogResult = DialogResult.Cancel };
        saveButton.Click += SaveButton_Click;
        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(cancelButton);
        layout.Controls.Add(buttons, 0, 6);
        layout.SetColumnSpan(buttons, 2);

        card.Controls.Add(layout);
        card.Controls.Add(title);
        Controls.Add(card);
        CancelButton = cancelButton;
        ThemeApplier.Apply(this);
    }

    private static void AddRow(TableLayoutPanel layout, int row, string label, Control control)
    {
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, row == 5 ? 90 : 44));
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
        control.Margin = new Padding(0, 6, 0, 6);
        layout.Controls.Add(control, 1, row);
    }

    private async Task LoadVehiclesAsync()
    {
        try
        {
            vehicles = await service.GetVehicleOptionsAsync();
            vehicleComboBox.DataSource = vehicles.ToList();
            vehicleComboBox.DisplayMember = nameof(MaintenanceVehicleOption.PlateNo);
            vehicleComboBox.ValueMember = nameof(MaintenanceVehicleOption.VehicleId);
            if (existing is not null)
            {
                vehicleComboBox.SelectedValue = existing.VehicleId;
                typeComboBox.SelectedValue = existing.MaintenanceType;
            }
            else if (this.prefill is not null)
            {
                vehicleComboBox.SelectedValue = this.prefill.VehicleId;
                typeComboBox.SelectedValue = this.prefill.MaintenanceType;
            }
            UpdateVehicleInfo();
        }
        catch (Exception ex)
        {
            Ui.Error("Maintenance vehicles could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Maintenance");
            saveButton.Enabled = false;
        }
    }

    private void UpdateVehicleInfo()
    {
        if (vehicleComboBox.SelectedItem is not MaintenanceVehicleOption vehicle)
        {
            vehicleInfoLabel.Text = string.Empty;
            return;
        }
        vehicleInfoLabel.Text = $"Current odometer: {vehicle.CurrentOdometer:N0} km; Last completed service: {(vehicle.LastCompletedServiceDate?.ToString("yyyy-MM-dd") ?? "Never")}";
    }

    private async void SaveButton_Click(object? sender, EventArgs e)
    {
        if (vehicleComboBox.SelectedItem is not MaintenanceVehicleOption vehicle
            || typeComboBox.SelectedItem is not EnumOption<MaintenanceType> type)
        {
            Ui.Warn("Vehicle and maintenance type are required.", "Maintenance");
            return;
        }
        var request = new MaintenanceRequest(
            vehicle.VehicleId,
            type.Value,
            DateOnly.FromDateTime(scheduledDatePicker.Value.Date),
            dueOdometerInput.Value == 0 ? null : decimal.ToInt32(dueOdometerInput.Value),
            notesTextBox.Text);
        try
        {
            var result = existing is null
                ? await service.ScheduleAsync(request)
                : await service.EditAsync(existing.MaintenanceId, request);
            if (!result.Success)
            {
                Ui.Warn(result.ErrorMessage, "Maintenance");
                return;
            }
            DialogResult = DialogResult.OK;
        }
        catch (ArgumentException ex)
        {
            Ui.Warn(ExceptionHelper.ToFriendlyMessage(ex), "Maintenance");
        }
        catch (Exception ex)
        {
            Ui.Error("Maintenance could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Maintenance");
        }
    }
}
