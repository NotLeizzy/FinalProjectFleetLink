using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Forms;

public sealed class TripShipmentsForm : Form
{
    private readonly TripShipmentService service = new();
    private readonly int tripId;
    private readonly TextBox searchTextBox = new();
    private readonly ComboBox cargoTypeComboBox = new();
    private readonly ListBox assignedList = new();
    private readonly ListBox availableList = new();
    private readonly Label summaryLabel = new();
    private readonly Label cargoRuleLabel = new();
    private readonly Button addButton = new();
    private readonly Button removeButton = new();
    private IReadOnlyList<TripShipmentItem> assigned = [];
    private IReadOnlyList<TripShipmentItem> available = [];
    private bool loading;

    public TripShipmentsForm(int tripId)
    {
        this.tripId = tripId;
        Text = $"Manage Shipments - Trip {tripId}";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(980, 620);
        MinimumSize = new Size(820, 500);
        Font = AppTheme.BodyFont;
        BackColor = AppTheme.PageBackground;
        Padding = new Padding(AppTheme.SpacingLG);
        InitializeControls();
        Load += TripShipmentsForm_Load;
    }

    private void InitializeControls()
    {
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
        var filterFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        filterFlow.Controls.Add(new Label { Text = "Search", AutoSize = true, ForeColor = AppTheme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 8, 4, 4) });
        searchTextBox.Width = 220;
        searchTextBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 4);
        searchTextBox.TextChanged += async (_, _) => await LoadViewAsync();
        filterFlow.Controls.Add(searchTextBox);

        filterFlow.Controls.Add(new Label { Text = "Cargo", AutoSize = true, ForeColor = AppTheme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 8, 4, 4) });
        cargoTypeComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        cargoTypeComboBox.Width = 150;
        cargoTypeComboBox.Margin = new Padding(0, 4, 0, 4);
        cargoTypeComboBox.DataSource = CreateCargoOptions();
        cargoTypeComboBox.DisplayMember = nameof(CargoOption.DisplayName);
        cargoTypeComboBox.SelectedIndexChanged += async (_, _) => await LoadViewAsync();
        filterFlow.Controls.Add(cargoTypeComboBox);
        filterCard.Controls.Add(filterFlow);

        var summarySpacer = new Panel { Dock = DockStyle.Top, Height = AppTheme.SpacingSM, BackColor = Color.Transparent };
        var statusCard = new RoundedCard
        {
            Dock = DockStyle.Top,
            Height = 64,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingLG, AppTheme.SpacingSM, AppTheme.SpacingLG, AppTheme.SpacingSM)
        };
        summaryLabel.Dock = DockStyle.Top;
        summaryLabel.Height = 24;
        summaryLabel.Font = AppTheme.BodyBoldFont;
        summaryLabel.BackColor = Color.Transparent;
        cargoRuleLabel.Dock = DockStyle.Top;
        cargoRuleLabel.Height = 22;
        cargoRuleLabel.Font = AppTheme.BodySmall;
        cargoRuleLabel.BackColor = Color.Transparent;
        statusCard.Controls.Add(cargoRuleLabel);
        statusCard.Controls.Add(summaryLabel);

        ConfigureList(assignedList);
        ConfigureList(availableList);
        var assignedCard = RoundedCard.CreateSection("Shipments on this trip", assignedList);
        var availableCard = RoundedCard.CreateSection("Pending shipments available", availableList);

        var lists = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent,
            Padding = new Padding(0, AppTheme.SpacingMD, 0, 0)
        };
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128));
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            BackColor = Color.Transparent,
            Padding = new Padding(10, 120, 10, 0)
        };
        ConfigureButton(addButton, "Add >>", isPrimary: true);
        ConfigureButton(removeButton, "<< Remove");
        addButton.Click += AddButton_Click;
        removeButton.Click += RemoveButton_Click;
        buttonPanel.Controls.Add(addButton);
        buttonPanel.Controls.Add(removeButton);

        lists.Controls.Add(assignedCard, 0, 0);
        lists.Controls.Add(buttonPanel, 1, 0);
        lists.Controls.Add(availableCard, 2, 0);

        Controls.Add(lists);
        Controls.Add(statusCard);
        Controls.Add(summarySpacer);
        Controls.Add(filterCard);
        ThemeApplier.Apply(this);
    }

    private static void ConfigureList(ListBox list)
    {
        list.Dock = DockStyle.Fill;
        list.DisplayMember = nameof(TripShipmentItem.ReferenceNo);
        list.SelectionMode = SelectionMode.One;
        list.BorderStyle = BorderStyle.FixedSingle;
        list.Font = AppTheme.BodyFont;
    }

    private static void ConfigureButton(Button button, string text, bool isPrimary = false)
    {
        button.Text = text;
        button.Width = 104;
        button.Height = 34;
        button.Margin = new Padding(0, 0, 0, AppTheme.SpacingSM);
        if (isPrimary) button.Tag = "primary";
    }

    private async void TripShipmentsForm_Load(object? sender, EventArgs e)
    {
        cargoTypeComboBox.SelectedIndex = 0;
        await LoadViewAsync();
    }

    private async Task LoadViewAsync()
    {
        if (loading) return;
        loading = true;
        try
        {
            var cargo = cargoTypeComboBox.SelectedItem is CargoOption option ? option.Value : null;
            var view = await service.GetViewAsync(tripId, searchTextBox.Text, cargo);
            assigned = view.AssignedShipments; available = view.AvailableShipments;
            assignedList.DataSource = assigned.ToList(); availableList.DataSource = available.ToList();
            summaryLabel.Text = $"Trip {view.Trip.TripId} | Vehicle: {view.Trip.VehiclePlate} | Total weight: {view.Summary.TotalWeightKg:N2} kg | Capacity: {view.Summary.CapacityKg:N2} kg | Remaining: {view.Summary.RemainingCapacityKg:N2} kg";
            summaryLabel.ForeColor = view.Summary.OverCapacity ? AppTheme.ErrorText : AppTheme.TextPrimary;
            cargoRuleLabel.Text = view.Summary.CargoTypesCompatible ? "Cargo types are compatible with the vehicle." : view.Summary.CargoRuleMessage ?? string.Empty;
            cargoRuleLabel.ForeColor = view.Summary.CargoTypesCompatible ? AppTheme.SuccessText : AppTheme.ErrorText;
            addButton.Enabled = view.Trip.Status == TripStatus.Scheduled;
            removeButton.Enabled = view.Trip.Status == TripStatus.Scheduled;
        }
        catch (Exception ex) { Ui.Error("Trip shipments could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Trip Shipments Error"); }
        finally { loading = false; }
    }

    private async void AddButton_Click(object? sender, EventArgs e)
    {
        if (availableList.SelectedItem is not TripShipmentItem item) return;
        var result = await service.AddAsync(tripId, item.ShipmentId);
        if (!result.Success) Ui.Warn(result.ErrorMessage, "Add Shipment");
        await LoadViewAsync();
    }

    private async void RemoveButton_Click(object? sender, EventArgs e)
    {
        if (assignedList.SelectedItem is not TripShipmentItem item) return;
        var result = await service.RemoveAsync(tripId, item.ShipmentId);
        if (!result.Success) Ui.Warn(result.ErrorMessage, "Remove Shipment");
        await LoadViewAsync();
    }

    private static List<CargoOption> CreateCargoOptions() => new List<CargoOption> { new(null, "All") }
        .Concat(Enum.GetValues<CargoType>().Select(value => new CargoOption(value, EnumDisplay.ToDisplayName(value))))
        .ToList();
    private sealed record CargoOption(CargoType? Value, string DisplayName);
}
