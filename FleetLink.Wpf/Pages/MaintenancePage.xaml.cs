using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public partial class MaintenancePage : UserControl
{
    private readonly MaintenanceService _service = new();
    private readonly MaintenanceWorkService _workService = new();
    private bool _loading;
    private bool _isOfficer;

    public event Action<string>? ActionChanged;

    public MaintenancePage(MaintenanceStatus? initialStatus = null, bool initialDueOnly = false)
    {
        InitializeComponent();
        Header.Title = "Maintenance";
        ConfigureFilters(initialStatus, initialDueOnly);
        Search.SearchTextChanged += async (_, _) =>
        {
            if (!_loading) await RefreshAsync();
        };
        Loaded += async (_, _) => await InitializeAsync();
    }

    private void ConfigureFilters(MaintenanceStatus? initialStatus, bool initialDueOnly)
    {
        TypeFilter.Items.Add(new TypeFilterOption(null, "All Types"));
        foreach (MaintenanceType mt in Enum.GetValues<MaintenanceType>())
        {
            TypeFilter.Items.Add(new TypeFilterOption(mt, mt.ToString()));
        }
        TypeFilter.SelectedIndex = 0;

        StatusFilter.Items.Add(new StatusFilterOption(null, "All Statuses"));
        var selected = 0;
        var idx = 1;
        foreach (MaintenanceStatus ms in Enum.GetValues<MaintenanceStatus>())
        {
            StatusFilter.Items.Add(new StatusFilterOption(ms, ms.ToString()));
            if (initialStatus == ms) selected = idx;
            idx++;
        }
        StatusFilter.SelectedIndex = selected;
        DueOnly.IsChecked = initialDueOnly;

        FromDate.SelectedDate = DateTime.Today.AddMonths(-1);
        ToDate.SelectedDate = DateTime.Today;
    }

    private async Task InitializeAsync()
    {
        var user = Session.CurrentUser;
        if (user is null) return;

        _isOfficer = user.Role == Role.MaintenanceOfficer && Permissions.GetAccessLevel(user.Role, Module.Maintenance) == AccessLevel.Full;
        ScheduleButton.Visibility = _isOfficer ? Visibility.Visible : Visibility.Collapsed;
        EditButton.Visibility = _isOfficer ? Visibility.Visible : Visibility.Collapsed;
        StartButton.Visibility = _isOfficer ? Visibility.Visible : Visibility.Collapsed;
        RecordButton.Visibility = _isOfficer ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.Visibility = _isOfficer ? Visibility.Visible : Visibility.Collapsed;

        Header.Subtitle = user.Role == Role.FleetManager
            ? $"View-only maintenance monitoring | {(Session.IsHeadOffice ? "All branches" : user.FullName)}"
            : "Schedule preventive services, track workshop progress, and record completions.";

        try
        {
            _loading = true;
            BranchFilter.ItemsSource = await BranchFilterService.GetOptionsAsync(Module.Maintenance);
            BranchFilter.DisplayMemberPath = nameof(BranchFilterOption.DisplayName);
            BranchFilter.SelectedValuePath = nameof(BranchFilterOption.BranchId);
            if (BranchFilter.Items.Count > 0)
            {
                BranchFilter.SelectedIndex = 0;
            }
            if (!Session.IsHeadOffice && user.Role != Role.Administrator)
            {
                BranchFilter.Visibility = Visibility.Collapsed;
            }
            HideInlineError();
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Maintenance Load");
            ShowInlineError("Maintenance could not be loaded: " + ExceptionHelper.ToFriendlyMessage(ex));
        }
        finally
        {
            _loading = false;
        }

        UpdateSelectionState();
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        ActionChanged?.Invoke("Maintenance");
        var type = (TypeFilter.SelectedItem as TypeFilterOption)?.Type;
        var status = (StatusFilter.SelectedItem as StatusFilterOption)?.Status;
        var branchId = (BranchFilter.SelectedItem as BranchFilterOption)?.BranchId;
        if (!Session.IsHeadOffice && branchId is null)
        {
            branchId = Session.CurrentUser?.BranchId;
        }

        DateOnly? from = FromDate.SelectedDate.HasValue ? DateOnly.FromDateTime(FromDate.SelectedDate.Value) : null;
        DateOnly? to = ToDate.SelectedDate.HasValue ? DateOnly.FromDateTime(ToDate.SelectedDate.Value) : null;

        Busy.IsBusy = true;
        try
        {
            var rows = await _service.GetMaintenanceAsync(
                Search.Text,
                type,
                status,
                branchId,
                from,
                to,
                DueOnly.IsChecked == true,
                ShowClosed.IsChecked == true);

            HideInlineError();
            var displayRows = rows.Select(r => new MaintenanceRow(
                r,
                (int)r.Status,
                r.Cost.HasValue ? $"₱{r.Cost.Value:N2}" : "-")).ToList();
            Grid.ItemsSource = displayRows;
            CountSummary.Text = $"Records: {displayRows.Count:N0}";
            CostSummary.Text = $"Total Cost: ₱{rows.Sum(r => r.Cost ?? 0m):N2}";
            UpdateSelectionState();
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Maintenance Load");
            ShowInlineError("Maintenance could not be loaded: " + ExceptionHelper.ToFriendlyMessage(ex));
            Grid.ItemsSource = Array.Empty<MaintenanceRow>();
            CountSummary.Text = "Records: 0";
            CostSummary.Text = "Total Cost: ₱0.00";
            UpdateSelectionState();
        }
        finally
        {
            Busy.IsBusy = false;
        }
    }

    private void ShowInlineError(string message)
    {
        InlineErrorText.Text = message;
        InlineErrorBanner.Visibility = Visibility.Visible;
    }

    private void HideInlineError()
    {
        InlineErrorText.Text = string.Empty;
        InlineErrorBanner.Visibility = Visibility.Collapsed;
    }

    private void UpdateSelectionState()
    {
        var item = (Grid.SelectedItem as MaintenanceRow)?.Item;
        HistoryButton.IsEnabled = item is not null;
        ScheduleButton.IsEnabled = _isOfficer;
        EditButton.IsEnabled = _isOfficer && item?.Status == MaintenanceStatus.Scheduled;
        StartButton.IsEnabled = _isOfficer && item?.Status == MaintenanceStatus.Scheduled;
        RecordButton.IsEnabled = _isOfficer && item?.Status == MaintenanceStatus.InProgress;
        CancelButton.IsEnabled = _isOfficer && item?.Status is MaintenanceStatus.Scheduled or MaintenanceStatus.InProgress;

        if (item is null)
        {
            DetailsEmpty.Visibility = Visibility.Visible;
            DetailsContent.Visibility = Visibility.Collapsed;
            return;
        }

        DetailsEmpty.Visibility = Visibility.Collapsed;
        DetailsContent.Visibility = Visibility.Visible;
        DetailPlate.Text = item.PlateNo;
        DetailBranch.Text = item.BranchName;
        DetailTypeStatus.Text = $"{item.MaintenanceType} — {item.Status}";
        DetailDueState.Text = item.DueState.ToString();
        DetailDates.Text = $"Scheduled: {item.ScheduledDate:yyyy-MM-dd}" +
                           (item.CompletedDate.HasValue ? $"\nCompleted: {item.CompletedDate.Value:yyyy-MM-dd}" : string.Empty);
        DetailOdometer.Text = $"{item.CurrentOdometer:N0} km" +
                              (item.DueOdometer.HasValue ? $" (due at {item.DueOdometer.Value:N0} km)" : string.Empty);
        DetailCost.Text = item.Cost.HasValue ? $"₱{item.Cost.Value:N2}" : "-";
        DetailNotes.Text = string.IsNullOrWhiteSpace(item.Notes) ? "No notes." : item.Notes;
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateSelectionState();
        ActionChanged?.Invoke(Grid.SelectedItem is MaintenanceRow ? "Maintenance details" : "Maintenance");
    }

    private async void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await OpenVehicleHistoryAsync();

    private async void HistoryButton_Click(object sender, RoutedEventArgs e) => await OpenVehicleHistoryAsync();

    private async void ScheduleButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_isOfficer) return;
        ActionChanged?.Invoke("Schedule maintenance");
        var dialog = new MaintenanceEditorDialog(_service) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Maintenance");
        }
    }

    private async void EditButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_isOfficer || Grid.SelectedItem is not MaintenanceRow { Item.Status: MaintenanceStatus.Scheduled } row) return;
        ActionChanged?.Invoke("Edit maintenance");
        var dialog = new MaintenanceEditorDialog(_service, row.Item) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Maintenance details");
        }
    }

    private async void StartButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_isOfficer || Grid.SelectedItem is not MaintenanceRow { Item.Status: MaintenanceStatus.Scheduled } row) return;
        var owner = Window.GetWindow(this)!;
        ActionChanged?.Invoke("Start maintenance");

        await ServiceCallHelper.RunAsync(owner, async () =>
        {
            var result = await _workService.StartWorkAsync(row.Item.MaintenanceId);
            if (!result.Success)
            {
                MessageDialog.Warning(owner, result.ErrorMessage ?? "Could not start maintenance.", "Maintenance");
                return;
            }
            if (result.ScheduledTripsWarning is { Count: > 0 } trips)
            {
                var message = $"This vehicle has Scheduled trips in the next {MaintenanceDueSettings.DueSoonDays} days. Tell the Dispatcher:\n\n"
                    + string.Join("\n", trips.Select(trip => $"Trip {trip.TripId}: {trip.PlannedDeparture:yyyy-MM-dd HH:mm} - {trip.PlannedArrival:yyyy-MM-dd HH:mm}, {trip.Origin} to {trip.Destination}"));
                MessageDialog.Warning(owner, message, "Scheduled trips warning");
            }
            await RefreshAsync();
        }, Busy, "Maintenance Error");
    }

    private async void RecordButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_isOfficer || Grid.SelectedItem is not MaintenanceRow { Item.Status: MaintenanceStatus.InProgress } row) return;
        var owner = Window.GetWindow(this)!;
        ActionChanged?.Invoke("Record service");

        var dialog = new RecordServiceDialog(row.Item) { Owner = owner };
        if (dialog.ShowDialog() != true || dialog.Request is null)
        {
            ActionChanged?.Invoke("Maintenance details");
            return;
        }

        var succeeded = false;
        await ServiceCallHelper.RunAsync(owner, async () =>
        {
            var result = await _workService.RecordServiceAsync(row.Item.MaintenanceId, dialog.Request);
            if (!result.Success)
            {
                MessageDialog.Warning(owner, result.ErrorMessage ?? "Could not record service.", "Maintenance");
                return;
            }
            succeeded = true;
        }, Busy, "Maintenance Error");

        if (succeeded && row.Item.MaintenanceType == MaintenanceType.Preventive &&
            MessageDialog.Confirm(owner, "Schedule the next preventive service?", "Preventive maintenance") == MessageBoxResult.Yes)
        {
            var nextRequest = new MaintenanceRequest(
                row.Item.VehicleId,
                MaintenanceType.Preventive,
                dialog.Request.CompletedDate.AddMonths(MaintenanceDueSettings.NextPreventiveServiceMonths),
                dialog.Request.OdometerAtService + MaintenanceDueSettings.NextPreventiveServiceOdometerKm,
                null);
            var nextDialog = new MaintenanceEditorDialog(_service, prefill: nextRequest) { Owner = owner };
            nextDialog.ShowDialog();
        }

        await RefreshAsync();
    }

    private async void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_isOfficer || Grid.SelectedItem is not MaintenanceRow { Item.Status: MaintenanceStatus.Scheduled or MaintenanceStatus.InProgress } row) return;
        var owner = Window.GetWindow(this)!;
        var reasonDialog = new CancelMaintenanceDialog { Owner = owner };
        if (reasonDialog.ShowDialog() != true) return;
        if (MessageDialog.Confirm(owner, "Cancel this maintenance record?", "Confirm cancellation") != MessageBoxResult.Yes) return;

        ActionChanged?.Invoke("Cancel maintenance");
        await ServiceCallHelper.RunAsync(owner, async () =>
        {
            var result = await _service.CancelAsync(row.Item.MaintenanceId, reasonDialog.Reason);
            if (!result.Success)
            {
                MessageDialog.Warning(owner, result.ErrorMessage ?? "Could not cancel maintenance.", "Maintenance");
                return;
            }
            await RefreshAsync();
        }, Busy, "Maintenance Error");
    }

    private async Task OpenVehicleHistoryAsync()
    {
        if (Grid.SelectedItem is not MaintenanceRow row) return;
        var owner = Window.GetWindow(this)!;
        var history = await ServiceCallHelper.RunAsync(owner, () => _service.GetVehicleHistoryAsync(row.Item.VehicleId), Busy, "Maintenance History Error");
        if (history is null) return;

        var dialog = new VehicleMaintenanceHistoryDialog(history) { Owner = owner };
        dialog.ShowDialog();
    }

    private async void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (IsInitialized && !_loading)
        {
            await RefreshAsync();
        }
    }

    private async void DateFilterChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (IsInitialized && !_loading)
        {
            await RefreshAsync();
        }
    }

    private sealed record TypeFilterOption(MaintenanceType? Type, string Display)
    {
        public override string ToString() => Display;
    }

    private sealed record StatusFilterOption(MaintenanceStatus? Status, string Display)
    {
        public override string ToString() => Display;
    }

    private sealed record MaintenanceRow(MaintenanceListItem Item, int StatusCode, string CostDisplay);
}

public sealed class VehicleMaintenanceHistoryDialog : DialogWindow
{
    public VehicleMaintenanceHistoryDialog(VehicleMaintenanceHistory history)
        : base($"Vehicle Maintenance History — {history.PlateNo}", new Border(), "Close", "Close")
    {
        Width = 720;
        Height = 480;
        CancelButton.Visibility = Visibility.Collapsed;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var summary = new TextBlock
        {
            Text = $"Odometer: {history.CurrentOdometer:N0} km   |   Completed services: {history.ServiceCount:N0}   |   Total cost: ₱{history.TotalCost:N2}",
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 12)
        };
        Grid.SetRow(summary, 0);
        root.Children.Add(summary);

        var grid = new DataGrid
        {
            IsReadOnly = true,
            AutoGenerateColumns = false,
            ItemsSource = history.Records
        };
        grid.Columns.Add(new DataGridTextColumn { Header = "Type", Binding = new System.Windows.Data.Binding(nameof(VehicleMaintenanceHistoryItem.MaintenanceType)), Width = 100 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Status", Binding = new System.Windows.Data.Binding(nameof(VehicleMaintenanceHistoryItem.Status)), Width = 100 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Scheduled", Binding = new System.Windows.Data.Binding(nameof(VehicleMaintenanceHistoryItem.ScheduledDate)) { StringFormat = "yyyy-MM-dd" }, Width = 100 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Completed", Binding = new System.Windows.Data.Binding(nameof(VehicleMaintenanceHistoryItem.CompletedDate)) { StringFormat = "yyyy-MM-dd" }, Width = 100 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Odometer", Binding = new System.Windows.Data.Binding(nameof(VehicleMaintenanceHistoryItem.OdometerAtService)), Width = 90 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Cost", Binding = new System.Windows.Data.Binding(nameof(VehicleMaintenanceHistoryItem.Cost)) { StringFormat = "0.00" }, Width = 90 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Notes", Binding = new System.Windows.Data.Binding(nameof(VehicleMaintenanceHistoryItem.Notes)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });

        Grid.SetRow(grid, 1);
        root.Children.Add(grid);
        DialogContentHost.Content = root;
    }
}
