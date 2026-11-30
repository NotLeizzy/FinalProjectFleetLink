using FinalProjectFleetLink.Forms;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Controls;

public sealed class UsersControl : UserControl
{
    private sealed record RoleFilterOption(Role? Role, string DisplayName);

    private readonly UserService userService = new();
    private readonly TextBox searchTextBox = new();
    private readonly ComboBox roleComboBox = new();
    private readonly ComboBox branchComboBox = new();
    private readonly CheckBox showInactiveCheckBox = new();
    private readonly DataGridView usersGrid = new();
    private readonly Button addButton = new();
    private readonly Button editButton = new();
    private readonly Button stateButton = new();
    private readonly Button resetButton = new();
    private bool canManage;

    public UsersControl()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;
        InitializeControls();
        Load += UsersControl_Load;
    }

    private void InitializeControls()
    {
        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 62,
            BackColor = Color.Transparent
        };
        var title = new Label
        {
            Text = "User Accounts",
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        var subtitle = new Label
        {
            Text = "Manage user accounts, role assignments, and branch access.",
            Dock = DockStyle.Top,
            Height = 22,
            Font = AppTheme.BodySmall,
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent
        };
        headerPanel.Controls.Add(subtitle);
        headerPanel.Controls.Add(title);

        var toolbarCard = new RoundedCard
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingLG, AppTheme.SpacingMD, AppTheme.SpacingLG, AppTheme.SpacingMD),
            Margin = new Padding(0, 0, 0, AppTheme.SpacingMD)
        };

        var toolbarLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        toolbarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var filters = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        searchTextBox.Width = 190;
        searchTextBox.PlaceholderText = "Search email or name";
        searchTextBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 4);
        searchTextBox.TextChanged += async (_, _) => await RefreshAsync();

        roleComboBox.Width = 150;
        roleComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        roleComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 4);
        roleComboBox.SelectedIndexChanged += async (_, _) => await RefreshAsync();

        branchComboBox.Width = 180;
        branchComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        branchComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 4);
        branchComboBox.SelectedIndexChanged += async (_, _) => await RefreshAsync();

        showInactiveCheckBox.Text = "Show inactive";
        showInactiveCheckBox.AutoSize = true;
        showInactiveCheckBox.Margin = new Padding(0, 8, 0, 4);
        showInactiveCheckBox.CheckedChanged += async (_, _) => await RefreshAsync();

        filters.Controls.AddRange([
            new Label { Text = "Search:", AutoSize = true, ForeColor = AppTheme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 8, 4, 4) }, searchTextBox,
            new Label { Text = "Role:", AutoSize = true, ForeColor = AppTheme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 8, 4, 4) }, roleComboBox,
            new Label { Text = "Branch:", AutoSize = true, ForeColor = AppTheme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 8, 4, 4) }, branchComboBox,
            showInactiveCheckBox
        ]);

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(AppTheme.SpacingMD, 2, 0, 2)
        };
        addButton.Text = $"{Icons.Add} Add";
        addButton.Tag = "primary";
        editButton.Text = $"{Icons.Edit} Edit";
        stateButton.Text = "Deactivate";
        resetButton.Text = "Reset Password";
        foreach (var button in new[] { addButton, editButton, stateButton, resetButton })
        {
            button.Width = button == resetButton ? 130 : 96;
            button.Height = 32;
            button.Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0);
        }
        addButton.Click += AddButton_Click;
        editButton.Click += EditButton_Click;
        stateButton.Click += StateButton_Click;
        resetButton.Click += ResetButton_Click;
        buttons.Controls.AddRange([editButton, stateButton, resetButton, addButton]);

        toolbarLayout.Controls.Add(filters, 0, 0);
        toolbarLayout.Controls.Add(buttons, 1, 0);
        toolbarCard.Controls.Add(toolbarLayout);

        var spacer = new Panel { Dock = DockStyle.Top, Height = AppTheme.SpacingMD, BackColor = Color.Transparent };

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
        gridCard.Controls.Add(usersGrid);

        Controls.Add(gridCard);
        Controls.Add(spacer);
        Controls.Add(toolbarCard);
        Controls.Add(headerPanel);
    }

    private void ConfigureGrid()
    {
        usersGrid.Dock = DockStyle.Fill;
        usersGrid.ReadOnly = true;
        usersGrid.AllowUserToAddRows = false;
        usersGrid.AllowUserToDeleteRows = false;
        usersGrid.AutoGenerateColumns = false;
        usersGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        usersGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        usersGrid.MultiSelect = false;
        usersGrid.RowHeadersVisible = false;
        usersGrid.BackgroundColor = Color.White;
        usersGrid.BorderStyle = BorderStyle.None;
        AddColumn("Email", "Email");
        AddColumn("FullName", "Full Name");
        AddColumn("RoleName", "Role");
        AddColumn("BranchName", "Branch");
        AddColumn("ActiveText", "Active");
        AddColumn("CreatedAtText", "Created At");
        usersGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "BranchId", DataPropertyName = "BranchId", Visible = false });
        usersGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "UserId", DataPropertyName = "UserId", Visible = false });
        usersGrid.SelectionChanged += (_, _) => UpdateButtons();
    }

    private void AddColumn(string propertyName, string headerText) => usersGrid.Columns.Add(new DataGridViewTextBoxColumn
    {
        Name = propertyName,
        HeaderText = headerText,
        DataPropertyName = propertyName
    });

    private async void UsersControl_Load(object? sender, EventArgs e)
    {
        canManage = Session.CurrentUser is { Role: Role.Administrator };
        addButton.Visible = canManage;
        editButton.Visible = canManage;
        stateButton.Visible = canManage;
        resetButton.Visible = canManage;
        roleComboBox.DataSource = new List<RoleFilterOption> { new(null, "All roles") }
            .Concat(Enum.GetValues<Role>().Select(role => new RoleFilterOption(role, GetRoleName(role))))
            .ToList();
        roleComboBox.DisplayMember = nameof(RoleFilterOption.DisplayName);
        roleComboBox.ValueMember = nameof(RoleFilterOption.Role);

        var branches = await BranchFilterService.GetOptionsAsync(Module.Users);
        branchComboBox.DataSource = branches.ToList();
        branchComboBox.DisplayMember = nameof(BranchFilterOption.DisplayName);
        branchComboBox.ValueMember = nameof(BranchFilterOption.BranchId);
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (!IsHandleCreated || IsDisposed || roleComboBox.SelectedItem is not RoleFilterOption role
            || branchComboBox.SelectedItem is not BranchFilterOption branch)
        {
            return;
        }
        try
        {
            var users = await userService.GetUsersAsync(
                searchTextBox.Text,
                role.Role,
                branch.BranchId,
                showInactiveCheckBox.Checked);
            usersGrid.DataSource = users.Select(user => new
            {
                user.UserId,
                user.Email,
                user.FullName,
                RoleName = GetRoleName(user.Role),
                user.BranchName,
                ActiveText = user.IsActive ? "Yes" : "No",
                CreatedAtText = user.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                user.BranchId
            }).ToList();
            UpdateButtons();
        }
        catch (Exception ex)
        {
            Ui.Error("Users could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Users Error");
        }
    }

    private void UpdateButtons()
    {
        var selected = GetSelectedUser();
        editButton.Enabled = canManage && selected is not null;
        stateButton.Enabled = canManage && selected is not null;
        resetButton.Enabled = canManage && selected is not null;
        if (selected is not null)
        {
            stateButton.Text = selected.IsActive ? "Deactivate" : "Activate";
        }
    }

    private async void AddButton_Click(object? sender, EventArgs e)
    {
        using var form = new UserForm(userService);
        if (form.ShowDialog(this) == DialogResult.OK) await RefreshAsync();
    }

    private async void EditButton_Click(object? sender, EventArgs e)
    {
        var selected = GetSelectedUser();
        if (selected is null) return;
        using var form = new UserForm(userService, selected);
        if (form.ShowDialog(this) == DialogResult.OK) await RefreshAsync();
    }

    private async void StateButton_Click(object? sender, EventArgs e)
    {
        var selected = GetSelectedUser();
        if (selected is null) return;
        var action = selected.IsActive ? "deactivate" : "activate";
        if (Ui.Confirm($"Do you want to {action} {selected.Email}?", "Confirm Account Change") != DialogResult.Yes) return;
        try
        {
            await userService.SetActiveAsync(selected.UserId, !selected.IsActive);
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Ui.Warn(ExceptionHelper.ToFriendlyMessage(ex), "Account Error");
        }
    }

    private void ResetButton_Click(object? sender, EventArgs e)
    {
        var selected = GetSelectedUser();
        if (selected is null) return;
        using var form = new PasswordResetForm(userService, selected.UserId);
        form.ShowDialog(this);
    }

    private UserListItem? GetSelectedUser()
    {
        if (usersGrid.CurrentRow is null) return null;
        var row = usersGrid.CurrentRow;
        var role = Enum.GetValues<Role>().FirstOrDefault(value => GetRoleName(value) == Convert.ToString(row.Cells["RoleName"].Value));
        return new UserListItem(
            Convert.ToInt32(row.Cells["UserId"].Value),
            Convert.ToString(row.Cells["Email"].Value) ?? string.Empty,
            Convert.ToString(row.Cells["FullName"].Value) ?? string.Empty,
            role,
            row.Cells["BranchId"].Value is null || row.Cells["BranchId"].Value == DBNull.Value
                ? null
                : Convert.ToInt32(row.Cells["BranchId"].Value),
            Convert.ToString(row.Cells["BranchName"].Value) ?? string.Empty,
            string.Equals(Convert.ToString(row.Cells["ActiveText"].Value), "Yes", StringComparison.Ordinal),
            DateTime.Parse(Convert.ToString(row.Cells["CreatedAtText"].Value)!));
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
