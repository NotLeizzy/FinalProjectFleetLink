using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;
using FleetLink.Wpf.Helpers;

namespace FleetLink.Wpf.Pages;

public partial class VehiclesPage : UserControl
{
    private readonly VehicleService _service = new();
    private bool _canEdit;
    private bool _loading;

    public event Action<string>? ActionChanged;

    public VehiclesPage(VehicleStatus? initialStatus = null)
    {
        InitializeComponent();
        Header.Title = "Vehicles";
        ConfigureFilters(initialStatus);
        Search.SearchTextChanged += async (_, _) =>
        {
            if (!_loading) await RefreshAsync();
        };
        Loaded += async (_, _) => await InitializeAsync();
    }

    private void ConfigureFilters(VehicleStatus? initialStatus)
    {
        StatusFilter.Items.Add(new StatusFilterOption(null, "All Statuses"));
        StatusFilter.Items.Add(new StatusFilterOption(VehicleStatus.Available, "Available"));
        StatusFilter.Items.Add(new StatusFilterOption(VehicleStatus.OnTrip, "On Trip"));
        StatusFilter.Items.Add(new StatusFilterOption(VehicleStatus.InMaintenance, "Under Maintenance"));
        StatusFilter.Items.Add(new StatusFilterOption(VehicleStatus.Inactive, "Inactive"));
        StatusFilter.SelectedIndex = initialStatus switch
        {
            VehicleStatus.Available => 1,
            VehicleStatus.OnTrip => 2,
            VehicleStatus.InMaintenance => 3,
            VehicleStatus.Inactive => 4,
            _ => 0
        };
    }

    private async Task InitializeAsync()
    {
        var user = Session.CurrentUser;
        if (user is null) return;

        _canEdit = Permissions.GetAccessLevel(user.Role, Module.Vehicles) == AccessLevel.Full;
        Header.Subtitle = Session.IsHeadOffice
            ? "All branches"
            : $"Branch scope | {user.FullName}";

        PrimaryButton.Visibility = _canEdit ? Visibility.Visible : Visibility.Collapsed;
        EditButton.Visibility = _canEdit ? Visibility.Visible : Visibility.Collapsed;
        StateButton.Visibility = _canEdit ? Visibility.Visible : Visibility.Collapsed;

        try
        {
            _loading = true;
            BranchFilter.ItemsSource = await BranchFilterService.GetOptionsAsync(Module.Vehicles);
            BranchFilter.DisplayMemberPath = nameof(BranchFilterOption.DisplayName);
            BranchFilter.SelectedValuePath = nameof(BranchFilterOption.BranchId);
            if (BranchFilter.Items.Count > 0)
            {
                BranchFilter.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Vehicles Load");
            MessageDialog.Error(Window.GetWindow(this)!, "Branches could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Load Error");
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
        ActionChanged?.Invoke("Vehicles");
        var status = (StatusFilter.SelectedItem as StatusFilterOption)?.Status;
        var branchId = (BranchFilter.SelectedItem as BranchFilterOption)?.BranchId;
        var includeInactive = IncludeInactive.IsChecked == true || status == VehicleStatus.Inactive;

        await ServiceCallHelper.RunAsync(Window.GetWindow(this)!, async () =>
        {
            Grid.ItemsSource = await _service.GetVehiclesAsync(Search.Text, status, branchId, includeInactive);
            UpdateActionButtons();
        }, Busy, "Vehicles Error");
    }

    private void UpdateActionButtons()
    {
        var sel = Grid.SelectedItem as VehicleListItem;
        ExportButton.IsEnabled = Grid.ItemsSource is IReadOnlyList<VehicleListItem>;
        EditButton.IsEnabled = _canEdit && sel is not null;
        StateButton.IsEnabled = _canEdit && sel is not null;
        if (sel is not null)
        {
            StateButton.Content = sel.StatusCode == (int)VehicleStatus.Inactive ? "Activate" : "Deactivate";
        }
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.ItemsSource is not IReadOnlyList<VehicleListItem> rows) return;

        var report = new ReportResult(
            "Vehicle list",
            ["Plate No", "Branch", "Vehicle Type", "Status", "Make/Model", "Capacity Kg", "Registration Expiry", "Current Odometer"],
            rows.Select(vehicle => (IReadOnlyList<string>)[
                vehicle.PlateNo,
                vehicle.BranchName,
                vehicle.VehicleTypeName,
                vehicle.StatusName,
                vehicle.MakeModel ?? string.Empty,
                vehicle.CapacityKg.ToString("0.##", CultureInfo.InvariantCulture),
                vehicle.RegistrationExpiry.ToString("yyyy-MM-dd"),
                vehicle.CurrentOdometer.ToString(CultureInfo.InvariantCulture)
            ]).ToList());

        var branchLabel = (BranchFilter.SelectedItem as BranchFilterOption)?.DisplayName
            ?? (Session.IsHeadOffice ? "All branches" : "Assigned branch");
        ReportPdfExporter.ExportWithDialog(Window.GetWindow(this)!, report, branchLabel, "All dates");
    }

    private async void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit) return;
        ActionChanged?.Invoke("Add vehicle");
        var dialog = new VehicleEditorDialog(_service) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Vehicles");
        }
    }

    private async void EditButton_Click(object sender, RoutedEventArgs e) => await EditSelectedAsync();

    private async void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await EditSelectedAsync();

    private async Task EditSelectedAsync()
    {
        if (!_canEdit || Grid.SelectedItem is not VehicleListItem sel) return;
        ActionChanged?.Invoke("Edit vehicle");
        var dialog = new VehicleEditorDialog(_service, sel) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Edit vehicle");
        }
    }

    private async void StateButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit || Grid.SelectedItem is not VehicleListItem sel) return;
        var owner = Window.GetWindow(this)!;

        if (sel.StatusCode == (int)VehicleStatus.Inactive)
        {
            if (MessageDialog.Confirm(owner, $"Activate vehicle {sel.PlateNo}?", "Confirm Activation") != MessageBoxResult.Yes) return;
            await ServiceCallHelper.RunAsync(owner, async () =>
            {
                await _service.ActivateAsync(sel.VehicleId);
                await RefreshAsync();
            }, Busy, "Vehicle Action Error");
        }
        else
        {
            if (MessageDialog.Confirm(owner, $"Deactivate vehicle {sel.PlateNo}?", "Confirm Deactivation") != MessageBoxResult.Yes) return;
            await ServiceCallHelper.RunAsync(owner, async () =>
            {
                var err = await _service.DeactivateAsync(sel.VehicleId);
                if (err is not null)
                {
                    MessageDialog.Warning(owner, err, "Vehicle Action");
                    return;
                }
                await RefreshAsync();
            }, Busy, "Vehicle Action Error");
        }
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateActionButtons();
        if (_canEdit && Grid.SelectedItem is VehicleListItem)
        {
            ActionChanged?.Invoke("Edit vehicle");
        }
        else
        {
            ActionChanged?.Invoke("Vehicles");
        }
    }

    private async void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (IsInitialized && !_loading)
        {
            await RefreshAsync();
        }
    }

    private sealed record StatusFilterOption(VehicleStatus? Status, string Display)
    {
        public override string ToString() => Display;
    }
}
