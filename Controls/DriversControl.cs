using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.Forms;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Controls;

public sealed class DriversControl : UserControl
{
    private readonly DriverService driverService = new();
    private readonly DataGridView driversGrid = new();
    private readonly TextBox searchBox = new();
    private readonly ComboBox statusCombo = new();
    private readonly ComboBox branchCombo = new();
    private readonly CheckBox showInactiveCheckBox = new();
    private readonly Button addButton = new();
    private readonly Button editButton = new();
    private readonly Button stateButton = new();
    private readonly Button deleteButton = new();
    private readonly Label scopeLabel = new();
    private bool canEdit;

    public DriversControl()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;
        InitializeControls();
        Load += DriversControl_Load;
    }

    private void InitializeControls()
    {
        // Header
        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 64,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 0, 0, AppTheme.SpacingSM)
        };
        var titleStack = new Panel { Dock = DockStyle.Left, Width = 420, BackColor = Color.Transparent };
        var titleLabel = new Label
        {
            Text = "Drivers",
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        scopeLabel.Dock = DockStyle.Top;
        scopeLabel.Height = 22;
        scopeLabel.Font = AppTheme.BodySmall;
        scopeLabel.ForeColor = AppTheme.TextSecondary;
        scopeLabel.BackColor = Color.Transparent;
        titleStack.Controls.Add(scopeLabel);
        titleStack.Controls.Add(titleLabel);
        headerPanel.Controls.Add(titleStack);

        // Toolbar
        var toolbarPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 0, 0, AppTheme.SpacingSM)
        };

        searchBox.PlaceholderText = "Search name or license…";
        searchBox.Width = 220;
        searchBox.Height = 34;
        searchBox.Margin = new Padding(0, 0, AppTheme.SpacingSM, 0);
        searchBox.TextChanged += async (_, _) => await RefreshAsync();

        statusCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        statusCombo.Width = 140;
        statusCombo.Height = 34;
        statusCombo.Margin = new Padding(0, 0, AppTheme.SpacingSM, 0);
        statusCombo.Items.AddRange(["All Statuses", "Active", "On Trip", "On Leave", "Inactive"]);
        statusCombo.SelectedIndex = 0;
        statusCombo.SelectedIndexChanged += async (_, _) => await RefreshAsync();

        branchCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        branchCombo.Width = 180;
        branchCombo.Height = 34;
        branchCombo.Margin = new Padding(0, 0, AppTheme.SpacingSM, 0);
        branchCombo.SelectedIndexChanged += async (_, _) => await RefreshAsync();

        showInactiveCheckBox.Text = "Show inactive";
        showInactiveCheckBox.AutoSize = true;
        showInactiveCheckBox.Margin = new Padding(0, 7, AppTheme.SpacingMD, 0);
        showInactiveCheckBox.CheckedChanged += async (_, _) => await RefreshAsync();

        addButton.Text = $"{Icons.Add} Add";
        addButton.Tag = "primary";
        editButton.Text = $"{Icons.Edit} Edit";
        stateButton.Text = "Deactivate";
        deleteButton.Text = $"{Icons.Delete} Delete";
        foreach (var btn in new[] { addButton, editButton, stateButton, deleteButton })
        {
            btn.Width = 108;
            btn.Height = 34;
            btn.Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0);
        }
        addButton.Click += AddButton_Click;
        editButton.Click += EditButton_Click;
        stateButton.Click += StateButton_Click;
        deleteButton.Click += DeleteButton_Click;

        toolbarPanel.Controls.AddRange([
            searchBox, statusCombo, branchCombo, showInactiveCheckBox,
            editButton, stateButton, deleteButton, addButton
        ]);

        // Grid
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
        gridCard.Controls.Add(driversGrid);

        Controls.Add(gridCard);
        Controls.Add(toolbarPanel);
        Controls.Add(headerPanel);
    }

    private void ConfigureGrid()
    {
        driversGrid.Dock = DockStyle.Fill;
        driversGrid.ReadOnly = true;
        driversGrid.AllowUserToAddRows = false;
        driversGrid.AllowUserToDeleteRows = false;
        driversGrid.AllowUserToResizeRows = false;
        driversGrid.AutoGenerateColumns = false;
        driversGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        driversGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        driversGrid.MultiSelect = false;
        driversGrid.RowHeadersVisible = false;
        driversGrid.BackgroundColor = Color.White;
        driversGrid.BorderStyle = BorderStyle.None;
        driversGrid.CellDoubleClick += (_, _) => EditSelectedDriver();
        driversGrid.SelectionChanged += (_, _) => UpdateActionButtons();

        AddCol("FullName", "Full Name");
        AddCol("LicenseNo", "License No.");
        AddCol("LicenseExpiry", "License Expiry");
        AddCol("ContactNo", "Contact");
        AddCol("StatusName", "Status");
        AddCol("BranchName", "Branch");
        driversGrid.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "DriverId", DataPropertyName = "DriverId", Visible = false });
        driversGrid.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "StatusCode", DataPropertyName = "StatusCode", Visible = false });
        driversGrid.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "BranchId", DataPropertyName = "BranchId", Visible = false });
    }

    private void AddCol(string prop, string header)
    {
        driversGrid.Columns.Add(new DataGridViewTextBoxColumn
            { Name = prop, HeaderText = header, DataPropertyName = prop });
    }

    // ── Load & Refresh ──────────────────────────────────────────────────

    private async void DriversControl_Load(object? sender, EventArgs e)
    {
        var user = Session.CurrentUser!;
        canEdit = Permissions.GetAccessLevel(user.Role, Module.Drivers) == AccessLevel.Full;
        scopeLabel.Text = Session.IsHeadOffice
            ? "All branches"
            : $"Branch scope | {user.FullName}";

        addButton.Visible = canEdit;
        editButton.Visible = canEdit;
        stateButton.Visible = canEdit;
        deleteButton.Visible = canEdit;

        await LoadBranchComboAsync();
        await RefreshAsync();
    }

    private async Task LoadBranchComboAsync()
    {
        try
        {
            var branches = await driverService.GetActiveBranchesAsync();
            branchCombo.Items.Clear();
            branchCombo.Items.Add(new BranchComboItem(0, "All Branches"));
            foreach (var b in branches)
                branchCombo.Items.Add(new BranchComboItem(b.BranchId, $"{b.BranchCode} – {b.BranchName}"));
            branchCombo.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            Ui.Error("Branches could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Load Error");
        }
    }

    private async Task RefreshAsync()
    {
        if (IsDisposed || !IsHandleCreated) return;
        try
        {
            DriverStatus? statusFilter = statusCombo.SelectedIndex switch
            {
                1 => DriverStatus.Active,
                2 => DriverStatus.OnTrip,
                3 => DriverStatus.OnLeave,
                4 => DriverStatus.Inactive,
                _ => null
            };

            int? branchFilter = branchCombo.SelectedItem is BranchComboItem { Id: > 0 } bi
                ? bi.Id : null;

            bool includeInactive = showInactiveCheckBox.Checked || statusFilter == DriverStatus.Inactive;

            var list = await driverService.GetDriversAsync(
                searchBox.Text, statusFilter, branchFilter, includeInactive);

            driversGrid.DataSource = list.Select(d => new
            {
                d.DriverId,
                d.BranchId,
                d.FullName,
                d.LicenseNo,
                LicenseExpiry = d.LicenseExpiry.ToString("yyyy-MM-dd"),
                ContactNo = d.ContactNo ?? "",
                d.StatusName,
                d.StatusCode,
                d.BranchName
            }).ToList();

            UpdateActionButtons();
        }
        catch (Exception ex)
        {
            Ui.Error("Drivers could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Load Error");
        }
    }

    private void UpdateActionButtons()
    {
        var sel = GetSelectedDriver();
        editButton.Enabled = canEdit && sel is not null;
        stateButton.Enabled = canEdit && sel is not null;
        deleteButton.Enabled = canEdit && sel is not null;
        if (sel is not null)
        {
            stateButton.Text = sel.StatusCode == (int)DriverStatus.Inactive
                ? "Activate" : "Deactivate";
        }
    }

    // ── CRUD handlers ───────────────────────────────────────────────────

    private async void AddButton_Click(object? sender, EventArgs e)
    {
        using var form = new DriverForm(driverService);
        if (form.ShowDialog(this) == DialogResult.OK)
            await RefreshAsync();
    }

    private async void EditButton_Click(object? sender, EventArgs e) => await EditSelectedDriver();

    private async Task EditSelectedDriver()
    {
        var sel = GetSelectedDriver();
        if (!canEdit || sel is null) return;
        using var form = new DriverForm(driverService, sel);
        if (form.ShowDialog(this) == DialogResult.OK)
            await RefreshAsync();
    }

    private async void StateButton_Click(object? sender, EventArgs e)
    {
        var sel = GetSelectedDriver();
        if (!canEdit || sel is null) return;
        try
        {
            if (sel.StatusCode == (int)DriverStatus.Inactive)
            {
                if (Ui.Confirm($"Activate driver {sel.FullName}?", "Confirm Activation") != DialogResult.Yes) return;
                await driverService.ActivateAsync(sel.DriverId);
            }
            else
            {
                if (Ui.Confirm($"Deactivate driver {sel.FullName}?", "Confirm Deactivation") != DialogResult.Yes) return;
                var err = await driverService.DeactivateAsync(sel.DriverId);
                if (err is not null) { Ui.Warn(err, "Driver Action"); return; }
            }
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Ui.Error("Status change failed.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Driver Action Error");
        }
    }

    private async void DeleteButton_Click(object? sender, EventArgs e)
    {
        var sel = GetSelectedDriver();
        if (!canEdit || sel is null) return;
        if (Ui.Confirm($"Delete driver {sel.FullName}?", "Confirm Delete") != DialogResult.Yes) return;
        try
        {
            var msg = await driverService.DeleteAsync(sel.DriverId);
            if (msg is not null) Ui.Info(msg, "Driver Deleted");
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Ui.Error("Delete failed.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Delete Error");
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────

    private SelectedDriver? GetSelectedDriver()
    {
        if (driversGrid.CurrentRow?.DataBoundItem is null) return null;
        var row = driversGrid.CurrentRow;
        return new SelectedDriver(
            Convert.ToInt32(row.Cells["DriverId"].Value),
            Convert.ToInt32(row.Cells["BranchId"].Value),
            Convert.ToString(row.Cells["FullName"].Value) ?? "",
            Convert.ToString(row.Cells["LicenseNo"].Value) ?? "",
            Convert.ToString(row.Cells["LicenseExpiry"].Value) ?? "",
            Convert.ToString(row.Cells["ContactNo"].Value),
            Convert.ToInt32(row.Cells["StatusCode"].Value));
    }

    private sealed record SelectedDriver(
        int DriverId, int BranchId, string FullName,
        string LicenseNo, string LicenseExpiry,
        string? ContactNo, int StatusCode);

    private sealed record BranchComboItem(int Id, string Display)
    {
        public override string ToString() => Display;
    }
}
