using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public partial class ShipmentsPage : UserControl
{
    private readonly ShipmentService _service = new();
    private bool _loading;

    public event Action<string>? ActionChanged;

    public ShipmentsPage()
    {
        InitializeComponent();
        Header.Title = "Shipments";
        Header.Subtitle = "Create, filter, and manage cargo shipments across branches.";
        ConfigureFilters();
        Search.SearchTextChanged += async (_, _) =>
        {
            if (!_loading) await RefreshAsync();
        };
        Loaded += async (_, _) => await InitializeAsync();
    }

    private void ConfigureFilters()
    {
        StatusFilter.Items.Add(new StatusFilterOption(null, "All Statuses"));
        foreach (ShipmentStatus s in Enum.GetValues<ShipmentStatus>())
        {
            StatusFilter.Items.Add(new StatusFilterOption(s, s.ToString()));
        }
        StatusFilter.SelectedIndex = 0;

        CargoFilter.Items.Add(new CargoFilterOption(null, "All Cargo"));
        foreach (CargoType c in Enum.GetValues<CargoType>())
        {
            CargoFilter.Items.Add(new CargoFilterOption(c, c.ToString()));
        }
        CargoFilter.SelectedIndex = 0;
    }

    private async Task InitializeAsync()
    {
        try
        {
            _loading = true;
            BranchFilter.ItemsSource = await BranchFilterService.GetOptionsAsync(Module.Shipments);
            BranchFilter.DisplayMemberPath = nameof(BranchFilterOption.DisplayName);
            BranchFilter.SelectedValuePath = nameof(BranchFilterOption.BranchId);
            if (BranchFilter.Items.Count > 0)
            {
                BranchFilter.SelectedIndex = 0;
            }
            if (!Session.IsHeadOffice)
            {
                BranchFilter.Visibility = Visibility.Collapsed;
            }
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Shipments Load");
            MessageDialog.Error(Window.GetWindow(this)!, "Shipments could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Shipments Error");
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
        ActionChanged?.Invoke("Shipments");
        var status = (StatusFilter.SelectedItem as StatusFilterOption)?.Status;
        var cargo = (CargoFilter.SelectedItem as CargoFilterOption)?.Cargo;
        var branchId = (BranchFilter.SelectedItem as BranchFilterOption)?.BranchId;
        if (!Session.IsHeadOffice && branchId is null)
        {
            branchId = Session.CurrentUser?.BranchId;
        }

        await ServiceCallHelper.RunAsync(Window.GetWindow(this)!, async () =>
        {
            var items = await _service.GetShipmentsAsync(Search.Text, status, cargo, branchId, null, null);
            Grid.ItemsSource = items.Select(i => new ShipmentRow(i, (int)i.Status)).ToList();
            UpdateActionButtons();
        }, Busy, "Shipments Error");
    }

    private void UpdateActionButtons()
    {
        var isPending = Grid.SelectedItem is ShipmentRow row && row.Item.Status == ShipmentStatus.Pending;
        EditButton.IsEnabled = isPending;
        CancelShipmentButton.IsEnabled = isPending;
    }

    private async void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        ActionChanged?.Invoke("Add shipment");
        var dialog = new ShipmentEditorDialog(_service) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Shipments");
        }
    }

    private async void EditButton_Click(object sender, RoutedEventArgs e) => await EditSelectedAsync();

    private async void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await EditSelectedAsync();

    private async Task EditSelectedAsync()
    {
        if (Grid.SelectedItem is not ShipmentRow row) return;
        var owner = Window.GetWindow(this)!;
        if (row.Item.Status != ShipmentStatus.Pending)
        {
            MessageDialog.Warning(owner, "Only Pending shipments can be edited.", "Shipment");
            return;
        }

        var latest = await ServiceCallHelper.RunAsync(owner, () => _service.GetByIdAsync(row.Item.ShipmentId), Busy, "Shipments Error");
        if (latest is null) return;

        ActionChanged?.Invoke("Edit shipment");
        var dialog = new ShipmentEditorDialog(_service, latest) { Owner = owner };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Edit shipment");
        }
    }

    private async void CancelShipmentButton_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not ShipmentRow row) return;
        var owner = Window.GetWindow(this)!;
        if (row.Item.Status != ShipmentStatus.Pending)
        {
            MessageDialog.Warning(owner, "Only Pending shipments can be cancelled.", "Shipment");
            return;
        }
        if (MessageDialog.Confirm(owner, "Cancel the selected shipment?", "Confirm Cancellation") != MessageBoxResult.Yes)
        {
            return;
        }

        await ServiceCallHelper.RunAsync(owner, async () =>
        {
            var result = await _service.CancelAsync(row.Item.ShipmentId);
            if (!result.Success)
            {
                MessageDialog.Warning(owner, result.ErrorMessage ?? "The shipment could not be cancelled.", "Shipment");
                return;
            }
            await RefreshAsync();
        }, Busy, "Shipments Error");
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateActionButtons();
        ActionChanged?.Invoke(Grid.SelectedItem is ShipmentRow row && row.Item.Status == ShipmentStatus.Pending ? "Edit shipment" : "Shipments");
    }

    private async void FilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsInitialized && !_loading)
        {
            await RefreshAsync();
        }
    }

    private sealed record StatusFilterOption(ShipmentStatus? Status, string Display)
    {
        public override string ToString() => Display;
    }

    private sealed record CargoFilterOption(CargoType? Cargo, string Display)
    {
        public override string ToString() => Display;
    }

    private sealed record ShipmentRow(ShipmentListItem Item, int StatusCode);
}
