using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.Forms;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Controls;

public sealed class VehiclesControl : UserControl
{
    private readonly VehicleService vehicleService = new();
    private readonly DataGridView vehiclesGrid = new();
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

    public VehiclesControl()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;
        InitializeControls();
        Load += VehiclesControl_Load;
    }

    // ── Layout ──────────────────────────────────────────────────────────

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
            Text = "Vehicles",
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

        // Toolbar row
        var toolbarPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 0, 0, AppTheme.SpacingSM)
        };

        searchBox.PlaceholderText = "Search plate or make/model…";
        searchBox.Width = 220;
        searchBox.Height = 34;
        searchBox.Margin = new Padding(0, 0, AppTheme.SpacingSM, 0);
        searchBox.TextChanged += async (_, _) => await RefreshAsync();

        // Status filter
        statusCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        statusCombo.Width = 150;
        statusCombo.Height = 34;
        statusCombo.Margin = new Padding(0, 0, AppTheme.SpacingSM, 0);
        statusCombo.Items.Add("All Statuses");
        statusCombo.Items.Add("Available");
        statusCombo.Items.Add("On Trip");
        statusCombo.Items.Add("Under Maintenance");
        statusCombo.Items.Add("Inactive");
        statusCombo.SelectedIndex = 0;
        statusCombo.SelectedIndexChanged += async (_, _) => await RefreshAsync();

        // Branch filter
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
        gridCard.Controls.Add(vehiclesGrid);

        Controls.Add(gridCard);
        Controls.Add(toolbarPanel);
        Controls.Add(headerPanel);
    }

    private void ConfigureGrid()
    {
        vehiclesGrid.Dock = DockStyle.Fill;
        vehiclesGrid.ReadOnly = true;
        vehiclesGrid.AllowUserToAddRows = false;
        vehiclesGrid.AllowUserToDeleteRows = false;
        vehiclesGrid.AllowUserToResizeRows = false;
        vehiclesGrid.AutoGenerateColumns = false;
        vehiclesGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        vehiclesGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        vehiclesGrid.MultiSelect = false;
        vehiclesGrid.RowHeadersVisible = false;
        vehiclesGrid.BackgroundColor = Color.White;
        vehiclesGrid.BorderStyle = BorderStyle.None;
        vehiclesGrid.CellDoubleClick += (_, _) => EditSelectedVehicle();
        vehiclesGrid.SelectionChanged += (_, _) => UpdateActionButtons();

        AddCol("PlateNo", "Plate No.");
        AddCol("MakeModel", "Make / Model");
        AddCol("VehicleTypeName", "Type");
        AddCol("StatusName", "Status");
        AddCol("BranchName", "Branch");
        AddCol("CapacityKg", "Capacity (kg)");
        AddCol("ExpectedKmPerLiter", "Km/L");
        AddCol("CurrentOdometer", "Odometer");
        AddCol("RegistrationExpiry", "Reg. Expiry");
        vehiclesGrid.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "VehicleId", DataPropertyName = "VehicleId", Visible = false });
        vehiclesGrid.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "StatusCode", DataPropertyName = "StatusCode", Visible = false });
        vehiclesGrid.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "BranchId", DataPropertyName = "BranchId", Visible = false });
        vehiclesGrid.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "VehicleTypeCode", DataPropertyName = "VehicleTypeCode", Visible = false });
    }

    private void AddCol(string prop, string header)
    {
        vehiclesGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = prop, HeaderText = header, DataPropertyName = prop
        });
    }

    // ── Load & Refresh ──────────────────────────────────────────────────

    private async void VehiclesControl_Load(object? sender, EventArgs e)
    {
        var user = Session.CurrentUser!;
        canEdit = Permissions.GetAccessLevel(user.Role, Module.Vehicles) == AccessLevel.Full;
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
            var branches = await vehicleService.GetActiveBranchesAsync();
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
            VehicleStatus? statusFilter = statusCombo.SelectedIndex switch
            {
                1 => VehicleStatus.Available,
                2 => VehicleStatus.OnTrip,
                3 => VehicleStatus.InMaintenance,
                4 => VehicleStatus.Inactive,
                _ => null
            };

            int? branchFilter = branchCombo.SelectedItem is BranchComboItem { Id: > 0 } bi
                ? bi.Id : null;

            bool includeInactive = showInactiveCheckBox.Checked || statusFilter == VehicleStatus.Inactive;

            var list = await vehicleService.GetVehiclesAsync(
                searchBox.Text, statusFilter, branchFilter, includeInactive);

            vehiclesGrid.DataSource = list.Select(v => new
            {
                v.VehicleId,
                v.BranchId,
                v.PlateNo,
                MakeModel = v.MakeModel ?? "",
                v.VehicleTypeName,
                v.VehicleTypeCode,
                StatusName = v.StatusName,
                v.StatusCode,
                v.BranchName,
                v.CapacityKg,
                v.ExpectedKmPerLiter,
                v.CurrentOdometer,
                RegistrationExpiry = v.RegistrationExpiry.ToString("yyyy-MM-dd")
            }).ToList();

            UpdateActionButtons();
        }
        catch (Exception ex)
        {
            Ui.Error("Vehicles could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Load Error");
        }
    }

    private void UpdateActionButtons()
    {
        var sel = GetSelectedVehicle();
        editButton.Enabled = canEdit && sel is not null;
        stateButton.Enabled = canEdit && sel is not null;
        deleteButton.Enabled = canEdit && sel is not null;
        if (sel is not null)
        {
            stateButton.Text = sel.StatusCode == (int)VehicleStatus.Inactive
                ? "Activate" : "Deactivate";
        }
    }

    // ── CRUD handlers ───────────────────────────────────────────────────

    private async void AddButton_Click(object? sender, EventArgs e)
    {
        using var form = new VehicleForm(vehicleService);
        if (form.ShowDialog(this) == DialogResult.OK)
            await RefreshAsync();
    }

    private async void EditButton_Click(object? sender, EventArgs e) => await EditSelectedVehicle();

    private async Task EditSelectedVehicle()
    {
        var sel = GetSelectedVehicle();
        if (!canEdit || sel is null) return;
        using var form = new VehicleForm(vehicleService, sel);
        if (form.ShowDialog(this) == DialogResult.OK)
            await RefreshAsync();
    }

    private async void StateButton_Click(object? sender, EventArgs e)
    {
        var sel = GetSelectedVehicle();
        if (!canEdit || sel is null) return;
        try
        {
            if (sel.StatusCode == (int)VehicleStatus.Inactive)
            {
                if (Ui.Confirm($"Activate vehicle {sel.PlateNo}?", "Confirm Activation") != DialogResult.Yes) return;
                await vehicleService.ActivateAsync(sel.VehicleId);
            }
            else
            {
                if (Ui.Confirm($"Deactivate vehicle {sel.PlateNo}?", "Confirm Deactivation") != DialogResult.Yes) return;
                var err = await vehicleService.DeactivateAsync(sel.VehicleId);
                if (err is not null) { Ui.Warn(err, "Vehicle Action"); return; }
            }
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Ui.Error("Status change failed.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Vehicle Action Error");
        }
    }

    private async void DeleteButton_Click(object? sender, EventArgs e)
    {
        var sel = GetSelectedVehicle();
        if (!canEdit || sel is null) return;
        if (Ui.Confirm($"Delete vehicle {sel.PlateNo}?", "Confirm Delete") != DialogResult.Yes) return;
        try
        {
            var msg = await vehicleService.DeleteAsync(sel.VehicleId);
            if (msg is not null) Ui.Info(msg, "Vehicle Deleted");
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Ui.Error("Delete failed.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Delete Error");
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────

    private SelectedVehicle? GetSelectedVehicle()
    {
        if (vehiclesGrid.CurrentRow?.DataBoundItem is null) return null;
        var row = vehiclesGrid.CurrentRow;
        return new SelectedVehicle(
            Convert.ToInt32(row.Cells["VehicleId"].Value),
            Convert.ToInt32(row.Cells["BranchId"].Value),
            Convert.ToString(row.Cells["PlateNo"].Value) ?? "",
            Convert.ToInt32(row.Cells["VehicleTypeCode"].Value),
            Convert.ToString(row.Cells["MakeModel"].Value),
            Convert.ToDecimal(row.Cells["CapacityKg"].Value),
            Convert.ToString(row.Cells["RegistrationExpiry"].Value) ?? "",
            Convert.ToDecimal(row.Cells["ExpectedKmPerLiter"].Value),
            Convert.ToInt32(row.Cells["CurrentOdometer"].Value),
            Convert.ToInt32(row.Cells["StatusCode"].Value));
    }

    private sealed record SelectedVehicle(
        int VehicleId, int BranchId, string PlateNo,
        int VehicleTypeCode, string? MakeModel, decimal CapacityKg,
        string RegistrationExpiry, decimal ExpectedKmPerLiter,
        int CurrentOdometer, int StatusCode);

    private sealed record BranchComboItem(int Id, string Display)
    {
        public override string ToString() => Display;
    }
}
