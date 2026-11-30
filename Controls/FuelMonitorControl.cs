using FinalProjectFleetLink.Forms;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Controls;

public sealed class FuelMonitorControl : UserControl
{
    private readonly FuelMonitorService service = new();
    private readonly ComboBox branchComboBox = new();
    private readonly ComboBox vehicleComboBox = new();
    private readonly ComboBox tripComboBox = new();
    private readonly DateTimePicker fromPicker = new();
    private readonly DateTimePicker toPicker = new();
    private readonly CheckBox abnormalOnlyCheckBox = new();
    private readonly Button applyButton = new();
    private readonly Button recordButton = new();
    private readonly Button editButton = new();
    private readonly Button historyButton = new();
    private readonly DataGridView grid = new();
    private readonly Label summaryLabel = new();
    private bool loading;

    public FuelMonitorControl()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;
        InitializeControls();
        Load += FuelMonitorControl_Load;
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
            Text = "Fuel Monitor",
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        var subtitle = new Label
        {
            Text = "Track fuel consumption, abnormal efficiency flags, and vehicle fuel history.",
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

        var branchLabel = CreateFilterLabel("Branch");
        filters.Controls.Add(branchLabel);
        ConfigureCombo(branchComboBox, 150);
        branchComboBox.SelectedIndexChanged += async (_, _) => { if (!loading) await LoadVehiclesAndDataAsync(); };
        filters.Controls.Add(branchComboBox);
        if (!Session.IsHeadOffice)
        {
            branchLabel.Visible = false;
            branchComboBox.Visible = false;
        }

        filters.Controls.Add(CreateFilterLabel("Vehicle"));
        ConfigureCombo(vehicleComboBox, 130);
        vehicleComboBox.SelectedIndexChanged += async (_, _) => { if (!loading) await LoadTripsAndDataAsync(); };
        filters.Controls.Add(vehicleComboBox);

        filters.Controls.Add(CreateFilterLabel("Trip"));
        ConfigureCombo(tripComboBox, 150);
        filters.Controls.Add(tripComboBox);

        filters.Controls.Add(CreateFilterLabel("From"));
        ConfigureDatePicker(fromPicker, DateTime.Today.AddDays(-30));
        filters.Controls.Add(fromPicker);

        filters.Controls.Add(CreateFilterLabel("To"));
        ConfigureDatePicker(toPicker, DateTime.Today);
        filters.Controls.Add(toPicker);

        abnormalOnlyCheckBox.Text = "Abnormal only";
        abnormalOnlyCheckBox.AutoSize = true;
        abnormalOnlyCheckBox.Margin = new Padding(0, 8, AppTheme.SpacingMD, 4);
        filters.Controls.Add(abnormalOnlyCheckBox);

        applyButton.Text = "Apply";
        applyButton.Width = 88;
        applyButton.Height = 32;
        applyButton.Margin = new Padding(0, 2, AppTheme.SpacingSM, 2);
        applyButton.Click += async (_, _) => await LoadDataAsync();
        filters.Controls.Add(applyButton);

        ConfigureActionButton(recordButton, $"{Icons.Add} Record Fuel", isPrimary: true);
        ConfigureActionButton(editButton, $"{Icons.Edit} Edit");
        ConfigureActionButton(historyButton, $"{Icons.Reports} Vehicle History");
        if (Session.CurrentUser is not null && Permissions.GetAccessLevel(Session.CurrentUser.Role, Module.FuelMonitor) == AccessLevel.Full)
        {
            recordButton.Click += RecordButton_Click;
            editButton.Click += EditButton_Click;
            filters.Controls.AddRange([recordButton, editButton]);
        }
        historyButton.Click += HistoryButton_Click;
        filters.Controls.Add(historyButton);
        filterCard.Controls.Add(filters);

        var topSpacer = new Panel { Dock = DockStyle.Top, Height = AppTheme.SpacingMD, BackColor = Color.Transparent };
        var bottomSpacer = new Panel { Dock = DockStyle.Bottom, Height = AppTheme.SpacingMD, BackColor = Color.Transparent };

        var summaryCard = new RoundedCard
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingLG, 0, AppTheme.SpacingLG, 0)
        };
        summaryLabel.Dock = DockStyle.Fill;
        summaryLabel.TextAlign = ContentAlignment.MiddleLeft;
        summaryLabel.Font = AppTheme.BodyBoldFont;
        summaryLabel.ForeColor = AppTheme.TextPrimary;
        summaryLabel.BackColor = Color.Transparent;
        summaryCard.Controls.Add(summaryLabel);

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
        Controls.Add(bottomSpacer);
        Controls.Add(summaryCard);
        Controls.Add(topSpacer);
        Controls.Add(filterCard);
        Controls.Add(headerPanel);
    }

    private static Label CreateFilterLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = AppTheme.TextSecondary,
        BackColor = Color.Transparent,
        Margin = new Padding(0, 8, 4, 6)
    };

    private static void ConfigureCombo(ComboBox combo, int width)
    {
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.Width = width;
        combo.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
    }

    private static void ConfigureActionButton(Button button, string text, bool isPrimary = false)
    {
        button.Text = text;
        button.Width = text.Contains("History") ? 136 : 112;
        button.Height = 32;
        button.Margin = new Padding(0, 2, AppTheme.SpacingSM, 2);
        if (isPrimary) button.Tag = "primary";
    }

    private static void ConfigureDatePicker(DateTimePicker picker, DateTime value)
    {
        picker.Format = DateTimePickerFormat.Short;
        picker.Width = 110;
        picker.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        picker.Value = value;
    }

    private void ConfigureGrid()
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.RowHeadersVisible = false;
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        AddColumn(nameof(FuelMonitorDisplayRow.Date), "Date");
        AddColumn(nameof(FuelMonitorDisplayRow.PlateNo), "Vehicle");
        AddColumn(nameof(FuelMonitorDisplayRow.Trip), "Trip");
        AddColumn(nameof(FuelMonitorDisplayRow.Liters), "Liters");
        AddColumn(nameof(FuelMonitorDisplayRow.TotalCost), "Total Cost");
        AddColumn(nameof(FuelMonitorDisplayRow.CostPerLiter), "Cost/Liter");
        AddColumn(nameof(FuelMonitorDisplayRow.Odometer), "Odometer");
        AddColumn(nameof(FuelMonitorDisplayRow.KmPerLiter), "Km/L");
        AddColumn(nameof(FuelMonitorDisplayRow.ExpectedKmPerLiter), "Expected Km/L");
        AddColumn(nameof(FuelMonitorDisplayRow.Abnormal), "Abnormal");
        AddColumn(nameof(FuelMonitorDisplayRow.Branch), "Branch");
        AddColumn(nameof(FuelMonitorDisplayRow.RecordedBy), "Recorded By");
        grid.SelectionChanged += (_, _) => UpdateButtons();
        grid.CellFormatting += Grid_CellFormatting;
    }

    private void AddColumn(string property, string header) => grid.Columns.Add(new DataGridViewTextBoxColumn { Name = property, HeaderText = header, DataPropertyName = property });

    private async void FuelMonitorControl_Load(object? sender, EventArgs e)
    {
        try
        {
            loading = true;
            var branches = await BranchFilterService.GetOptionsAsync(Module.FuelMonitor);
            branchComboBox.DataSource = branches.ToList(); branchComboBox.DisplayMember = nameof(BranchFilterOption.DisplayName); branchComboBox.ValueMember = nameof(BranchFilterOption.BranchId);
            await LoadVehiclesAndDataAsync();
        }
        catch (Exception ex) { Ui.Error("Fuel monitor filters could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Fuel Monitor Error"); }
        finally { loading = false; }
    }

    private async Task LoadVehiclesAndDataAsync()
    {
        var options = await service.GetVehicleOptionsAsync(GetBranchId());
        var vehicleOptions = options.Select(item => new FuelMonitorVehicleOption(item.VehicleId, item.PlateNo)).ToList();
        vehicleOptions.Insert(0, new FuelMonitorVehicleOption(0, "All vehicles"));
        vehicleComboBox.DataSource = vehicleOptions; vehicleComboBox.DisplayMember = nameof(FuelMonitorVehicleOption.PlateNo); vehicleComboBox.ValueMember = nameof(FuelMonitorVehicleOption.VehicleId);
        await LoadTripsAndDataAsync();
    }

    private async Task LoadTripsAndDataAsync()
    {
        var selected = vehicleComboBox.SelectedItem as FuelMonitorVehicleOption;
        var trips = selected is null or { VehicleId: 0 } ? [] : await service.GetTripFilterOptionsAsync(selected.VehicleId);
        var choices = new[] { new FuelLogTripFilterOption(null, "All trips") }.Concat(trips.Select(item => new FuelLogTripFilterOption(item.TripId, $"Trip {item.TripId}"))).ToList();
        tripComboBox.DataSource = choices; tripComboBox.DisplayMember = nameof(FuelLogTripFilterOption.DisplayName); tripComboBox.ValueMember = nameof(FuelLogTripFilterOption.TripId);
        await LoadDataAsync();
    }

    private async Task LoadDataAsync()
    {
        if (vehicleComboBox.SelectedItem is not FuelMonitorVehicleOption vehicle) return;
        applyButton.Enabled = false;
        try
        {
            var trip = tripComboBox.SelectedItem as FuelLogTripFilterOption;
            var result = await service.GetAsync(GetBranchId(), vehicle.VehicleId == 0 ? null : vehicle.VehicleId, fromPicker.Value.Date, toPicker.Value.Date, abnormalOnlyCheckBox.Checked, trip?.TripId);
            grid.DataSource = result.Rows.Select(row => new FuelMonitorDisplayRow(row)).ToList();
            summaryLabel.Text = $"Total liters: {result.Summary.TotalLiters:N2}    Total cost: ₱{result.Summary.TotalCost:N2}    Average Km/L: {result.Summary.AverageKmPerLiter:0.##}    Abnormal: {result.Summary.AbnormalCount}";
            UpdateButtons();
        }
        catch (Exception ex) { Ui.Error("Fuel data could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Fuel Monitor Error"); }
        finally { applyButton.Enabled = true; }
    }

    private int? GetBranchId() => branchComboBox.SelectedItem is BranchFilterOption option ? option.BranchId : null;
    private FuelMonitorDisplayRow? Selected() => grid.CurrentRow?.DataBoundItem as FuelMonitorDisplayRow;
    private void UpdateButtons() { var row = Selected(); editButton.Enabled = row is not null && row.FuelDate >= DateTime.Now.AddDays(-FuelSettings.MaxEditAgeDays); historyButton.Enabled = row is not null; }

    private async void RecordButton_Click(object? sender, EventArgs e) { using var form = new FuelLogForm(); if (form.ShowDialog(this) == DialogResult.OK) await LoadVehiclesAndDataAsync(); }
    private async void EditButton_Click(object? sender, EventArgs e)
    {
        if (Selected() is not { } row) return;
        var item = await service.GetForEditAsync(row.FuelLogId);
        if (item is null) return;
        using var form = new FuelLogForm(item); if (form.ShowDialog(this) == DialogResult.OK) await LoadVehiclesAndDataAsync();
    }
    private void HistoryButton_Click(object? sender, EventArgs e) { if (Selected() is { } row) using (var form = new VehicleFuelHistoryForm(row.VehicleId, row.PlateNo)) form.ShowDialog(this); }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e) { if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].DataBoundItem is FuelMonitorDisplayRow row && row.Abnormal == "Yes") e.CellStyle.BackColor = AppTheme.ErrorBackground; }

    private sealed record FuelLogTripFilterOption(int? TripId, string DisplayName);

    private sealed class FuelMonitorDisplayRow
    {
        public int FuelLogId { get; }
        public int VehicleId { get; }
        public DateTime FuelDateValue { get; }
        public string Date { get; }
        public string PlateNo { get; }
        public string Trip { get; }
        public string Liters { get; }
        public string TotalCost { get; }
        public string CostPerLiter { get; }
        public string Odometer { get; }
        public string KmPerLiter { get; }
        public string ExpectedKmPerLiter { get; }
        public string Abnormal { get; }
        public string Branch { get; }
        public string RecordedBy { get; }
        public FuelMonitorDisplayRow(FuelMonitorRow row)
        {
            FuelLogId = row.FuelLogId; VehicleId = row.VehicleId; FuelDateValue = row.FuelDate; Date = row.FuelDate.ToString("yyyy-MM-dd HH:mm"); PlateNo = row.PlateNo; Trip = row.TripDisplay; Liters = row.Liters.ToString("0.##"); TotalCost = $"₱{row.TotalCost:N2}"; CostPerLiter = $"₱{row.CostPerLiter:N2}"; Odometer = row.Odometer.ToString("N0"); KmPerLiter = row.KmPerLiter?.ToString("0.##") ?? "-"; ExpectedKmPerLiter = row.ExpectedKmPerLiter.ToString("0.##"); Abnormal = row.IsAbnormal ? "Yes" : "No"; Branch = row.BranchName; RecordedBy = row.RecordedBy;
        }
        public DateTime FuelDate => FuelDateValue;
    }
}
