using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;
using Microsoft.EntityFrameworkCore;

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
    private bool _loadingBranch;
    private bool _loadingVehicle;

    public TripEditorDialog(TripService service, TripListItem? existing = null)
        : base(
            existing is null ? "New Trip" : "Edit Trip",
            new Border(),
            primaryText: existing is null ? "Create Trip" : "Save Changes",
            subtitle: existing is null
                ? "Schedule a new trip with a vehicle, driver, and planned route."
                : $"Update scheduled trip #{existing.TripId}.")
    {
        _service = service;
        _existing = existing;
        Width = 580;
        DialogContentHost.Content = BuildContent();
        ValidatePrimaryAsync = SaveAsync;
        Loaded += async (_, _) => await LoadOptionsAsync();
    }

    private UIElement BuildContent()
    {
        _originBranch.DisplayMemberPath = nameof(BranchLookupItem.BranchName);
        _originBranch.SelectedValuePath = nameof(BranchLookupItem.BranchId);
        _originBranch.SelectionChanged += async (_, _) =>
        {
            if (!_loadingBranch)
            {
                await LoadBranchResourcesAsync();
            }
        };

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
        }
        else
        {
            _departure.Text = DateTime.Now.AddMinutes(5).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            _arrival.Text = DateTime.Now.AddHours(1).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            _distance.Text = "0";
        }

        return CreateFormGrid(
            150,
            ("Origin Branch", _originBranch, null),
            ("Vehicle", _vehicle, null),
            ("Driver", _driver, null),
            ("Origin", _origin, null),
            ("Destination", _destination, null),
            ("Destination Branch", _destinationBranch, null),
            ("Planned Departure", _departure, "Format: yyyy-MM-dd HH:mm"),
            ("Planned Arrival", _arrival, "Format: yyyy-MM-dd HH:mm"),
            ("Distance (km)", _distance, "Optional planned distance (leave 0 if unknown)."));
    }

    private async Task LoadOptionsAsync()
    {
        try
        {
            _loadingBranch = true;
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
                _loadingBranch = false;
                await LoadBranchResourcesAsync();
            }
            else
            {
                await using var db = DbContextFactory.Create();
                var savedTrip = await db.Trips
                    .AsNoTracking()
                    .Where(t => t.TripId == _existing.TripId)
                    .Select(t => new { t.OriginBranchId, t.DestinationBranchId, t.DistanceKm, t.VehicleId, t.DriverId })
                    .SingleOrDefaultAsync();

                var existingBranchId = savedTrip?.OriginBranchId
                    ?? branchOptions.FirstOrDefault(b => b.BranchName == _existing.OriginBranch)?.BranchId
                    ?? Session.CurrentUser?.BranchId
                    ?? 0;

                _originBranch.SelectedValue = existingBranchId;
                if (savedTrip?.DestinationBranchId is int destId)
                {
                    _destinationBranch.SelectedValue = destId;
                }
                _distance.Text = savedTrip?.DistanceKm is decimal km
                    ? km.ToString("0.##", CultureInfo.InvariantCulture)
                    : "0";

                _loadingBranch = false;
                await LoadBranchResourcesAsync(
                    preferredVehicleId: savedTrip?.VehicleId,
                    preferredDriverId: savedTrip?.DriverId);
            }
        }
        catch (Exception ex)
        {
            _loadingBranch = false;
            ExceptionHelper.Log(ex, "TripEditor LoadOptions");
            ShowError("Trip options could not be loaded. " + ExceptionHelper.ToFriendlyMessage(ex));
        }
    }

    private async Task LoadBranchResourcesAsync(int? preferredVehicleId = null, int? preferredDriverId = null)
    {
        if (_originBranch.SelectedValue is not int branchId) return;
        try
        {
            _loadingVehicle = true;
            _vehicles = await _lookupService.GetAvailableVehiclesAsync(branchId);
            _drivers = await _lookupService.GetActiveDriversAsync(branchId);
            _vehicle.ItemsSource = _vehicles.ToList();
            _driver.ItemsSource = _drivers.ToList();

            if (preferredVehicleId.HasValue)
            {
                _vehicle.SelectedValue = preferredVehicleId.Value;
            }
            else if (_existing is not null)
            {
                _vehicle.SelectedItem = _vehicles.FirstOrDefault(v => v.PlateNo == _existing.VehiclePlate);
            }

            if (_vehicle.SelectedIndex < 0 && _vehicles.Count > 0)
            {
                _vehicle.SelectedIndex = 0;
            }

            if (preferredDriverId.HasValue)
            {
                _driver.SelectedValue = preferredDriverId.Value;
            }
            else if (_existing is not null)
            {
                _driver.SelectedItem = _drivers.FirstOrDefault(d => d.FullName == _existing.DriverName);
            }

            if (_driver.SelectedIndex < 0 && _drivers.Count > 0)
            {
                _driver.SelectedIndex = 0;
            }

            _loadingVehicle = false;
            if (!preferredDriverId.HasValue && _existing is null)
            {
                await VehicleChangedAsync();
            }
        }
        catch (Exception ex)
        {
            _loadingVehicle = false;
            ExceptionHelper.Log(ex, "TripEditor LoadResources");
            ShowError("Branch vehicles and drivers could not be loaded. " + ExceptionHelper.ToFriendlyMessage(ex));
        }
    }

    private async Task VehicleChangedAsync()
    {
        if (_loadingVehicle || _vehicle.SelectedItem is not VehicleLookupItem vehicle) return;
        try
        {
            var current = await _lookupService.GetCurrentDriverForVehicleAsync(vehicle.VehicleId);
            if (current is not null)
            {
                _driver.SelectedValue = current.DriverId;
            }
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "TripEditor VehicleChanged");
        }
    }

    private async Task<bool> SaveAsync()
    {
        if (_originBranch.SelectedValue is not int branchId ||
            _vehicle.SelectedValue is not int vehicleId ||
            _driver.SelectedValue is not int driverId)
        {
            ShowError("Select an origin branch, vehicle, and driver.");
            return false;
        }
        if (!DateTime.TryParse(_departure.Text.Trim(), CultureInfo.CurrentCulture, DateTimeStyles.None, out var plannedDeparture) &&
            !DateTime.TryParse(_departure.Text.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out plannedDeparture))
        {
            ShowError("Enter a valid Planned Departure (yyyy-MM-dd HH:mm).");
            return false;
        }
        if (!DateTime.TryParse(_arrival.Text.Trim(), CultureInfo.CurrentCulture, DateTimeStyles.None, out var plannedArrival) &&
            !DateTime.TryParse(_arrival.Text.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out plannedArrival))
        {
            ShowError("Enter a valid Planned Arrival (yyyy-MM-dd HH:mm).");
            return false;
        }

        decimal? distance = null;
        if (!string.IsNullOrWhiteSpace(_distance.Text))
        {
            if ((!decimal.TryParse(_distance.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) &&
                 !decimal.TryParse(_distance.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out parsed)) || parsed < 0)
            {
                ShowError("Distance must be zero or greater.");
                return false;
            }
            if (parsed > 0) distance = parsed;
        }

        if (_vehicle.SelectedItem is VehicleLookupItem selectedVehicle &&
            selectedVehicle.Status != (int)VehicleStatus.Available &&
            MessageDialog.Confirm(this, "The selected vehicle is not Available right now. Continue scheduling anyway?", "Vehicle Warning") != MessageBoxResult.Yes)
        {
            return false;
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

            if (!result.Success)
            {
                ShowError(result.ErrorMessage ?? "The trip could not be saved.");
                return false;
            }
            return true;
        }
        catch (ArgumentException ex)
        {
            ShowError(ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            ShowError(ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Trip Save");
            ShowError("The trip could not be saved. " + ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
    }

    private sealed record BranchLookupOption(int? BranchId, string DisplayName);
}
