using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Forms;

public sealed class TripStatusForm : Form
{
    private readonly TripStatusService service = new();
    private readonly int tripId;
    private readonly Label statusLabel = new();
    private readonly CheckBox distanceCheckBox = new();
    private readonly NumericUpDown distanceInput = new();
    private readonly Button startButton = new();
    private readonly Button completeButton = new();
    private TripStatus status;

    public TripStatusForm(int tripId, TripStatus status)
    {
        this.tripId = tripId;
        this.status = status;
        Text = $"Update Trip Status - Trip {tripId}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(500, 260);
        Font = AppTheme.BodyFont;
        BackColor = AppTheme.PageBackground;
        Padding = new Padding(AppTheme.SpacingLG);
        InitializeControls();
        UpdateActions();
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
            Text = $"Update status for Trip {tripId}",
            Dock = DockStyle.Top,
            Height = 36,
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        statusLabel.Dock = DockStyle.Top;
        statusLabel.Height = 30;
        statusLabel.ForeColor = AppTheme.TextSecondary;
        statusLabel.BackColor = Color.Transparent;

        var distancePanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 48,
            WrapContents = true,
            BackColor = Color.Transparent,
            Padding = new Padding(0, AppTheme.SpacingSM, 0, 0)
        };
        distanceCheckBox.Text = "Enter actual distance (km)";
        distanceCheckBox.AutoSize = true;
        distanceCheckBox.Margin = new Padding(0, 6, AppTheme.SpacingMD, 0);
        distanceCheckBox.CheckedChanged += (_, _) => distanceInput.Enabled = distanceCheckBox.Checked;
        distanceInput.DecimalPlaces = 2;
        distanceInput.Maximum = 999999999;
        distanceInput.Minimum = 0.01M;
        distanceInput.Increment = 0.1M;
        distanceInput.Width = 120;
        distanceInput.Enabled = false;
        distancePanel.Controls.Add(distanceCheckBox);
        distancePanel.Controls.Add(distanceInput);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, AppTheme.SpacingSM, 0, 0)
        };
        ConfigureButton(startButton, "Start Trip", isPrimary: true);
        ConfigureButton(completeButton, "Complete Trip", isPrimary: true);
        var closeButton = new Button { Text = "Close", Width = 96, Height = 34, DialogResult = DialogResult.Cancel };
        startButton.Click += StartButton_Click;
        completeButton.Click += CompleteButton_Click;
        buttons.Controls.Add(completeButton);
        buttons.Controls.Add(startButton);
        buttons.Controls.Add(closeButton);

        card.Controls.Add(buttons);
        card.Controls.Add(distancePanel);
        card.Controls.Add(statusLabel);
        card.Controls.Add(title);
        Controls.Add(card);
        CancelButton = closeButton;
        ThemeApplier.Apply(this);
    }

    private void UpdateActions()
    {
        statusLabel.Text = $"Current status: {EnumDisplay.ToDisplayName(status)}";
        startButton.Visible = status == TripStatus.Dispatched;
        completeButton.Visible = status == TripStatus.InTransit;
        distanceCheckBox.Visible = status == TripStatus.InTransit;
        distanceInput.Visible = status == TripStatus.InTransit;
    }

    private async void StartButton_Click(object? sender, EventArgs e)
    {
        startButton.Enabled = false;
        try
        {
            var result = await service.StartAsync(tripId);
            if (!result.Success)
            {
                Ui.Warn(result.ErrorMessage, "Trip Status");
                return;
            }
            Ui.Info("The trip is now In Transit.", "Trip Status");
            DialogResult = DialogResult.OK;
        }
        finally
        {
            startButton.Enabled = true;
        }
    }

    private async void CompleteButton_Click(object? sender, EventArgs e)
    {
        completeButton.Enabled = false;
        try
        {
            decimal? distance = distanceCheckBox.Checked ? distanceInput.Value : null;
            var result = await service.CompleteAsync(tripId, distance);
            if (!result.Success)
            {
                Ui.Warn(result.ErrorMessage, "Trip Status");
                return;
            }
            Ui.Info("The trip was completed.", "Trip Status");
            DialogResult = DialogResult.OK;
        }
        finally
        {
            completeButton.Enabled = true;
        }
    }

    private static void ConfigureButton(Button button, string text, bool isPrimary = false)
    {
        button.Text = text;
        button.Width = 122;
        button.Height = 34;
        button.Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0);
        if (isPrimary) button.Tag = "primary";
    }
}
