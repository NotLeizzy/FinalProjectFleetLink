using FinalProjectFleetLink.Forms;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;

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
        BackColor = UiStyles.ContentBackground;
        InitializeControls();
        Load += FuelMonitorControl_Load;
    }

    private void InitializeControls()
    {
        var title = new Label { Text = "Fuel Monitor", Dock = DockStyle.Top, Height = 36, Font = new Font(UiStyles.DefaultFont, FontStyle.Bold), ForeColor = UiStyles.Text };
        var filters = new Panel { Dock = DockStyle.Top, Height = 90 };
        var branchLabel = new Label { Text = "Branch", AutoSize = true, Location = new Point(0, 6) };
        filters.Controls.Add(branchLabel);
        ConfigureCombo(branchComboBox, 50, 2, 150);
        branchComboBox.SelectedIndexChanged += async (_, _) => { if (!loading) await LoadVehiclesAndDataAsync(); };
        filters.Controls.Add(branchComboBox);
        if (!Session.IsHeadOffice)
        {
            branchLabel.Visible = false;
            branchComboBox.Visible = false;
        }
        AddLabel(filters, "Vehicle", 215, 6);
        ConfigureCombo(vehicleComboBox, 270, 2, 130);
        vehicleComboBox.SelectedIndexChanged += async (_, _) => { if (!loading) await LoadTripsAndDataAsync(); };
        filters.Controls.Add(vehicleComboBox);
        AddLabel(filters, "Trip", 415, 6);
        ConfigureCombo(tripComboBox, 450, 2, 150);
        filters.Controls.Add(tripComboBox);
        AddLabel(filters, "From", 615, 6); ConfigureDatePicker(fromPicker, new Point(655, 2), DateTime.Today.AddDays(-30)); filters.Controls.Add(fromPicker);
        AddLabel(filters, "To", 770, 6); ConfigureDatePicker(toPicker, new Point(800, 2), DateTime.Today); filters.Controls.Add(toPicker);
        abnormalOnlyCheckBox.Text = "Abnormal only"; abnormalOnlyCheckBox.AutoSize = true; abnormalOnlyCheckBox.Location = new Point(0, 42); filters.Controls.Add(abnormalOnlyCheckBox);
        applyButton.Text = "Apply"; applyButton.Width = 85; applyButton.Height = 30; applyButton.Location = new Point(120, 38); applyButton.Click += async (_, _) => await LoadDataAsync(); filters.Controls.Add(applyButton);
        ConfigureActionButton(recordButton, "Record Fuel", 215, 38); ConfigureActionButton(editButton, "Edit", 325, 38); ConfigureActionButton(historyButton, "Vehicle History", 435, 38);
        if (Session.CurrentUser is not null && Permissions.GetAccessLevel(Session.CurrentUser.Role, Module.FuelMonitor) == AccessLevel.Full)
        {
            recordButton.Click += RecordButton_Click;
            editButton.Click += EditButton_Click;
            filters.Controls.AddRange([recordButton, editButton]);
        }
        historyButton.Click += HistoryButton_Click;
        filters.Controls.Add(historyButton);
        summaryLabel.Dock = DockStyle.Bottom; summaryLabel.Height = 34; summaryLabel.Padding = new Padding(5); summaryLabel.BackColor = Color.White;
        ConfigureGrid();
        Controls.Add(grid); Controls.Add(summaryLabel); Controls.Add(filters); Controls.Add(title);
    }

    private static void ConfigureCombo(ComboBox combo, int left, int top, int width)
    {
        combo.DropDownStyle = ComboBoxStyle.DropDownList; combo.Width = width; combo.Location = new Point(left, top);
    }

    private static void ConfigureActionButton(Button button, string text, int left, int top)
    {
        button.Text = text; button.Width = text == "Vehicle History" ? 125 : 100; button.Height = 30; button.Location = new Point(left, top);
    }

    private static void AddLabel(Control parent, string text, int left, int top) => parent.Controls.Add(new Label { Text = text, AutoSize = true, Location = new Point(left, top) });
    private static void ConfigureDatePicker(DateTimePicker picker, Point location, DateTime value) { picker.Format = DateTimePickerFormat.Short; picker.Width = 105; picker.Location = location; picker.Value = value; }

    private void ConfigureGrid()
    {
        grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = false; grid.RowHeadersVisible = false; grid.BackgroundColor = Color.White; grid.BorderStyle = BorderStyle.None;
        AddColumn(nameof(FuelMonitorDisplayRow.Date), "Date"); AddColumn(nameof(FuelMonitorDisplayRow.PlateNo), "Vehicle"); AddColumn(nameof(FuelMonitorDisplayRow.Trip), "Trip"); AddColumn(nameof(FuelMonitorDisplayRow.Liters), "Liters"); AddColumn(nameof(FuelMonitorDisplayRow.TotalCost), "Total Cost"); AddColumn(nameof(FuelMonitorDisplayRow.CostPerLiter), "Cost/Liter"); AddColumn(nameof(FuelMonitorDisplayRow.Odometer), "Odometer"); AddColumn(nameof(FuelMonitorDisplayRow.KmPerLiter), "Km/L"); AddColumn(nameof(FuelMonitorDisplayRow.ExpectedKmPerLiter), "Expected Km/L"); AddColumn(nameof(FuelMonitorDisplayRow.Abnormal), "Abnormal"); AddColumn(nameof(FuelMonitorDisplayRow.Branch), "Branch"); AddColumn(nameof(FuelMonitorDisplayRow.RecordedBy), "Recorded By");
        grid.SelectionChanged += (_, _) => UpdateButtons(); grid.CellFormatting += Grid_CellFormatting;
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
        catch (Exception ex) { MessageBox.Show("Fuel monitor filters could not be loaded.\n" + ex.Message, "Fuel Monitor Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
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
        catch (Exception ex) { MessageBox.Show("Fuel data could not be loaded.\n" + ex.Message, "Fuel Monitor Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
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

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e) { if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].DataBoundItem is FuelMonitorDisplayRow row && row.Abnormal == "Yes") e.CellStyle.BackColor = Color.MistyRose; }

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