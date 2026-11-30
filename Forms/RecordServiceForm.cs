using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Forms;

public sealed class RecordServiceForm : Form
{
    private readonly DateTimePicker completedDatePicker = new();
    private readonly NumericUpDown odometerInput = new();
    private readonly NumericUpDown costInput = new();
    private readonly TextBox notesTextBox = new();
    private readonly MaintenanceListItem item;

    public ServiceRecordRequest Request => new(
        DateOnly.FromDateTime(completedDatePicker.Value.Date),
        decimal.ToInt32(odometerInput.Value),
        costInput.Value,
        notesTextBox.Text);

    public bool ConfirmedBackDatedOdometer { get; private set; }

    public RecordServiceForm(MaintenanceListItem item)
    {
        this.item = item;
        Text = "Record Service";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(540, 380);
        Font = AppTheme.BodyFont;
        BackColor = AppTheme.PageBackground;
        Padding = new Padding(AppTheme.SpacingLG);
        InitializeControls();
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
            Text = $"Record service - {item.PlateNo}",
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
            RowCount = 5,
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 185));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(layout, 0, "Completed date", completedDatePicker);
        completedDatePicker.Format = DateTimePickerFormat.Short;
        completedDatePicker.Value = DateTime.Today;
        completedDatePicker.MaxDate = DateTime.Today;
        AddRow(layout, 1, "Odometer at service", odometerInput);
        odometerInput.Minimum = 0;
        odometerInput.Maximum = 999999999;
        odometerInput.Value = item.CurrentOdometer;
        AddRow(layout, 2, "Cost (optional)", costInput);
        costInput.DecimalPlaces = 2;
        costInput.Minimum = 0;
        costInput.Maximum = 999999999;
        costInput.Increment = 0.01M;
        AddRow(layout, 3, "Notes (optional)", notesTextBox);
        notesTextBox.Multiline = true;
        notesTextBox.ScrollBars = ScrollBars.Vertical;
        notesTextBox.MaxLength = 500;
        notesTextBox.Height = 75;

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
        var saveButton = new Button { Text = "Save", Tag = "primary", Width = 104, Height = 34, Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0) };
        var cancelButton = new Button { Text = "Cancel", Width = 104, Height = 34, DialogResult = DialogResult.Cancel };
        saveButton.Click += SaveButton_Click;
        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(cancelButton);
        layout.Controls.Add(buttons, 0, 4);
        layout.SetColumnSpan(buttons, 2);

        card.Controls.Add(layout);
        card.Controls.Add(title);
        Controls.Add(card);
        AcceptButton = saveButton;
        CancelButton = cancelButton;
        ThemeApplier.Apply(this);
    }

    private static void AddRow(TableLayoutPanel layout, int row, string label, Control control)
    {
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, row == 3 ? 90 : 46));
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

    private void SaveButton_Click(object? sender, EventArgs e)
    {
        if (completedDatePicker.Value.Date > DateTime.Today)
        {
            Ui.Warn("Completed date cannot be in the future.", "Record Service");
            return;
        }
        if (odometerInput.Value < 0)
        {
            Ui.Warn("Odometer at service is required and must be 0 or greater.", "Record Service");
            return;
        }
        if (notesTextBox.Text.Length > 500)
        {
            Ui.Warn("Notes cannot exceed 500 characters.", "Record Service");
            return;
        }
        if (odometerInput.Value < item.CurrentOdometer)
        {
            var answer = Ui.Confirm($"The odometer at service is below the vehicle's current odometer ({item.CurrentOdometer:N0}). This record looks back-dated. Continue?", "Confirm back-dated odometer");
            if (answer != DialogResult.Yes)
            {
                return;
            }
            ConfirmedBackDatedOdometer = true;
        }
        DialogResult = DialogResult.OK;
    }
}
