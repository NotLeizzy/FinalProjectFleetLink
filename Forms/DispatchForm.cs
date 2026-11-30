using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Forms;

public sealed class DispatchForm : Form
{
    private readonly DispatchService service = new();
    private readonly int tripId;
    private readonly DataGridView checksGrid = new();
    private readonly Button recheckButton = new();
    private readonly Button dispatchButton = new();
    private readonly Button closeButton = new();
    private readonly Label summaryLabel = new();
    private IReadOnlyList<CheckResult> checks = [];

    public DispatchForm(int tripId)
    {
        this.tripId = tripId;
        Text = $"Dispatch Trip {tripId}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(880, 480);
        Font = AppTheme.BodyFont;
        BackColor = AppTheme.PageBackground;
        Padding = new Padding(AppTheme.SpacingLG);
        InitializeControls();
        Load += async (_, _) => await LoadChecksAsync();
    }

    private void InitializeControls()
    {
        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 64,
            BackColor = Color.Transparent
        };
        var title = new Label
        {
            Text = $"Dispatch checklist - Trip {tripId}",
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        summaryLabel.Dock = DockStyle.Top;
        summaryLabel.Height = 24;
        summaryLabel.Font = AppTheme.BodyBoldFont;
        summaryLabel.BackColor = Color.Transparent;
        headerPanel.Controls.Add(summaryLabel);
        headerPanel.Controls.Add(title);

        ConfigureGrid();
        var gridCard = new RoundedCard
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingLG)
        };
        gridCard.Controls.Add(checksGrid);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, AppTheme.SpacingMD, 0, 0)
        };
        ConfigureButton(dispatchButton, $"{Icons.Dispatch} Dispatch", isPrimary: true);
        ConfigureButton(recheckButton, $"{Icons.Refresh} Re-check");
        closeButton.Text = "Close";
        closeButton.Width = 96;
        closeButton.Height = 34;
        closeButton.Margin = new Padding(0);
        closeButton.DialogResult = DialogResult.Cancel;
        dispatchButton.Click += DispatchButton_Click;
        recheckButton.Click += async (_, _) => await LoadChecksAsync();
        buttons.Controls.Add(dispatchButton);
        buttons.Controls.Add(recheckButton);
        buttons.Controls.Add(closeButton);

        Controls.Add(gridCard);
        Controls.Add(buttons);
        Controls.Add(headerPanel);
        CancelButton = closeButton;
        ThemeApplier.Apply(this);
    }

    private void ConfigureGrid()
    {
        checksGrid.Dock = DockStyle.Fill;
        checksGrid.ReadOnly = true;
        checksGrid.AllowUserToAddRows = false;
        checksGrid.AllowUserToDeleteRows = false;
        checksGrid.AllowUserToResizeRows = false;
        checksGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        checksGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        checksGrid.MultiSelect = false;
        checksGrid.RowHeadersVisible = false;
        checksGrid.BackgroundColor = Color.White;
        checksGrid.BorderStyle = BorderStyle.None;
        checksGrid.AutoGenerateColumns = false;
        checksGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Result", HeaderText = "Result", DataPropertyName = nameof(CheckDisplayRow.Result), FillWeight = 12 });
        checksGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Code", HeaderText = "Code", DataPropertyName = nameof(CheckDisplayRow.Code), FillWeight = 12 });
        checksGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Check", DataPropertyName = nameof(CheckDisplayRow.Name), FillWeight = 22 });
        checksGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Message", HeaderText = "Message", DataPropertyName = nameof(CheckDisplayRow.Message), FillWeight = 54 });
        checksGrid.CellFormatting += ChecksGrid_CellFormatting;
    }

    private async Task LoadChecksAsync()
    {
        recheckButton.Enabled = false;
        dispatchButton.Enabled = false;
        try
        {
            checks = await service.RunChecksAsync(tripId);
            checksGrid.DataSource = checks.Select(check => new CheckDisplayRow(check)).ToList();
            var passed = checks.Count(check => check.Passed);
            var failed = checks.Count - passed;
            summaryLabel.Text = failed == 0
                ? $"All {passed} checks passed. Dispatch is available."
                : $"{failed} check(s) failed. Resolve the failures before dispatching.";
            summaryLabel.ForeColor = failed == 0 ? AppTheme.SuccessText : AppTheme.ErrorText;
            dispatchButton.Enabled = checks.Count > 0 && failed == 0;
        }
        catch (Exception ex)
        {
            summaryLabel.Text = ExceptionHelper.ToFriendlyMessage(ex);
            summaryLabel.ForeColor = AppTheme.ErrorText;
        }
        finally
        {
            recheckButton.Enabled = true;
        }
    }

    private async void DispatchButton_Click(object? sender, EventArgs e)
    {
        dispatchButton.Enabled = false;
        try
        {
            var result = await service.DispatchAsync(tripId);
            checks = result.Checks;
            if (!result.Success)
            {
                checksGrid.DataSource = checks.Select(check => new CheckDisplayRow(check)).ToList();
                Ui.Warn(result.ErrorMessage ?? "Dispatch failed.", "Dispatch");
                await LoadChecksAsync();
                return;
            }
            Ui.Info("The trip was dispatched successfully.", "Dispatch");
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Ui.Error("The trip could not be dispatched.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Dispatch");
        }
        finally
        {
            dispatchButton.Enabled = checks.Count > 0 && checks.All(check => check.Passed);
        }
    }

    private void ChecksGrid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || checksGrid.Rows[e.RowIndex].DataBoundItem is not CheckDisplayRow row)
        {
            return;
        }
        e.CellStyle.ForeColor = row.Passed ? AppTheme.SuccessText : AppTheme.ErrorText;
        e.CellStyle.BackColor = row.Passed ? AppTheme.SuccessBackground : AppTheme.ErrorBackground;
    }

    private static void ConfigureButton(Button button, string text, bool isPrimary = false)
    {
        button.Text = text;
        button.Width = 112;
        button.Height = 34;
        button.Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0);
        if (isPrimary) button.Tag = "primary";
    }

    private sealed class CheckDisplayRow
    {
        public string Result { get; }
        public string Code { get; }
        public string Name { get; }
        public string Message { get; }
        public bool Passed { get; }

        public CheckDisplayRow(CheckResult check)
        {
            Passed = check.Passed;
            Result = check.Passed ? "✓" : "✗";
            Code = check.Code;
            Name = check.Name;
            Message = check.Message;
        }
    }
}
