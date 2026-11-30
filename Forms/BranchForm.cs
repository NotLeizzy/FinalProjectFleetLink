using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Forms;

public sealed class BranchForm : Form
{
    private readonly BranchService branchService;
    private readonly int? branchId;
    private readonly TextBox codeTextBox = new();
    private readonly TextBox nameTextBox = new();
    private readonly TextBox addressTextBox = new();
    private readonly Button saveButton = new();
    private readonly Button cancelButton = new();

    public BranchForm(BranchService branchService, BranchListItem? branch = null)
    {
        this.branchService = branchService;
        branchId = branch?.BranchId;
        InitializeForm(branch);
        saveButton.Click += SaveButton_Click;
        cancelButton.Click += (_, _) => DialogResult = DialogResult.Cancel;
    }

    private void InitializeForm(BranchListItem? branch)
    {
        Text = branch is null ? "Add Branch" : "Edit Branch";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(520, 310);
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
            RowCount = 4,
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var index = 0; index < 3; index++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        }
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        codeTextBox.CharacterCasing = CharacterCasing.Upper;
        codeTextBox.MaxLength = 10;
        codeTextBox.Text = branch?.BranchCode ?? string.Empty;
        codeTextBox.ReadOnly = branch is not null;

        nameTextBox.MaxLength = 100;
        nameTextBox.Text = branch?.BranchName ?? string.Empty;
        addressTextBox.MaxLength = 200;
        addressTextBox.Text = branch?.Address ?? string.Empty;

        AddField(layout, 0, "Branch Code", codeTextBox);
        AddField(layout, 1, "Branch Name", nameTextBox);
        AddField(layout, 2, "Address", addressTextBox);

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
        layout.Controls.Add(buttonPanel, 0, 3);
        layout.SetColumnSpan(buttonPanel, 2);

        card.Controls.Add(layout);
        Controls.Add(card);
        AcceptButton = saveButton;
        CancelButton = cancelButton;
        ThemeApplier.Apply(this);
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
        saveButton.Enabled = false;
        try
        {
            var request = new BranchRequest(
                codeTextBox.Text,
                nameTextBox.Text,
                addressTextBox.Text);

            if (branchId.HasValue)
            {
                await branchService.UpdateAsync(branchId.Value, request);
            }
            else
            {
                await branchService.CreateAsync(request);
            }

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
            Ui.Error("The branch could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Save Error");
        }
        finally
        {
            saveButton.Enabled = true;
        }
    }
}
