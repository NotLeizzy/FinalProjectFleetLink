using FinalProjectFleetLink.Forms;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Controls;

public sealed class DispatcherDashboardControl : UserControl
{
    private readonly DispatcherDashboardService service = new();
    private readonly ComboBox branchComboBox = new();
    private readonly Button refreshButton = new();
    private readonly FlowLayoutPanel cardsPanel = new();
    private readonly DataGridView dispatchGrid = new();
    private readonly DataGridView lateGrid = new();
    private readonly Dictionary<string, StatCard> values = new();
    private bool loading;

    public DispatcherDashboardControl()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;
        InitializeControls();
        Load += Dashboard_Load;
    }

    private void InitializeControls()
    {
        var title = new Label
        {
            Text = "Dispatcher Dashboard",
            Dock = DockStyle.Top,
            Height = 36,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        var filterPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 48,
            BackColor = Color.Transparent
        };
        var branchLabel = new Label
        {
            Text = "Branch:",
            AutoSize = true,
            Font = AppTheme.BodyBoldFont,
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(0, 10)
        };
        branchComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        branchComboBox.Width = 220;
        branchComboBox.Location = new Point(62, 5);
        branchComboBox.SelectedIndexChanged += async (_, _) => { if (!loading) await RefreshAsync(); };
        refreshButton.Text = $"{Icons.Refresh} Refresh";
        refreshButton.Width = 105;
        refreshButton.Height = 32;
        refreshButton.Location = new Point(294, 4);
        refreshButton.Click += async (_, _) => await RefreshAsync();
        filterPanel.Controls.AddRange([branchLabel, branchComboBox, refreshButton]);

        cardsPanel.Dock = DockStyle.Top;
        cardsPanel.Height = 114;
        cardsPanel.AutoScroll = true;
        cardsPanel.WrapContents = true;
        cardsPanel.BackColor = Color.Transparent;
        cardsPanel.Padding = new Padding(0, AppTheme.SpacingXS, 0, AppTheme.SpacingSM);
        AddCard("Pending Shipments", nameof(DispatcherDashboardKpis.PendingShipments), Icons.Shipments, AppTheme.WarningText);
        AddCard("Scheduled Today", nameof(DispatcherDashboardKpis.TripsScheduledToday), Icons.Calendar, AppTheme.InfoText);
        AddCard("In Transit", nameof(DispatcherDashboardKpis.TripsInTransit), Icons.Trips, AppTheme.AmberAccent);
        AddCard("Completed Today", nameof(DispatcherDashboardKpis.CompletedToday), Icons.Check, AppTheme.SuccessText);
        AddCard("Vehicles Available", nameof(DispatcherDashboardKpis.VehiclesAvailable), Icons.Vehicles, AppTheme.SuccessText);
        AddCard("Drivers Active", nameof(DispatcherDashboardKpis.DriversActive), Icons.Drivers, AppTheme.NavyMedium);

        ConfigureGrid(dispatchGrid);
        ConfigureGrid(lateGrid);
        dispatchGrid.AutoGenerateColumns = false;
        dispatchGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Trip", DataPropertyName = nameof(DispatchRow.TripId), FillWeight = 12 });
        dispatchGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Vehicle", DataPropertyName = nameof(DispatchRow.Vehicle), FillWeight = 18 });
        dispatchGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Driver", DataPropertyName = nameof(DispatchRow.Driver), FillWeight = 18 });
        dispatchGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Departure", DataPropertyName = nameof(DispatchRow.Departure), FillWeight = 22 });
        dispatchGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Shipments", DataPropertyName = nameof(DispatchRow.Shipments), FillWeight = 12 });
        var dispatchColumn = new DataGridViewButtonColumn { HeaderText = "Action", Text = "Dispatch", UseColumnTextForButtonValue = true, FillWeight = 18 };
        dispatchGrid.Columns.Add(dispatchColumn);
        dispatchGrid.CellContentClick += DispatchGrid_CellContentClick;

        lateGrid.AutoGenerateColumns = false;
        lateGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Trip", DataPropertyName = nameof(LateRow.TripId), FillWeight = 15 });
        lateGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Vehicle", DataPropertyName = nameof(LateRow.Vehicle), FillWeight = 20 });
        lateGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Driver", DataPropertyName = nameof(LateRow.Driver), FillWeight = 20 });
        lateGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Planned Arrival", DataPropertyName = nameof(LateRow.PlannedArrival), FillWeight = 25 });
        lateGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Shipments", DataPropertyName = nameof(LateRow.Shipments), FillWeight = 20 });

        var lists = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Padding = new Padding(0, AppTheme.SpacingSM, 0, 0)
        };
        lists.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        lists.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        var dispatchCard = RoundedCard.CreateSection("Trips needing dispatch", dispatchGrid);
        dispatchCard.Margin = new Padding(0, 0, 0, AppTheme.SpacingSM);
        var lateCard = RoundedCard.CreateSection("Late trips", lateGrid);
        lateCard.Margin = new Padding(0, AppTheme.SpacingSM, 0, 0);

        lists.Controls.Add(dispatchCard, 0, 0);
        lists.Controls.Add(lateCard, 0, 1);

        Controls.Add(lists);
        Controls.Add(cardsPanel);
        Controls.Add(filterPanel);
        Controls.Add(title);
    }

    private void AddCard(string title, string key, string iconGlyph, Color accentColor)
    {
        var card = new StatCard
        {
            Title = title,
            Value = "-",
            IconGlyph = iconGlyph,
            AccentColor = accentColor,
            Size = new Size(184, 94)
        };
        cardsPanel.Controls.Add(card);
        values[key] = card;
    }

    private static void ConfigureGrid(DataGridView grid)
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
    }

    private async void Dashboard_Load(object? sender, EventArgs e)
    {
        try
        {
            loading = true;
            var options = await BranchFilterService.GetOptionsAsync(Models.Module.Dashboard);
            branchComboBox.DataSource = options.ToList();
            branchComboBox.DisplayMember = nameof(BranchFilterOption.DisplayName);
            branchComboBox.ValueMember = nameof(BranchFilterOption.BranchId);
        }
        catch (Exception ex)
        {
            Ui.Error("Dashboard filters could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Dashboard Error");
        }
        finally
        {
            loading = false;
        }
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (IsDisposed || !IsHandleCreated || branchComboBox.SelectedItem is not BranchFilterOption option) return;
        refreshButton.Enabled = false;
        try
        {
            var snapshot = await service.GetSnapshotAsync(option.BranchId);
            foreach (var property in typeof(DispatcherDashboardKpis).GetProperties())
            {
                values[property.Name].Value = property.GetValue(snapshot.Kpis)?.ToString() ?? "0";
            }
            dispatchGrid.DataSource = snapshot.TripsNeedingDispatch.Select(item => new DispatchRow(item)).ToList();
            lateGrid.DataSource = snapshot.LateTrips.Select(item => new LateRow(item)).ToList();
        }
        catch (Exception ex)
        {
            Ui.Error("Dispatcher dashboard data could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Dashboard Error");
        }
        finally
        {
            refreshButton.Enabled = true;
        }
    }

    private void DispatchGrid_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != dispatchGrid.Columns["Action"]!.Index || dispatchGrid.Rows[e.RowIndex].DataBoundItem is not DispatchRow row) return;
        using var form = new DispatchForm(row.TripId);
        if (form.ShowDialog(this) == DialogResult.OK) _ = RefreshAsync();
    }

    private sealed class DispatchRow(DispatchQueueItem item)
    {
        public int TripId { get; } = item.TripId;
        public string Vehicle { get; } = item.VehiclePlate;
        public string Driver { get; } = item.DriverName;
        public string Departure { get; } = item.PlannedDeparture.ToString("yyyy-MM-dd HH:mm");
        public int Shipments { get; } = item.ShipmentCount;
    }

    private sealed class LateRow(LateTripItem item)
    {
        public int TripId { get; } = item.TripId;
        public string Vehicle { get; } = item.VehiclePlate;
        public string Driver { get; } = item.DriverName;
        public string PlannedArrival { get; } = item.PlannedArrival.ToString("yyyy-MM-dd HH:mm");
        public int Shipments { get; } = item.ShipmentCount;
    }
}
