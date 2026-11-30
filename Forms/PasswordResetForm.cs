using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Forms;

public sealed class PasswordResetForm : Form
{
    private readonly UserService userService;
    private readonly int userId;
    private readonly TextBox passwordTextBox = new();
    private readonly TextBox confirmPasswordTextBox = new();
    private readonly Button resetButton = new();

    public PasswordResetForm(UserService userService, int userId)
    {
        this.userService = userService;
        this.userId = userId;
        InitializeForm();
        resetButton.Click += ResetButton_Click;
    }

    private void InitializeForm()
    {
        Text = "Reset Password";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(480, 260);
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
            RowCount = 3,
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        passwordTextBox.UseSystemPasswordChar = true;
        confirmPasswordTextBox.UseSystemPasswordChar = true;
        AddField(layout, 0, "New password", passwordTextBox);
        AddField(layout, 1, "Confirm password", confirmPasswordTextBox);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, AppTheme.SpacingSM, 0, 0)
        };
        resetButton.Text = "Reset";
        resetButton.Width = 104;
        resetButton.Height = 34;
        resetButton.Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0);
        var cancelButton = new Button
        {
            Text = "Cancel",
            Width = 104,
            Height = 34,
            DialogResult = DialogResult.Cancel
        };
        buttons.Controls.Add(resetButton);
        buttons.Controls.Add(cancelButton);
        layout.Controls.Add(buttons, 0, 2);
        layout.SetColumnSpan(buttons, 2);

        card.Controls.Add(layout);
        Controls.Add(card);
        AcceptButton = resetButton;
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

    private async void ResetButton_Click(object? sender, EventArgs e)
    {
        if (Ui.Confirm("Reset this user's password?", "Confirm Password Reset") != DialogResult.Yes)
        {
            return;
        }

        resetButton.Enabled = false;
        try
        {
            await userService.ResetPasswordAsync(userId, passwordTextBox.Text, confirmPasswordTextBox.Text);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Ui.Warn(ExceptionHelper.ToFriendlyMessage(ex), "Password Reset Error");
        }
        finally
        {
            resetButton.Enabled = true;
        }
    }
}
