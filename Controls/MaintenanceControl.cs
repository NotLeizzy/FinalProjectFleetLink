using FinalProjectFleetLink.Forms;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Controls;

public sealed class MaintenanceControl : UserControl
{
    private readonly MaintenanceService service = new();
    private readonly MaintenanceWorkService workService = new();
    private readonly TextBox searchTextBox = new();
    private readonly ComboBox typeComboBox = new();
    private readonly ComboBox statusComboBox = new();
    private readonly ComboBox branchComboBox = new();
    private readonly DateTimePicker fromPicker = new();
    private readonly DateTimePicker toPicker = new();
    private readonly CheckBox dueOnlyCheckBox = new();
    private readonly CheckBox showClosedCheckBox = new();
    private readonly DataGridView grid = new();
    private readonly Button editButton = new();
    private readonly Button cancelButton = new();
    private readonly Button startButton = new();
    private readonly Button recordButton = new();
    private readonly Button historyButton = new();
    private bool loading;

    public MaintenanceControl()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;
        InitializeControls();
        Load += async (_, _) => await LoadAsync();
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
            Text = "Maintenance",
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        var subtitle = new Label
        {
            Text = "Schedule preventive services, track workshop progress, and record completions.",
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

        AddLabel(filters, "Search plate");
        searchTextBox.Width = 140;
        searchTextBox.PlaceholderText = "Plate number";
        searchTextBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        filters.Controls.Add(searchTextBox);

        AddLabel(filters, "Type");
        ConfigureEnumFilter(typeComboBox, CreateAll<MaintenanceType>());
        filters.Controls.Add(typeComboBox);

        AddLabel(filters, "Status");
        ConfigureEnumFilter(statusComboBox, CreateAll<MaintenanceStatus>());
        filters.Controls.Add(statusComboBox);

        AddLabel(filters, "Branch");
        branchComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        branchComboBox.Width = 150;
        branchComboBox.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6);
        filters.Controls.Add(branchComboBox);

        AddLabel(filters, "From");
        ConfigureDate(fromPicker, DateTime.Today.AddMonths(-1));
        filters.Controls.Add(fromPicker);

        AddLabel(filters, "To");
        ConfigureDate(toPicker, DateTime.Today);
        filters.Controls.Add(toPicker);

        dueOnlyCheckBox.Text = "Overdue / due soon only";
        dueOnlyCheckBox.AutoSize = true;
        dueOnlyCheckBox.Margin = new Padding(0, 8, AppTheme.SpacingMD, 6);
        filters.Controls.Add(dueOnlyCheckBox);

        showClosedCheckBox.Text = "Show completed and cancelled";
        showClosedCheckBox.AutoSize = true;
        showClosedCheckBox.Margin = new Padding(0, 8, AppTheme.SpacingMD, 6);
        filters.Controls.Add(showClosedCheckBox);

        var apply = new Button { Text = "Apply", Width = 88, Height = 32, Margin = new Padding(0, 2, AppTheme.SpacingSM, 2) };
        apply.Click += async (_, _) => await LoadAsync();
        filters.Controls.Add(apply);

        var schedule = new Button();
        ConfigureButton(schedule, $"{Icons.Add} Schedule", 110, isPrimary: true);
        ConfigureButton(editButton, $"{Icons.Edit} Edit", 92);
        ConfigureButton(cancelButton, "Cancel", 88);
        ConfigureButton(startButton, "Start Work", 108);
        ConfigureButton(recordButton, $"{Icons.Check} Record Service", 136);
        ConfigureButton(historyButton, $"{Icons.Reports} Vehicle History", 136);
        schedule.Click += Schedule_Click;
        editButton.Click += Edit_Click;
        cancelButton.Click += Cancel_Click;
        startButton.Click += Start_Click;
        recordButton.Click += Record_Click;
        historyButton.Click += History_Click;
        filters.Controls.AddRange([schedule, editButton, cancelButton, startButton, recordButton, historyButton]);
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
        searchTextBox.TextChanged += async (_, _) => { if (!loading) await LoadAsync(); };
        grid.SelectionChanged += (_, _) => UpdateButtons();
    }

    private async Task LoadAsync()
    {
        if (loading) return;
        loading = true;
        try
        {
            var branch = branchComboBox.SelectedItem as BranchFilterOption;
            MaintenanceType? type = typeComboBox.SelectedItem is EnumOption<MaintenanceType> typeOption && typeComboBox.SelectedIndex > 0 ? typeOption.Value : null;
            MaintenanceStatus? status = statusComboBox.SelectedItem is EnumOption<MaintenanceStatus> statusOption && statusComboBox.SelectedIndex > 0 ? statusOption.Value : null;
            var rows = await service.GetMaintenanceAsync(searchTextBox.Text, type, status, branch?.BranchId, DateOnly.FromDateTime(fromPicker.Value), DateOnly.FromDateTime(toPicker.Value), dueOnlyCheckBox.Checked, showClosedCheckBox.Checked);
            grid.DataSource = rows.ToList();
            UpdateButtons();
        }
        catch (Exception ex) { Ui.Error("Maintenance could not be loaded.\n" + ex.Message, "Maintenance"); }
        finally { loading = false; }
    }

    private async void Schedule_Click(object? sender, EventArgs e) { using var form = new MaintenanceForm(); if (form.ShowDialog(this) == DialogResult.OK) await LoadAsync(); }
    private async void Edit_Click(object? sender, EventArgs e) { if (Selected() is not { Status: MaintenanceStatus.Scheduled } item) return; using var form = new MaintenanceForm(item); if (form.ShowDialog(this) == DialogResult.OK) await LoadAsync(); }
    private async void Cancel_Click(object? sender, EventArgs e)
    {
        if (Selected() is not { Status: MaintenanceStatus.Scheduled or MaintenanceStatus.InProgress } item) return;
        var reason = Prompt("Cancellation reason", "Enter the cancellation reason:");
        if (string.IsNullOrWhiteSpace(reason)) return;
        if (Ui.Confirm("Cancel this maintenance record?", "Confirm cancellation") != DialogResult.Yes) return;
        var result = await service.CancelAsync(item.MaintenanceId, reason); ShowResult(result); if (result.Success) await LoadAsync();
    }
    private async void Start_Click(object? sender, EventArgs e)
    {
        if (Selected() is not { Status: MaintenanceStatus.Scheduled } item) return;
        var result = await workService.StartWorkAsync(item.MaintenanceId);
        if (!result.Success)
        {
            Ui.Warn(result.ErrorMessage, "Maintenance");
            return;
        }
        if (result.ScheduledTripsWarning is { Count: > 0 } trips)
        {
            var message = $"This vehicle has Scheduled trips in the next {MaintenanceDueSettings.DueSoonDays} days. Tell the Dispatcher:\n\n"
                + string.Join("\n", trips.Select(trip => $"Trip {trip.TripId}: {trip.PlannedDeparture:yyyy-MM-dd HH:mm} - {trip.PlannedArrival:yyyy-MM-dd HH:mm}, {trip.Origin} to {trip.Destination}"));
            Ui.Warn(message, "Scheduled trips warning");
        }
        await LoadAsync();
    }
    private async void Record_Click(object? sender, EventArgs e)
    {
        if (Selected() is not { Status: MaintenanceStatus.InProgress } item) return;
        using var form = new RecordServiceForm(item);
        if (form.ShowDialog(this) != DialogResult.OK) return;
        var result = await workService.RecordServiceAsync(item.MaintenanceId, form.Request);
        if (!result.Success)
        {
            ShowResult(result);
            return;
        }
        if (item.MaintenanceType == MaintenanceType.Preventive
            && Ui.Confirm("Schedule the next preventive service?", "Preventive maintenance") == DialogResult.Yes)
        {
            var completedDate = form.Request.CompletedDate;
            var odometer = form.Request.OdometerAtService;
            var nextRequest = new MaintenanceRequest(
                item.VehicleId,
                MaintenanceType.Preventive,
                completedDate.AddMonths(MaintenanceDueSettings.NextPreventiveServiceMonths),
                odometer + MaintenanceDueSettings.NextPreventiveServiceOdometerKm,
                null);
            using var nextForm = new MaintenanceForm(prefill: nextRequest);
            nextForm.ShowDialog(this);
        }
        await LoadAsync();
    }

    private void History_Click(object? sender, EventArgs e)
    {
        if (Selected() is not MaintenanceListItem item)
        {
            return;
        }
        using var form = new VehicleHistoryForm(item.VehicleId);
        form.ShowDialog(this);
    }

    private MaintenanceListItem? Selected() => grid.CurrentRow?.DataBoundItem as MaintenanceListItem;
    private void UpdateButtons()
    {
        var item = Selected();
        editButton.Enabled = item?.Status == MaintenanceStatus.Scheduled;
        cancelButton.Enabled = item?.Status is MaintenanceStatus.Scheduled or MaintenanceStatus.InProgress;
        startButton.Enabled = item?.Status == MaintenanceStatus.Scheduled && Session.CurrentUser?.Role == Role.MaintenanceOfficer;
        recordButton.Enabled = item?.Status == MaintenanceStatus.InProgress && Session.CurrentUser?.Role == Role.MaintenanceOfficer;
        historyButton.Enabled = item is not null;
    }

    private void ConfigureGrid()
    {
        grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = false; grid.RowHeadersVisible = false; grid.AutoGenerateColumns = false; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; grid.BackgroundColor = Color.White; grid.BorderStyle = BorderStyle.None;
        AddColumn(nameof(MaintenanceListItem.PlateNo), "Vehicle"); AddColumn(nameof(MaintenanceListItem.MaintenanceType), "Type"); AddColumn(nameof(MaintenanceListItem.ScheduledDate), "Scheduled Date"); AddColumn(nameof(MaintenanceListItem.DueOdometer), "Due Odometer"); AddColumn(nameof(MaintenanceListItem.CurrentOdometer), "Current Odometer"); AddColumn(nameof(MaintenanceListItem.Status), "Status"); AddColumn(nameof(MaintenanceListItem.DueState), "Due state"); AddColumn(nameof(MaintenanceListItem.CompletedDate), "Completed Date"); AddColumn(nameof(MaintenanceListItem.Cost), "Cost"); AddColumn(nameof(MaintenanceListItem.BranchName), "Branch");
        grid.CellFormatting += (_, e) => { if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].DataBoundItem is MaintenanceListItem item) e.CellStyle.BackColor = MaintenanceDueHelper.GetRowColor(item.DueState); };
    }
    private void AddColumn(string property, string header) => grid.Columns.Add(new DataGridViewTextBoxColumn { Name = property, HeaderText = header, DataPropertyName = property });
    private static void AddLabel(Control parent, string text) => parent.Controls.Add(new Label { Text = text, AutoSize = true, ForeColor = AppTheme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 8, 4, 6) });
    private static void ConfigureEnumFilter<T>(ComboBox combo, List<EnumOption<T>> options) where T : struct, Enum { combo.DropDownStyle = ComboBoxStyle.DropDownList; combo.Width = 145; combo.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6); combo.DataSource = options; combo.DisplayMember = nameof(EnumOption<T>.DisplayName); }
    private static List<EnumOption<T>> CreateAll<T>() where T : struct, Enum => [new(default, "All"), .. Enum.GetValues<T>().Select(value => new EnumOption<T>(value, EnumDisplay.ToDisplayName(value)))];
    private static void ConfigureDate(DateTimePicker picker, DateTime value) { picker.Format = DateTimePickerFormat.Short; picker.Width = 110; picker.Margin = new Padding(0, 4, AppTheme.SpacingMD, 6); picker.Value = value; }
    private static void ConfigureButton(Button button, string text, int width, bool isPrimary = false) { button.Text = text; button.Width = width; button.Height = 32; button.Margin = new Padding(0, 2, AppTheme.SpacingSM, 2); if (isPrimary) button.Tag = "primary"; }
    private static void ShowResult(MaintenanceActionResult result) { if (!result.Success) Ui.Warn(result.ErrorMessage, "Maintenance"); }
    private static void ShowResult(RecordServiceResult result) { if (!result.Success) Ui.Warn(result.ErrorMessage, "Maintenance"); }
    private static string? Prompt(string title, string label)
    {
        using var form = new Form
        {
            Text = title,
            ClientSize = new Size(460, 200),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            AutoScaleMode = AutoScaleMode.Dpi,
            MaximizeBox = false,
            MinimizeBox = false,
            Font = AppTheme.BodyFont,
            BackColor = AppTheme.PageBackground,
            Padding = new Padding(AppTheme.SpacingLG)
        };
        var card = new RoundedCard
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingLG)
        };
        var lbl = new Label { Text = label, Dock = DockStyle.Top, Height = 26, ForeColor = AppTheme.TextSecondary, BackColor = Color.Transparent };
        var text = new TextBox { Multiline = true, MaxLength = 500, Dock = DockStyle.Fill };
        var btns = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = Color.Transparent, Padding = new Padding(0, AppTheme.SpacingSM, 0, 0) };
        var ok = new Button { Text = "OK", Tag = "primary", DialogResult = DialogResult.OK, Width = 88, Height = 32, Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0) };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 88, Height = 32 };
        btns.Controls.Add(ok);
        btns.Controls.Add(cancel);
        card.Controls.Add(text);
        card.Controls.Add(btns);
        card.Controls.Add(lbl);
        form.Controls.Add(card);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        ThemeApplier.Apply(form);
        return form.ShowDialog() == DialogResult.OK ? text.Text : null;
    }
}
