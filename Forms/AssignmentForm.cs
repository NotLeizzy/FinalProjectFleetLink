using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Forms;

public sealed class AssignmentForm : Form
{
    private readonly AssignmentService service;
    private readonly bool reassign;
    private readonly ComboBox vehicleComboBox = new();
    private readonly ComboBox driverComboBox = new();
    private readonly DateTimePicker startDatePicker = new();
    private readonly Label vehicleInfoLabel = new();
    private readonly Label driverInfoLabel = new();
    private readonly Button saveButton = new();
    private readonly Button cancelButton = new();
    private readonly int? initialVehicleId;
    private IReadOnlyList<VehicleAssignmentOption> vehicleOptions = [];
    private IReadOnlyList<DriverAssignmentOption> driverOptions = [];

    public AssignmentForm(AssignmentService service, bool reassign, int? vehicleId = null)
    {
        this.service = service;
        this.reassign = reassign;
        initialVehicleId = vehicleId;
        InitializeForm();
        Load += AssignmentForm_Load;
    }

    private void InitializeForm()
    {
        Text = reassign ? "Reassign Driver" : "Assign Driver";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(580, 355);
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
            RowCount = 6,
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        vehicleComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        vehicleComboBox.SelectedIndexChanged += VehicleComboBox_SelectedIndexChanged;
        driverComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        startDatePicker.Format = DateTimePickerFormat.Short;
        startDatePicker.Value = DateTime.Today;

        AddField(layout, 0, "Vehicle", vehicleComboBox);
        AddField(layout, 1, "Driver", driverComboBox);
        AddField(layout, 2, "Start Date", startDatePicker);
        vehicleInfoLabel.AutoSize = true;
        vehicleInfoLabel.ForeColor = AppTheme.WarningText;
        vehicleInfoLabel.BackColor = Color.Transparent;
        driverInfoLabel.AutoSize = true;
        driverInfoLabel.ForeColor = AppTheme.WarningText;
        driverInfoLabel.BackColor = Color.Transparent;
        layout.Controls.Add(vehicleInfoLabel, 1, 3);
        layout.Controls.Add(driverInfoLabel, 1, 4);

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, AppTheme.SpacingSM, 0, 0)
        };
        saveButton.Text = reassign ? "Reassign" : "Assign";
        saveButton.Width = 108;
        saveButton.Height = 34;
        saveButton.Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0);
        saveButton.Click += SaveButton_Click;
        cancelButton.Text = "Cancel";
        cancelButton.Width = 104;
        cancelButton.Height = 34;
        cancelButton.DialogResult = DialogResult.Cancel;
        buttonPanel.Controls.Add(saveButton);
        buttonPanel.Controls.Add(cancelButton);
        layout.Controls.Add(buttonPanel, 0, 5);
        layout.SetColumnSpan(buttonPanel, 2);

        card.Controls.Add(layout);
        Controls.Add(card);
        AcceptButton = saveButton;
        CancelButton = cancelButton;
        ThemeApplier.Apply(this);
    }

    private async void AssignmentForm_Load(object? sender, EventArgs e)
    {
        try
        {
            var branchId = Session.CurrentUser!.IsHeadOffice ? null : Session.CurrentUser.BranchId;
            vehicleOptions = await service.GetVehicleOptionsAsync(branchId);
            var visibleVehicles = vehicleOptions
                .Where(option => !reassign || option.VehicleId == initialVehicleId)
                .Select(option => reassign && option.VehicleId == initialVehicleId
                    ? option with { IsAvailable = true, UnavailableReason = null }
                    : option)
                .ToList();
            vehicleComboBox.DataSource = visibleVehicles;
            vehicleComboBox.DisplayMember = nameof(VehicleAssignmentOption.PlateNo);
            vehicleComboBox.ValueMember = nameof(VehicleAssignmentOption.VehicleId);
            await RefreshDriversAsync();
        }
        catch (Exception ex)
        {
            Ui.Error("Assignment options could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Assignment Error");
            DialogResult = DialogResult.Cancel;
        }
    }

    private async void VehicleComboBox_SelectedIndexChanged(object? sender, EventArgs e)
    {
        await RefreshDriversAsync();
    }

    private async Task RefreshDriversAsync()
    {
        if (vehicleComboBox.SelectedItem is not VehicleAssignmentOption vehicle)
        {
            driverComboBox.DataSource = null;
            return;
        }

        driverOptions = await service.GetDriverOptionsAsync(vehicle.BranchId);
        driverComboBox.DataSource = driverOptions.ToList();
        driverComboBox.DisplayMember = nameof(DriverAssignmentOption.FullName);
        driverComboBox.ValueMember = nameof(DriverAssignmentOption.DriverId);
        vehicleInfoLabel.Text = vehicle.IsAvailable
            ? $"Branch: {vehicle.BranchName}"
            : $"Unavailable: {vehicle.UnavailableReason}";
        driverInfoLabel.Text = string.Empty;
    }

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

    private async void SaveButton_Click(object? sender, EventArgs e)
    {
        if (vehicleComboBox.SelectedItem is not VehicleAssignmentOption vehicle
            || driverComboBox.SelectedItem is not DriverAssignmentOption driver)
        {
            Ui.Warn("Select a vehicle and a driver.", "Validation Error");
            return;
        }
        if (!vehicle.IsAvailable || !driver.IsAvailable)
        {
            Ui.Warn("The selected vehicle or driver is unavailable.", "Validation Error");
            return;
        }

        saveButton.Enabled = false;
        try
        {
            var request = new AssignmentRequest(vehicle.VehicleId, driver.DriverId, DateOnly.FromDateTime(startDatePicker.Value));
            var result = reassign
                ? await service.ReassignAsync(request, false)
                : await service.AssignAsync(request, false);
            if (result.RequiresConfirmation)
            {
                var warningText = string.Join(Environment.NewLine, result.Warnings ?? []);
                var confirm = Ui.Confirm(warningText + Environment.NewLine + Environment.NewLine + "Continue anyway?", "Expiry Warning");
                if (confirm != DialogResult.Yes)
                {
                    return;
                }
                result = reassign
                    ? await service.ReassignAsync(request, true)
                    : await service.AssignAsync(request, true);
            }
            if (!result.Success)
            {
                Ui.Warn(result.ErrorMessage ?? "The assignment could not be saved.", "Assignment Error");
                return;
            }
            DialogResult = DialogResult.OK;
        }
        catch (ArgumentException ex)
        {
            Ui.Warn(ExceptionHelper.ToFriendlyMessage(ex), "Validation Error");
        }
        catch (InvalidOperationException ex)
        {
            Ui.Warn(ExceptionHelper.ToFriendlyMessage(ex), "Assignment Error");
        }
        catch (Exception ex)
        {
            Ui.Error("The assignment could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Assignment Error");
        }
        finally
        {
            saveButton.Enabled = true;
        }
    }
}
