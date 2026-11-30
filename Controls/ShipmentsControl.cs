using FinalProjectFleetLink.Forms;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Controls;

public sealed class ShipmentsControl : UserControl
{
    private readonly ShipmentService service = new();
    private readonly TextBox searchTextBox = new();
    private readonly ComboBox statusComboBox = new();
    private readonly ComboBox cargoTypeComboBox = new();
    private readonly ComboBox branchComboBox = new();
    private readonly DateTimePicker fromPicker = new();
    private readonly DateTimePicker toPicker = new();
    private readonly DataGridView grid = new();
    private readonly Button addButton = new();
    private readonly Button editButton = new();
    private readonly Button cancelShipmentButton = new();
    private readonly Button applyButton = new();
    private bool loading;

    public ShipmentsControl()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;
        InitializeControls();
        Load += ShipmentsControl_Load;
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
            Text = "Shipments",
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        var subtitle = new Label
        {
            Text = "Create, filter, and manage cargo shipments across branches.",
            Dock = DockStyle.Top,
            Height = 22,
            Font = AppTheme.BodySmall,
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent
        };
        headerPanel.Controls.Add(subtitle);
        headerPanel.Controls.Add(title);

        var filterCard = new RoundedCard
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingLG, AppTheme.SpacingMD, AppTheme.SpacingLG, AppTheme.SpacingMD)
        };

        var filters = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };

        AddLabel(filters, "Search");
        searchTextBox.Width = 180;
        searchTextBox.PlaceholderText = "Reference, cargo, route";
        searchTextBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        filters.Controls.Add(searchTextBox);

        AddLabel(filters, "Status");
        statusComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        statusComboBox.Width = 130;
        statusComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        statusComboBox.DataSource = CreateAllOptionList<ShipmentStatus>();
        statusComboBox.DisplayMember = nameof(EnumFilterOption<ShipmentStatus>.DisplayName);
        filters.Controls.Add(statusComboBox);

        AddLabel(filters, "Cargo");
        cargoTypeComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        cargoTypeComboBox.Width = 130;
        cargoTypeComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        cargoTypeComboBox.DataSource = CreateAllOptionList<CargoType>();
        cargoTypeComboBox.DisplayMember = nameof(EnumFilterOption<CargoType>.DisplayName);
        filters.Controls.Add(cargoTypeComboBox);

        AddLabel(filters, "Branch");
        branchComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        branchComboBox.Width = 150;
        branchComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        filters.Controls.Add(branchComboBox);

        AddLabel(filters, "Created from");
        ConfigureDatePicker(fromPicker, DateTime.Today.AddMonths(-1));
        filters.Controls.Add(fromPicker);

        AddLabel(filters, "to");
        ConfigureDatePicker(toPicker, DateTime.Today);
        filters.Controls.Add(toPicker);

        ConfigureButton(applyButton, "Apply", 88);
        filters.Controls.Add(applyButton);

        ConfigureButton(addButton, $"{Icons.Add} Add", 96, isPrimary: true);
        ConfigureButton(editButton, $"{Icons.Edit} Edit", 96);
        ConfigureButton(cancelShipmentButton, "Cancel Shipment", 140);
        filters.Controls.AddRange([addButton, editButton, cancelShipmentButton]);

        applyButton.Click += async (_, _) => await LoadShipmentsAsync();
        addButton.Click += AddButton_Click;
        editButton.Click += EditButton_Click;
        cancelShipmentButton.Click += CancelShipmentButton_Click;

        filterCard.Controls.Add(filters);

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
        gridCard.Controls.Add(grid);

        Controls.Add(gridCard);
        Controls.Add(spacer);
        Controls.Add(filterCard);
        Controls.Add(headerPanel);
    }

    private static void AddLabel(Control parent, string text) => parent.Controls.Add(new Label
    {
        Text = text,
        AutoSize = true,
        ForeColor = AppTheme.TextSecondary,
        BackColor = Color.Transparent,
        Margin = new Padding(0, 8, 4, 6)
    });

    private static void ConfigureDatePicker(DateTimePicker picker, DateTime value)
    {
        picker.Format = DateTimePickerFormat.Short;
        picker.Width = 110;
        picker.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        picker.Value = value;
    }

    private static void ConfigureButton(Button button, string text, int width, bool isPrimary = false)
    {
        button.Text = text;
        button.Width = width;
        button.Height = 32;
        button.Margin = new Padding(0, 2, AppTheme.SpacingSM, 2);
        if (isPrimary) button.Tag = "primary";
    }

    private void ConfigureGrid()
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.RowHeadersVisible = false;
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.CellFormatting += Grid_CellFormatting;
    }

    private async void ShipmentsControl_Load(object? sender, EventArgs e)
    {
        try
        {
            loading = true;
            var branches = await BranchFilterService.GetOptionsAsync(Module.Shipments);
            branchComboBox.DataSource = branches.ToList();
            branchComboBox.DisplayMember = nameof(BranchFilterOption.DisplayName);
            branchComboBox.ValueMember = nameof(BranchFilterOption.BranchId);
            await LoadShipmentsAsync();
        }
        catch (Exception ex)
        {
            Ui.Error("Shipment filters could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Shipment Error");
        }
        finally
        {
            loading = false;
        }
    }

    private async Task LoadShipmentsAsync()
    {
        if (loading || branchComboBox.SelectedItem is not BranchFilterOption branch)
        {
            return;
        }
        applyButton.Enabled = false;
        try
        {
            var status = statusComboBox.SelectedItem is EnumFilterOption<ShipmentStatus> statusOption
                ? statusOption.Value
                : null;
            var cargo = cargoTypeComboBox.SelectedItem is EnumFilterOption<CargoType> cargoOption
                ? cargoOption.Value
                : null;
            var rows = await service.GetShipmentsAsync(
                searchTextBox.Text,
                status,
                cargo,
                branch.BranchId,
                fromPicker.Value.Date,
                toPicker.Value.Date);
            grid.DataSource = rows.Select(row => new ShipmentDisplayRow(row)).ToList();
        }
        catch (Exception ex)
        {
            Ui.Error("Shipments could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Shipment Error");
        }
        finally
        {
            applyButton.Enabled = true;
        }
    }

    private async void AddButton_Click(object? sender, EventArgs e)
    {
        using var form = new ShipmentForm(service);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadShipmentsAsync();
        }
    }

    private async void EditButton_Click(object? sender, EventArgs e)
    {
        if (grid.CurrentRow?.DataBoundItem is not ShipmentDisplayRow row)
        {
            return;
        }
        if (row.Status != ShipmentStatus.Pending)
        {
            Ui.Warn("Only Pending shipments can be edited.", "Shipment");
            return;
        }
        var shipment = await service.GetByIdAsync(row.ShipmentId);
        if (shipment is null)
        {
            return;
        }
        using var form = new ShipmentForm(service, shipment);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadShipmentsAsync();
        }
    }

    private async void CancelShipmentButton_Click(object? sender, EventArgs e)
    {
        if (grid.CurrentRow?.DataBoundItem is not ShipmentDisplayRow row)
        {
            return;
        }
        if (row.Status != ShipmentStatus.Pending)
        {
            Ui.Warn("Only Pending shipments can be cancelled.", "Shipment");
            return;
        }
        if (Ui.Confirm("Cancel the selected shipment?", "Confirm Cancellation") != DialogResult.Yes)
        {
            return;
        }
        var result = await service.CancelAsync(row.ShipmentId);
        if (!result.Success)
        {
            Ui.Warn(result.ErrorMessage, "Shipment");
            return;
        }
        await LoadShipmentsAsync();
    }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || grid.Columns[e.ColumnIndex].Name != nameof(ShipmentDisplayRow.Status))
        {
            return;
        }
        if (grid.Rows[e.RowIndex].DataBoundItem is ShipmentDisplayRow row)
        {
            e.CellStyle.BackColor = row.Status switch
            {
                ShipmentStatus.Pending => Color.LightYellow,
                ShipmentStatus.Assigned => Color.LightBlue,
                ShipmentStatus.InTransit => Color.LightSalmon,
                ShipmentStatus.Delivered => Color.LightGreen,
                ShipmentStatus.Cancelled => Color.LightGray,
                _ => Color.White
            };
        }
    }

    private static List<EnumFilterOption<TEnum>> CreateAllOptionList<TEnum>()
        where TEnum : struct, Enum
    {
        var options = new List<EnumFilterOption<TEnum>> { new(null, "All") };
        options.AddRange(Enum.GetValues<TEnum>().Select(value => new EnumFilterOption<TEnum>(value, EnumDisplay.ToDisplayName(value))));
        return options;
    }

    private sealed record EnumFilterOption<TEnum>(TEnum? Value, string DisplayName)
        where TEnum : struct, Enum;

    private sealed class ShipmentDisplayRow
    {
        public int ShipmentId { get; }
        public string ReferenceNo { get; }
        public string Description { get; }
        public string Weight { get; }
        public string CargoType { get; }
        public string Origin { get; }
        public string Destination { get; }
        public ShipmentStatus Status { get; }
        public string Trip { get; }
        public string Branch { get; }
        public string Created { get; }

        public ShipmentDisplayRow(ShipmentListItem row)
        {
            ShipmentId = row.ShipmentId;
            ReferenceNo = row.ReferenceNo;
            Description = row.Description;
            Weight = row.WeightKg.ToString("0.##");
            CargoType = EnumDisplay.ToDisplayName(row.CargoType);
            Origin = row.Origin;
            Destination = row.Destination;
            Status = row.Status;
            Trip = row.TripId?.ToString() ?? "-";
            Branch = row.BranchName;
            Created = row.CreatedAt.ToString("yyyy-MM-dd HH:mm");
        }
    }
}
