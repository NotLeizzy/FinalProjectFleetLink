using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Forms;

public sealed class DriverForm : Form
{
    private readonly DriverService driverService;
    private int? driverId;

    private readonly TextBox nameTextBox = new();
    private readonly TextBox licenseTextBox = new();
    private readonly DateTimePicker licenseExpiryPicker = new();
    private readonly TextBox contactTextBox = new();
    private readonly ComboBox branchCombo = new();
    private readonly ComboBox statusCombo = new();
    private readonly Button saveButton = new();
    private readonly Button cancelButton = new();

    public DriverForm(DriverService driverService, object? existing = null)
    {
        this.driverService = driverService;
        InitializeForm(existing);
        saveButton.Click += SaveButton_Click;
        cancelButton.Click += (_, _) => DialogResult = DialogResult.Cancel;
        Load += async (_, _) => await LoadBranchesAsync(existing);
    }

    private void InitializeForm(object? existing)
    {
        bool isEdit = existing is not null;
        Text = isEdit ? "Edit Driver" : "Add Driver";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(520, 390);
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
            RowCount = 7,
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 6; i++)
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        nameTextBox.MaxLength = 100;
        licenseTextBox.MaxLength = 30;
        licenseTextBox.CharacterCasing = CharacterCasing.Upper;
        licenseExpiryPicker.Format = DateTimePickerFormat.Short;
        contactTextBox.MaxLength = 20;

        branchCombo.DropDownStyle = ComboBoxStyle.DropDownList;

        statusCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        foreach (DriverStatus ds in Enum.GetValues(typeof(DriverStatus)))
            statusCombo.Items.Add(new EnumItem(ds, DriverService.ToStatusName((int)ds)));
        statusCombo.SelectedIndex = 0;
        statusCombo.Visible = isEdit;

        if (existing is not null)
        {
            var t = existing.GetType();
            driverId = (int?)t.GetProperty("DriverId")?.GetValue(existing);
            nameTextBox.Text = t.GetProperty("FullName")?.GetValue(existing)?.ToString() ?? "";
            licenseTextBox.Text = t.GetProperty("LicenseNo")?.GetValue(existing)?.ToString() ?? "";
            contactTextBox.Text = t.GetProperty("ContactNo")?.GetValue(existing)?.ToString() ?? "";

            var expStr = t.GetProperty("LicenseExpiry")?.GetValue(existing)?.ToString();
            if (DateOnly.TryParse(expStr, out var expDate))
                licenseExpiryPicker.Value = expDate.ToDateTime(TimeOnly.MinValue);

            var statusCode = (int)(t.GetProperty("StatusCode")?.GetValue(existing) ?? 0);
            for (int i = 0; i < statusCombo.Items.Count; i++)
            {
                if (statusCombo.Items[i] is EnumItem ei && (int)ei.Value == statusCode)
                { statusCombo.SelectedIndex = i; break; }
            }
        }

        int row = 0;
        AddField(layout, row++, "Full Name", nameTextBox);
        AddField(layout, row++, "License No.", licenseTextBox);
        AddField(layout, row++, "License Expiry", licenseExpiryPicker);
        AddField(layout, row++, "Contact No.", contactTextBox);
        AddField(layout, row++, "Branch", branchCombo);
        if (isEdit) AddField(layout, row++, "Status", statusCombo);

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
            var branches = await driverService.GetActiveBranchesAsync();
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

            int statusCode = (int)DriverStatus.Active;
            if (driverId.HasValue && statusCombo.SelectedItem is EnumItem ei)
                statusCode = (int)ei.Value;

            var request = new DriverRequest(
                branch.Id,
                nameTextBox.Text,
                licenseTextBox.Text,
                DateOnly.FromDateTime(licenseExpiryPicker.Value),
                contactTextBox.Text,
                statusCode);

            if (driverId.HasValue)
                await driverService.UpdateAsync(driverId.Value, request);
            else
                await driverService.CreateAsync(request);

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
            Ui.Error("The driver could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Save Error");
        }
        finally
        {
            saveButton.Enabled = true;
        }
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

    private sealed record EnumItem(DriverStatus Value, string Display)
    {
        public override string ToString() => Display;
    }

    private sealed record BranchItem(int Id, string Display)
    {
        public override string ToString() => Display;
    }
}
