using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public partial class TripsPage : UserControl
{
    private readonly TripService _service = new();
    private readonly TripStatusService _statusService = new();
    private readonly LookupService _lookupService = new();
    private IReadOnlyList<TripRow> _allRows = [];
    private bool _loading;

    public event Action<string>? ActionChanged;

    public TripsPage(TripStatus? initialStatus = null)
    {
        InitializeComponent();
        Header.Title = "Trips";
        Header.Subtitle = "Schedule trips, manage shipment loads, and update trip progress.";
        ConfigureFilters(initialStatus);
        Search.SearchTextChanged += (_, _) => ApplySearch();
        Loaded += async (_, _) => await InitializeAsync();
    }

    private void ConfigureFilters(TripStatus? initialStatus)
    {
        StatusFilter.Items.Add(new StatusFilterOption(null, "All Statuses"));
        var selected = 0;
        var idx = 1;
        foreach (TripStatus s in Enum.GetValues<TripStatus>())
        {
            StatusFilter.Items.Add(new StatusFilterOption(s, s.ToString()));
            if (initialStatus == s) selected = idx;
            idx++;
        }
        StatusFilter.SelectedIndex = selected;

        FromDate.DisplayDateEnd = DateTime.Today;
        ToDate.DisplayDateEnd = DateTime.Today;
        FromDate.SelectedDate = DateTime.Today.AddDays(-30);
        ToDate.SelectedDate = DateTime.Today;
        ShowClosed.IsChecked = true;
    }

    private async Task InitializeAsync()
    {
        try
        {
            _loading = true;
            var branches = await BranchFilterService.GetOptionsAsync(Module.Trips);
            BranchFilter.ItemsSource = branches.ToList();
            BranchFilter.DisplayMemberPath = nameof(BranchFilterOption.DisplayName);
            BranchFilter.SelectedValuePath = nameof(BranchFilterOption.BranchId);
            if (BranchFilter.Items.Count > 0) BranchFilter.SelectedIndex = 0;
            if (!Session.IsHeadOffice) BranchFilter.Visibility = Visibility.Collapsed;

            var vehicles = await _lookupService.GetAvailableVehiclesAsync(Session.IsHeadOffice ? null : Session.CurrentUser?.BranchId);
            VehicleFilter.ItemsSource = vehicles
                .Select(v => new VehicleOption(v.VehicleId, v.PlateNo))
                .Prepend(new VehicleOption(null, "All vehicles"))
                .ToList();
            VehicleFilter.DisplayMemberPath = nameof(VehicleOption.Display);
            VehicleFilter.SelectedValuePath = nameof(VehicleOption.VehicleId);
            VehicleFilter.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Trips Load");
            MessageDialog.Error(Window.GetWindow(this)!, "Trip filters could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Trip Error");
        }
        finally
        {
            _loading = false;
        }

        UpdateActionButtons();
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        ActionChanged?.Invoke("Trips");
        var status = (StatusFilter.SelectedItem as StatusFilterOption)?.Status;
        var vehicleId = (VehicleFilter.SelectedItem as VehicleOption)?.VehicleId;
        var branchId = (BranchFilter.SelectedItem as BranchFilterOption)?.BranchId;
        if (!Session.IsHeadOffice && branchId is null)
        {
            branchId = Session.CurrentUser?.BranchId;
        }

        await ServiceCallHelper.RunAsync(Window.GetWindow(this)!, async () =>
        {
            var rows = await _service.GetTripsAsync(
                status,
                FromDate.SelectedDate?.Date,
                ToDate.SelectedDate?.Date,
                vehicleId,
                branchId,
                ShowClosed.IsChecked == true);
            _allRows = rows.Select(r => new TripRow(r, (int)r.Status)).ToList();
            ApplySearch();
        }, Busy, "Trip Error");
    }

    private void ApplySearch()
    {
        var query = Search.Text.Trim();
        Grid.ItemsSource = string.IsNullOrWhiteSpace(query)
            ? _allRows
            : _allRows.Where(r =>
                $"{r.Item.TripId} {r.Item.VehiclePlate} {r.Item.DriverName} {r.Item.Origin} {r.Item.Destination} {r.Item.OriginBranch}"
                    .Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        UpdateActionButtons();
    }

    private void UpdateActionButtons()
    {
        var item = (Grid.SelectedItem as TripRow)?.Item;
        EditButton.IsEnabled = item?.Status == TripStatus.Scheduled;
        CancelTripButton.IsEnabled = item?.Status is TripStatus.Scheduled or TripStatus.Dispatched;
        ManageShipmentsButton.IsEnabled = item is not null;
        UpdateStatusButton.IsEnabled = item?.Status is TripStatus.Dispatched or TripStatus.InTransit;
    }

    private async void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateActionButtons();
        if (Grid.SelectedItem is not TripRow row)
        {
            DetailsText.Text = "Select a trip to view details.";
            ActionChanged?.Invoke("Trips");
            return;
        }

        ActionChanged?.Invoke($"Trip {row.Item.TripId}");
        try
        {
            var details = await _statusService.GetDetailsAsync(row.Item.TripId);
            DetailsText.Text = details is null ? "Trip details are unavailable." : FormatDetails(details);
        }
        catch (Exception ex)
        {
            DetailsText.Text = "Trip details could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex);
        }
    }

    private static string FormatDetails(TripDetails details)
    {
        var text = $"Trip {details.TripId} ({details.Status})\n"
            + $"Vehicle: {details.VehiclePlate}   Driver: {details.DriverName}\n"
            + $"Planned: {details.PlannedDeparture:yyyy-MM-dd HH:mm} → {details.PlannedArrival:yyyy-MM-dd HH:mm}\n"
            + $"Actual: {(details.ActualDeparture?.ToString("yyyy-MM-dd HH:mm") ?? "-")} → {(details.ActualArrival?.ToString("yyyy-MM-dd HH:mm") ?? "-")}\n"
            + $"Distance: {(details.DistanceKm.HasValue ? $"{details.DistanceKm:N2} km" : "Not recorded")}\n\n"
            + $"Shipments ({details.Shipments.Count}):\n";
        text += details.Shipments.Count == 0
            ? "  None\n"
            : string.Join("\n", details.Shipments.Select(s => $"  {s.ReferenceNo} | {s.CargoType} | {s.WeightKg:N2} kg | {s.Status}")) + "\n";
        text += "\nDispatch:\n";
        text += details.DispatchUser is null
            ? "  No dispatch record"
            : $"  {details.DispatchUser} at {details.DispatchedAt:yyyy-MM-dd HH:mm:ss}\n  {details.CheckSummary ?? string.Empty}";
        return text;
    }

    private async void NewTripButton_Click(object sender, RoutedEventArgs e)
    {
        ActionChanged?.Invoke("New trip");
        var dialog = new TripEditorDialog(_service) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Trips");
        }
    }

    private async void EditButton_Click(object sender, RoutedEventArgs e) => await EditSelectedAsync();

    private async void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await EditSelectedAsync();

    private async Task EditSelectedAsync()
    {
        if (Grid.SelectedItem is not TripRow row || row.Item.Status != TripStatus.Scheduled) return;
        var owner = Window.GetWindow(this)!;
        var item = await ServiceCallHelper.RunAsync(owner, () => _service.GetByIdAsync(row.Item.TripId), Busy, "Trip Error");
        if (item is null) return;

        ActionChanged?.Invoke("Edit trip");
        var dialog = new TripEditorDialog(_service, item) { Owner = owner };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke($"Trip {row.Item.TripId}");
        }
    }

    private async void CancelTripButton_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not TripRow row ||
            row.Item.Status is not (TripStatus.Scheduled or TripStatus.Dispatched))
        {
            return;
        }
        var owner = Window.GetWindow(this)!;
        if (MessageDialog.Confirm(owner, "Cancel the selected trip? Shipments will return to Pending.", "Confirm Cancellation") != MessageBoxResult.Yes)
        {
            return;
        }

        await ServiceCallHelper.RunAsync(owner, async () =>
        {
            var result = await _service.CancelAsync(row.Item.TripId);
            if (!result.Success)
            {
                MessageDialog.Warning(owner, result.ErrorMessage ?? "The trip could not be cancelled.", "Trip Error");
                return;
            }
            await RefreshAsync();
        }, Busy, "Trip Error");
    }

    private async void ManageShipmentsButton_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not TripRow row) return;
        ActionChanged?.Invoke("Manage shipments");
        var dialog = new TripShipmentsDialog(row.Item.TripId) { Owner = Window.GetWindow(this) };
        dialog.ShowDialog();
        await RefreshAsync();
    }

    private async void UpdateStatusButton_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not TripRow row ||
            row.Item.Status is not (TripStatus.Dispatched or TripStatus.InTransit))
        {
            return;
        }

        ActionChanged?.Invoke("Update trip status");
        var dialog = new TripStatusDialog(row.Item.TripId, row.Item.Status) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
    }

    private async void FilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsInitialized && !_loading) await RefreshAsync();
    }

    private async void DateFilterChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is DatePicker picker && picker.SelectedDate is DateTime dt && dt.Date > DateTime.Today)
        {
            picker.SelectedDate = DateTime.Today;
            return;
        }
        if (IsInitialized && !_loading) await RefreshAsync();
    }

    private async void CheckChanged(object sender, RoutedEventArgs e)
    {
        if (IsInitialized && !_loading) await RefreshAsync();
    }

    private sealed record StatusFilterOption(TripStatus? Status, string Display)
    {
        public override string ToString() => Display;
    }

    private sealed record VehicleOption(int? VehicleId, string Display);
    private sealed record TripRow(TripListItem Item, int StatusCode);
}
