using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public sealed class TripEditorDialog : DialogWindow
{
    private readonly TripService _service;
    private readonly LookupService _lookupService = new();
    private readonly TripListItem? _existing;

    private readonly ComboBox _originBranch = new();
    private readonly ComboBox _vehicle = new();
    private readonly ComboBox _driver = new();
    private readonly TextBox _origin = new() { MaxLength = 150 };
    private readonly TextBox _destination = new() { MaxLength = 150 };
    private readonly ComboBox _destinationBranch = new();
    private readonly TextBox _departure = new() { MaxLength = 20 };
    private readonly TextBox _arrival = new() { MaxLength = 20 };
    private readonly TextBox _distance = new() { MaxLength = 14 };

    private IReadOnlyList<VehicleLookupItem> _vehicles = [];
    private IReadOnlyList<DriverLookupItem> _drivers = [];
    private bool _loadingVehicle;

    public TripEditorDialog(TripService service, TripListItem? existing = null)
        : base(existing is null ? "New Trip" : "Edit Trip", new Border(), "Save")
    {
        _service = service;
        _existing = existing;
        Width = 580;
        Height = 560;
        DialogContentHost.Content = BuildContent();
        ValidatePrimaryAsync = SaveAsync;
        Loaded += async (_, _) => await LoadOptionsAsync();
    }

    private UIElement BuildContent()
    {
        _originBranch.DisplayMemberPath = nameof(BranchLookupItem.BranchName);
        _originBranch.SelectedValuePath = nameof(BranchLookupItem.BranchId);
        _originBranch.SelectionChanged += async (_, _) => await LoadBranchResourcesAsync();

        _vehicle.DisplayMemberPath = nameof(VehicleLookupItem.PlateNo);
        _vehicle.SelectedValuePath = nameof(VehicleLookupItem.VehicleId);
        _vehicle.SelectionChanged += async (_, _) => await VehicleChangedAsync();

        _driver.DisplayMemberPath = nameof(DriverLookupItem.FullName);
        _driver.SelectedValuePath = nameof(DriverLookupItem.DriverId);

        _destinationBranch.DisplayMemberPath = nameof(BranchLookupOption.DisplayName);
        _destinationBranch.SelectedValuePath = nameof(BranchLookupOption.BranchId);

        if (_existing is not null)
        {
            _origin.Text = _existing.Origin;
            _destination.Text = _existing.Destination;
            _departure.Text = _existing.PlannedDeparture.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            _arrival.Text = _existing.PlannedArrival.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            _distance.Text = "0";
        }
        else
        {
            _departure.Text = DateTime.Now.AddMinutes(5).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            _arrival.Text = DateTime.Now.AddHours(1).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            _distance.Text = "0";
        }

        return GridOf(
            ("Origin Branch", _originBranch),
            ("Vehicle", _vehicle),
            ("Driver", _driver),
            ("Origin", _origin),
            ("Destination", _destination),
            ("Destination Branch", _destinationBranch),
            ("Planned Departure", _departure),
            ("Planned Arrival", _arrival),
            ("Distance (km)", _distance));
    }

    private static Grid GridOf(params (string Label, Control Control)[] fields)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < fields.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
            var label = new TextBlock
            {
                Text = fields[i].Label,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (Brush)Application.Current.FindResource("MutedBrush")
            };
            Grid.SetRow(label, i);
            grid.Children.Add(label);
            fields[i].Control.Margin = new Thickness(0, 4, 0, 4);
            Grid.SetRow(fields[i].Control, i);
            Grid.SetColumn(fields[i].Control, 1);
            grid.Children.Add(fields[i].Control);
        }
        return grid;
    }

    private async Task LoadOptionsAsync()
    {
        try
        {
            var branchOptions = await _lookupService.GetActiveBranchesAsync();
            _originBranch.ItemsSource = branchOptions.ToList();
            _originBranch.IsEnabled = Session.IsHeadOffice;

            _destinationBranch.ItemsSource = new List<BranchLookupOption> { new(null, "None / outside the branch network") }
                .Concat(branchOptions.Select(item => new BranchLookupOption(item.BranchId, item.BranchName)))
                .ToList();
            _destinationBranch.SelectedIndex = 0;

            if (_existing is null)
            {
                if (!Session.IsHeadOffice && Session.CurrentUser?.BranchId.HasValue == true)
                {
                    _originBranch.SelectedValue = Session.CurrentUser.BranchId.Value;
                }
                else if (_originBranch.Items.Count > 0)
                {
                    _originBranch.SelectedIndex = 0;
                }
                await LoadBranchResourcesAsync();
            }
            else
            {
                var existingBranchId = branchOptions.FirstOrDefault(b => b.BranchName == _existing.OriginBranch)?.BranchId
                    ?? Session.CurrentUser?.BranchId ?? 0;
                _originBranch.SelectedValue = existingBranchId;
                await LoadBranchResourcesAsync();
                _vehicle.SelectedItem = _vehicles.FirstOrDefault(v => v.PlateNo == _existing.VehiclePlate);
                _driver.SelectedItem = _drivers.FirstOrDefault(d => d.FullName == _existing.DriverName);
            }
        }
        catch (Exception ex)
        {
            MessageDialog.Error(this, "Trip options could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Trip Error");
            DialogResult = false;
        }
    }

    private async Task LoadBranchResourcesAsync()
    {
        if (_originBranch.SelectedValue is not int branchId) return;
        _loadingVehicle = true;
        _vehicles = await _lookupService.GetAvailableVehiclesAsync(branchId);
        _drivers = await _lookupService.GetActiveDriversAsync(branchId);
        _vehicle.ItemsSource = _vehicles.ToList();
        _driver.ItemsSource = _drivers.ToList();
        if (_vehicles.Count > 0 && _vehicle.SelectedIndex < 0) _vehicle.SelectedIndex = 0;
        if (_drivers.Count > 0 && _driver.SelectedIndex < 0) _driver.SelectedIndex = 0;
        _loadingVehicle = false;
        await VehicleChangedAsync();
    }

    private async Task VehicleChangedAsync()
    {
        if (_loadingVehicle || _vehicle.SelectedItem is not VehicleLookupItem vehicle) return;
        var current = await _lookupService.GetCurrentDriverForVehicleAsync(vehicle.VehicleId);
        if (current is not null)
        {
            _driver.SelectedValue = current.DriverId;
        }
    }

    private async Task<bool> SaveAsync()
    {
        if (_originBranch.SelectedValue is not int branchId ||
            _vehicle.SelectedValue is not int vehicleId ||
            _driver.SelectedValue is not int driverId)
        {
            MessageDialog.Warning(this, "Select an origin branch, vehicle, and driver.", "Validation Error");
            return false;
        }
        if (!DateTime.TryParse(_departure.Text.Trim(), CultureInfo.CurrentCulture, DateTimeStyles.None, out var plannedDeparture) &&
            !DateTime.TryParse(_departure.Text.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out plannedDeparture))
        {
            MessageDialog.Warning(this, "Enter a valid Planned Departure (yyyy-MM-dd HH:mm).", "Validation Error");
            return false;
        }
        if (!DateTime.TryParse(_arrival.Text.Trim(), CultureInfo.CurrentCulture, DateTimeStyles.None, out var plannedArrival) &&
            !DateTime.TryParse(_arrival.Text.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out plannedArrival))
        {
            MessageDialog.Warning(this, "Enter a valid Planned Arrival (yyyy-MM-dd HH:mm).", "Validation Error");
            return false;
        }
        decimal? distance = null;
        if (!string.IsNullOrWhiteSpace(_distance.Text))
        {
            if (!decimal.TryParse(_distance.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) &&
                !decimal.TryParse(_distance.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out parsed))
            {
                MessageDialog.Warning(this, "Distance must be a valid number.", "Validation Error");
                return false;
            }
            if (parsed > 0) distance = parsed;
        }

        try
        {
            var destinationBranchId = _destinationBranch.SelectedValue is int selectedBranch ? selectedBranch : (int?)null;
            var request = new TripRequest(
                branchId,
                vehicleId,
                driverId,
                _origin.Text,
                _destination.Text,
                destinationBranchId,
                plannedDeparture,
                plannedArrival,
                distance);
            var result = _existing is null
                ? await _service.CreateAsync(request)
                : await _service.UpdateAsync(_existing.TripId, request);

            if (result.Warning && result.Success &&
                MessageDialog.Confirm(this, "The vehicle is not Available now. Continue?", "Vehicle Warning") != MessageBoxResult.Yes)
            {
                return false;
            }
            if (!result.Success)
            {
                MessageDialog.Warning(this, result.ErrorMessage ?? "The trip could not be saved.", "Trip Error");
                return false;
            }
            return true;
        }
        catch (ArgumentException ex)
        {
            MessageDialog.Warning(this, ExceptionHelper.ToFriendlyMessage(ex), "Validation Error");
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            MessageDialog.Warning(this, ExceptionHelper.ToFriendlyMessage(ex), "Access Denied");
            return false;
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Trip Save");
            MessageDialog.Error(this, "The trip could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Trip Error");
            return false;
        }
    }

    private sealed record BranchLookupOption(int? BranchId, string DisplayName);
}
