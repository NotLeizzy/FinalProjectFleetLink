using FinalProjectFleetLink.Forms;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Controls;

public sealed class TripsControl : UserControl
{
    private readonly TripService service = new();
    private readonly TripStatusService statusService = new();
    private readonly LookupService lookupService = new();
    private readonly ComboBox statusComboBox = new();
    private readonly DateTimePicker fromPicker = new();
    private readonly DateTimePicker toPicker = new();
    private readonly ComboBox vehicleComboBox = new();
    private readonly ComboBox branchComboBox = new();
    private readonly CheckBox completedCancelledCheckBox = new();
    private readonly DataGridView grid = new();
    private readonly Button applyButton = new();
    private readonly Button newButton = new();
    private readonly Button editButton = new();
    private readonly Button cancelButton = new();
    private readonly Button manageShipmentsButton = new();
    private readonly Button dispatchButton = new();
    private readonly Button updateStatusButton = new();
    private readonly RichTextBox detailsBox = new();
    private bool loading;

    public TripsControl()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;
        InitializeControls();
        Load += TripsControl_Load;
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
            Text = "Trips",
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        var subtitle = new Label
        {
            Text = "Schedule trips, manage shipment loads, dispatch, and update trip progress.",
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

        AddLabel(filters, "Status");
        ConfigureEnumFilter(statusComboBox, CreateAll<TripStatus>());
        filters.Controls.Add(statusComboBox);

        AddLabel(filters, "From");
        ConfigureDate(fromPicker, DateTime.Today);
        filters.Controls.Add(fromPicker);

        AddLabel(filters, "To");
        ConfigureDate(toPicker, DateTime.Today);
        filters.Controls.Add(toPicker);

        AddLabel(filters, "Vehicle");
        vehicleComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        vehicleComboBox.Width = 135;
        vehicleComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        filters.Controls.Add(vehicleComboBox);

        AddLabel(filters, "Branch");
        branchComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        branchComboBox.Width = 145;
        branchComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        filters.Controls.Add(branchComboBox);

        completedCancelledCheckBox.Text = "Show completed/cancelled";
        completedCancelledCheckBox.AutoSize = true;
        completedCancelledCheckBox.Margin = new Padding(0, 8, AppTheme.SpacingMD, 6);
        filters.Controls.Add(completedCancelledCheckBox);

        ConfigureButton(applyButton, "Apply", 88);
        ConfigureButton(newButton, $"{Icons.Add} New Trip", 108, isPrimary: true);
        ConfigureButton(editButton, $"{Icons.Edit} Edit", 92);
        ConfigureButton(cancelButton, "Cancel Trip", 110);
        ConfigureButton(manageShipmentsButton, $"{Icons.Shipments} Manage Shipments", 154);
        ConfigureButton(dispatchButton, $"{Icons.Dispatch} Dispatch", 108);
        ConfigureButton(updateStatusButton, "Update Status", 122);
        filters.Controls.AddRange([applyButton, newButton, editButton, cancelButton, manageShipmentsButton, dispatchButton, updateStatusButton]);

        applyButton.Click += async (_, _) => await LoadTripsAsync();
        newButton.Click += NewButton_Click;
        editButton.Click += EditButton_Click;
        cancelButton.Click += CancelButton_Click;
        manageShipmentsButton.Click += ManageShipmentsButton_Click;
        dispatchButton.Click += DispatchButton_Click;
        updateStatusButton.Click += UpdateStatusButton_Click;

        filterCard.Controls.Add(filters);

        var topSpacer = new Panel { Dock = DockStyle.Top, Height = AppTheme.SpacingMD, BackColor = Color.Transparent };
        var bottomSpacer = new Panel { Dock = DockStyle.Bottom, Height = AppTheme.SpacingMD, BackColor = Color.Transparent };

        ConfigureGrid();
        ConfigureDetails();
        grid.SelectionChanged += async (_, _) => await LoadSelectedDetailsAsync();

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

        var detailsCard = RoundedCard.CreateSection("Trip details", detailsBox);
        detailsCard.Dock = DockStyle.Bottom;
        detailsCard.Height = 225;

        Controls.Add(gridCard);
        Controls.Add(bottomSpacer);
        Controls.Add(detailsCard);
        Controls.Add(topSpacer);
        Controls.Add(filterCard);
        Controls.Add(headerPanel);
    }

    private async void TripsControl_Load(object? sender, EventArgs e)
    {
        try
        {
            loading = true;
            var branches = await lookupService.GetActiveBranchesAsync();
            branchComboBox.DataSource = branches.Select(item => new BranchOption(item.BranchId, item.BranchName)).Prepend(new BranchOption(null, "All branches")).ToList();
            branchComboBox.DisplayMember = nameof(BranchOption.DisplayName);
            branchComboBox.ValueMember = nameof(BranchOption.BranchId);
            var vehicles = await lookupService.GetAvailableVehiclesAsync(Session.IsHeadOffice ? null : Session.CurrentUser!.BranchId);
            vehicleComboBox.DataSource = vehicles.Select(item => new VehicleOption(item.VehicleId, item.PlateNo)).Prepend(new VehicleOption(null, "All vehicles")).ToList();
            vehicleComboBox.DisplayMember = nameof(VehicleOption.DisplayName);
            vehicleComboBox.ValueMember = nameof(VehicleOption.VehicleId);
            await LoadTripsAsync();
        }
        catch (Exception ex) { Ui.Error("Trip filters could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Trip Error"); }
        finally { loading = false; }
    }

    private async Task LoadTripsAsync()
    {
        if (loading || branchComboBox.SelectedItem is not BranchOption branch || vehicleComboBox.SelectedItem is not VehicleOption vehicle) return;
        TripStatus? status = statusComboBox.SelectedItem is EnumOption<TripStatus> option
            && statusComboBox.SelectedIndex > 0
            ? option.Value
            : null;
        applyButton.Enabled = false;
        try { var rows = await service.GetTripsAsync(status, fromPicker.Value.Date, toPicker.Value.Date, vehicle.VehicleId, branch.BranchId, completedCancelledCheckBox.Checked); grid.DataSource = rows.Select(row => new TripDisplayRow(row)).ToList(); await LoadSelectedDetailsAsync(); }
        catch (Exception ex) { Ui.Error("Trips could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Trip Error"); }
        finally { applyButton.Enabled = true; }
    }

    private async void UpdateStatusButton_Click(object? sender, EventArgs e)
    {
        if (grid.CurrentRow?.DataBoundItem is not TripDisplayRow row
            || (row.Status != TripStatus.Dispatched && row.Status != TripStatus.InTransit))
        {
            return;
        }
        using var form = new TripStatusForm(row.TripId, row.Status);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadTripsAsync();
        }
    }

    private async Task LoadSelectedDetailsAsync()
    {
        if (grid.CurrentRow?.DataBoundItem is not TripDisplayRow row)
        {
            detailsBox.Clear();
            updateStatusButton.Enabled = false;
            return;
        }
        try
        {
            var details = await statusService.GetDetailsAsync(row.TripId);
            if (details is null)
            {
                detailsBox.Text = "Trip details are unavailable.";
                updateStatusButton.Enabled = false;
                return;
            }
            detailsBox.Text = FormatDetails(details);
            updateStatusButton.Enabled = details.Status is TripStatus.Dispatched or TripStatus.InTransit;
        }
        catch (Exception ex)
        {
            detailsBox.Text = "Trip details could not be loaded.\r\n" + ExceptionHelper.ToFriendlyMessage(ex);
            updateStatusButton.Enabled = false;
        }
    }

    private void ConfigureDetails()
    {
        detailsBox.Dock = DockStyle.Fill;
        detailsBox.ReadOnly = true;
        detailsBox.BackColor = AppTheme.SurfaceBackground;
        detailsBox.ForeColor = AppTheme.TextPrimary;
        detailsBox.BorderStyle = BorderStyle.None;
        detailsBox.Font = AppTheme.BodyFont;
        detailsBox.ScrollBars = RichTextBoxScrollBars.Vertical;
    }

    private static string FormatDetails(TripDetails details)
    {
        var text = $"Trip details - Trip {details.TripId}\r\n"
            + $"Status: {EnumDisplay.ToDisplayName(details.Status)}\r\n"
            + $"Planned departure: {details.PlannedDeparture:yyyy-MM-dd HH:mm}    Planned arrival: {details.PlannedArrival:yyyy-MM-dd HH:mm}\r\n"
            + $"Actual departure: {FormatDate(details.ActualDeparture)}    Actual arrival: {FormatDate(details.ActualArrival)}    Distance: {(details.DistanceKm.HasValue ? $"{details.DistanceKm:N2} km" : "Not recorded")}\r\n"
            + $"Vehicle: {details.VehiclePlate}    Driver: {details.DriverName}\r\n\r\nShipments ({details.Shipments.Count}):\r\n";
        text += details.Shipments.Count == 0
            ? "  None\r\n"
            : string.Join("\r\n", details.Shipments.Select(shipment => $"  {shipment.ReferenceNo} | {shipment.CargoType} | {shipment.WeightKg:N2} kg | {shipment.Status}")) + "\r\n";
        text += "\r\nDispatch:\r\n";
        text += details.DispatchUser is null
            ? "  No dispatch record\r\n"
            : $"  Dispatched by: {details.DispatchUser} at {details.DispatchedAt:yyyy-MM-dd HH:mm:ss}\r\n  Check summary: {details.CheckSummary ?? string.Empty}";
        return text;
    }

    private static string FormatDate(DateTime? value) => value?.ToString("yyyy-MM-dd HH:mm") ?? "Not recorded";

    private async void NewButton_Click(object? sender, EventArgs e) { using var form = new TripForm(service); if (form.ShowDialog(this) == DialogResult.OK) await LoadTripsAsync(); }
    private void ManageShipmentsButton_Click(object? sender, EventArgs e)
    {
        if (grid.CurrentRow?.DataBoundItem is not TripDisplayRow row)
        {
            return;
        }
        using var form = new TripShipmentsForm(row.TripId);
        form.ShowDialog(this);
    }
    private async void EditButton_Click(object? sender, EventArgs e) { if (grid.CurrentRow?.DataBoundItem is not TripDisplayRow row || row.Status != TripStatus.Scheduled) return; var item = await service.GetByIdAsync(row.TripId); if (item is null) return; using var form = new TripForm(service, item); if (form.ShowDialog(this) == DialogResult.OK) await LoadTripsAsync(); }
    private async void CancelButton_Click(object? sender, EventArgs e)
    {
        if (grid.CurrentRow?.DataBoundItem is not TripDisplayRow row || (row.Status != TripStatus.Scheduled && row.Status != TripStatus.Dispatched)) return;
        if (Ui.Confirm("Cancel the selected trip? Shipments will return to Pending.", "Confirm Cancellation") != DialogResult.Yes) return;
        var result = await service.CancelAsync(row.TripId); if (!result.Success) Ui.Warn(result.ErrorMessage, "Trip Error"); else await LoadTripsAsync();
    }

    private async void DispatchButton_Click(object? sender, EventArgs e)
    {
        if (grid.CurrentRow?.DataBoundItem is not TripDisplayRow row || row.Status != TripStatus.Scheduled)
        {
            return;
        }
        using var form = new DispatchForm(row.TripId);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadTripsAsync();
        }
    }

    private void ConfigureGrid() { grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = false; grid.RowHeadersVisible = false; grid.BackgroundColor = Color.White; grid.BorderStyle = BorderStyle.None; }
    private static void AddLabel(Control parent, string text) => parent.Controls.Add(new Label { Text = text, AutoSize = true, ForeColor = AppTheme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 8, 4, 6) });
    private static void ConfigureEnumFilter<TEnum>(ComboBox combo, List<EnumOption<TEnum>> options) where TEnum : struct, Enum { combo.DropDownStyle = ComboBoxStyle.DropDownList; combo.Width = 130; combo.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6); combo.DataSource = options; combo.DisplayMember = nameof(EnumOption<TEnum>.DisplayName); }
    private static List<EnumOption<TEnum>> CreateAll<TEnum>() where TEnum : struct, Enum => [new(default, "All"), .. Enum.GetValues<TEnum>().Select(value => new EnumOption<TEnum>(value, EnumDisplay.ToDisplayName(value)))];
    private static void ConfigureDate(DateTimePicker picker, DateTime value) { picker.Format = DateTimePickerFormat.Short; picker.Width = 110; picker.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6); picker.Value = value; }
    private static void ConfigureButton(Button button, string text, int width, bool isPrimary = false) { button.Text = text; button.Width = width; button.Height = 32; button.Margin = new Padding(0, 2, AppTheme.SpacingSM, 2); if (isPrimary) button.Tag = "primary"; }
    private sealed record BranchOption(int? BranchId, string DisplayName); private sealed record VehicleOption(int? VehicleId, string DisplayName);
    private sealed class TripDisplayRow { public int TripId { get; } public string Vehicle { get; } public string Driver { get; } public string Origin { get; } public string Destination { get; } public string Departure { get; } public string Arrival { get; } public string Shipments { get; } public string WeightCapacity { get; } public TripStatus Status { get; } public string OriginBranch { get; } public TripDisplayRow(TripListItem row) { TripId = row.TripId; Vehicle = row.VehiclePlate; Driver = row.DriverName; Origin = row.Origin; Destination = row.Destination; Departure = row.PlannedDeparture.ToString("yyyy-MM-dd HH:mm"); Arrival = row.PlannedArrival.ToString("yyyy-MM-dd HH:mm"); Shipments = row.ShipmentCount.ToString(); WeightCapacity = $"{row.TotalWeightKg:N0} / {row.VehicleCapacityKg:N0} kg"; Status = row.Status; OriginBranch = row.OriginBranch; } }
}
