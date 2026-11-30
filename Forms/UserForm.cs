using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Forms;

public sealed class UserForm : Form
{
    private sealed record RoleOption(Role Role, string DisplayName);
    private sealed record BranchOption(int? BranchId, string DisplayName);

    private readonly UserService userService;
    private readonly UserListItem? existingUser;
    private readonly TextBox emailTextBox = new();
    private readonly TextBox fullNameTextBox = new();
    private readonly ComboBox roleComboBox = new();
    private readonly ComboBox branchComboBox = new();
    private readonly TextBox passwordTextBox = new();
    private readonly TextBox confirmPasswordTextBox = new();
    private readonly Button saveButton = new();

    public UserForm(UserService userService, UserListItem? existingUser = null)
    {
        this.userService = userService;
        this.existingUser = existingUser;
        InitializeForm();
        Load += UserForm_Load;
        saveButton.Click += SaveButton_Click;
    }

    private void InitializeForm()
    {
        Text = existingUser is null ? "Add User" : "Edit User";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(560, existingUser is null ? 440 : 345);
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
            RowCount = existingUser is null ? 7 : 5,
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < layout.RowCount - 1; row++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        }
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        emailTextBox.MaxLength = 100;
        emailTextBox.Text = existingUser?.Email ?? string.Empty;
        emailTextBox.ReadOnly = existingUser is not null;
        fullNameTextBox.MaxLength = 100;
        fullNameTextBox.Text = existingUser?.FullName ?? string.Empty;
        roleComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        branchComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        passwordTextBox.UseSystemPasswordChar = true;
        confirmPasswordTextBox.UseSystemPasswordChar = true;

        AddField(layout, 0, "Email", emailTextBox);
        AddField(layout, 1, "Full name", fullNameTextBox);
        AddField(layout, 2, "Role", roleComboBox);
        AddField(layout, 3, "Branch", branchComboBox);
        if (existingUser is null)
        {
            AddField(layout, 4, "Password", passwordTextBox);
            AddField(layout, 5, "Confirm password", confirmPasswordTextBox);
        }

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
        saveButton.Width = 104;
        saveButton.Height = 34;
        saveButton.Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0);
        var cancelButton = new Button
        {
            Text = "Cancel",
            Width = 104,
            Height = 34,
            DialogResult = DialogResult.Cancel
        };
        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(cancelButton);
        layout.Controls.Add(buttons, 0, layout.RowCount - 1);
        layout.SetColumnSpan(buttons, 2);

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

    private async void UserForm_Load(object? sender, EventArgs e)
    {
        try
        {
            roleComboBox.DataSource = Enum.GetValues<Role>()
                .Select(role => new RoleOption(role, GetRoleName(role)))
                .ToList();
            roleComboBox.DisplayMember = nameof(RoleOption.DisplayName);
            roleComboBox.ValueMember = nameof(RoleOption.Role);

            var branches = await new BranchService().GetActiveBranchesAsync();
            var branchOptions = new List<BranchOption> { new(null, "Head Office (all branches)") };
            branchOptions.AddRange(branches.Select(branch =>
                new BranchOption(branch.BranchId, $"{branch.BranchCode} - {branch.BranchName}")));
            branchComboBox.DataSource = branchOptions;
            branchComboBox.DisplayMember = nameof(BranchOption.DisplayName);
            branchComboBox.ValueMember = nameof(BranchOption.BranchId);

            if (existingUser is not null)
            {
                roleComboBox.SelectedValue = existingUser.Role;
                branchComboBox.SelectedValue = existingUser.BranchId;
            }
        }
        catch (Exception ex)
        {
            Ui.Error("User form data could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "User Error");
        }
    }

    private async void SaveButton_Click(object? sender, EventArgs e)
    {
        if (roleComboBox.SelectedItem is not RoleOption role
            || branchComboBox.SelectedItem is not BranchOption branch)
        {
            Ui.Warn("Select a role and branch option.", "Validation Error");
            return;
        }

        if (branch.BranchId is null && role.Role != Role.Administrator
            && Ui.Confirm("This non-administrator account will be assigned to Head Office and can access all branches. Continue?", "Head Office Assignment") != DialogResult.Yes)
        {
            return;
        }

        saveButton.Enabled = false;
        try
        {
            var request = new UserRequest(
                emailTextBox.Text,
                fullNameTextBox.Text,
                role.Role,
                branch.BranchId,
                existingUser is null ? passwordTextBox.Text : null,
                existingUser is null ? confirmPasswordTextBox.Text : null);
            if (existingUser is null)
            {
                await userService.CreateAsync(request);
            }
            else
            {
                await userService.UpdateAsync(existingUser.UserId, request);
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
            Ui.Error("The user could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Save Error");
        }
        finally
        {
            saveButton.Enabled = true;
        }
    }

    private static string GetRoleName(Role role) => role switch
    {
        Role.Administrator => "Administrator",
        Role.FleetManager => "Fleet Manager",
        Role.Dispatcher => "Dispatcher",
        Role.MaintenanceOfficer => "Maintenance Officer",
        Role.FuelFinanceClerk => "Fuel/Finance Clerk",
        _ => role.ToString()
    };
}
