using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public sealed class FuelLogEditorDialog : DialogWindow
{
    private sealed record TripChoice(int? TripId, string DisplayName);

    private readonly FuelMonitorService _service;
    private readonly FuelLogEditItem? _existing;

    private readonly ComboBox _vehicle = new();
    private readonly ComboBox _trip = new();
    private readonly TextBox _fuelDate = new() { MaxLength = 20 };
    private readonly TextBox _liters = new() { MaxLength = 14 };
    private readonly TextBox _totalCost = new() { MaxLength = 14 };
    private readonly TextBox _odometer = new() { MaxLength = 12 };
    private readonly TextBlock _expectedLabel = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _previousLabel = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _priceLabel = new() { VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };
    private bool _loading;

    public FuelLogEditorDialog(FuelMonitorService service, FuelLogEditItem? existing = null)
        : base(
            existing is null ? "Record Fuel Usage" : "Edit Fuel Usage",
            new Border(),
            primaryText: existing is null ? "Record Fuel" : "Save Changes",
            subtitle: existing is null
                ? "Log a vehicle fuel fill-up and calculate fuel efficiency."
                : "Update fuel log entry and recalculate efficiency.")
    {
        _service = service;
        _existing = existing;
        Width = 560;
        DialogContentHost.Content = BuildContent();
        ValidatePrimaryAsync = SaveAsync;
        Loaded += async (_, _) => await LoadVehiclesAsync();
    }

    private UIElement BuildContent()
    {
        _vehicle.DisplayMemberPath = nameof(FuelLogVehicleOption.PlateNo);
        _vehicle.SelectedValuePath = nameof(FuelLogVehicleOption.VehicleId);
        _vehicle.SelectionChanged += async (_, _) => { if (!_loading) await VehicleChangedAsync(); };

        _trip.DisplayMemberPath = nameof(TripChoice.DisplayName);
        _trip.SelectedValuePath = nameof(TripChoice.TripId);

        var now = DateTime.Now;
        var initialDate = _existing?.FuelDate ?? new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0);
        _fuelDate.Text = initialDate.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        _fuelDate.LostFocus += async (_, _) =>
        {
            if (!_loading && IsLoaded && DialogResult is null &&
                _vehicle.SelectedItem is FuelLogVehicleOption v &&
                TryParseDateTime(_fuelDate.Text, out var dt))
            {
                await UpdatePreviousAsync(v.VehicleId, dt);
            }
        };

        if (_existing is not null)
        {
            _vehicle.IsEnabled = false;
            _liters.Text = _existing.Liters.ToString("0.##", CultureInfo.InvariantCulture);
            _totalCost.Text = _existing.TotalCost.ToString("0.00", CultureInfo.InvariantCulture);
            _odometer.Text = _existing.Odometer.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            _liters.Text = "0";
            _totalCost.Text = "0.00";
            _odometer.Text = "0";
        }

        _liters.TextChanged += (_, _) => UpdatePriceLabel();
        _totalCost.TextChanged += (_, _) => UpdatePriceLabel();

        var grid = CreateFormGrid(
            155,
            ("Vehicle", _vehicle, null),
            ("Trip (optional)", _trip, null),
            ("Fuel date & time", _fuelDate, "Format: yyyy-MM-dd HH:mm"),
            ("Liters", _liters, null),
            ("Total cost (₱)", _totalCost, null),
            ("Odometer (km)", _odometer, null),
            ("Expected km/L", _expectedLabel, null),
            ("Previous fuel log", _previousLabel, null),
            ("Cost per liter", _priceLabel, null));

        return grid;
    }

    private async Task LoadVehiclesAsync()
    {
        try
        {
            _loading = true;
            var vehicles = await _service.GetFuelLogVehicleOptionsAsync();
            _vehicle.ItemsSource = vehicles.ToList();
            if (_existing is not null)
            {
                _vehicle.SelectedValue = _existing.VehicleId;
            }
            else if (vehicles.Count > 0)
            {
                _vehicle.SelectedIndex = 0;
            }
            _loading = false;
            await VehicleChangedAsync();
        }
        catch (Exception ex)
        {
            _loading = false;
            ExceptionHelper.Log(ex, "FuelLogEditor LoadVehicles");
            ShowError("Fuel vehicles could not be loaded. " + ExceptionHelper.ToFriendlyMessage(ex));
        }
    }

    private async Task VehicleChangedAsync()
    {
        if (_vehicle.SelectedItem is not FuelLogVehicleOption vehicle) return;
        _expectedLabel.Text = $"{vehicle.ExpectedKmPerLiter:0.##} km/L";
        if (_existing is null)
        {
            _odometer.Text = vehicle.CurrentOdometer.ToString(CultureInfo.InvariantCulture);
        }

        try
        {
            var trips = await _service.GetFuelLogTripOptionsAsync(vehicle.VehicleId);
            var choices = new[] { new TripChoice(null, "No trip") }
                .Concat(trips.Select(t => new TripChoice(t.TripId, $"Trip {t.TripId}: {t.PlannedDeparture:yyyy-MM-dd HH:mm} ({t.Status})")))
                .ToList();
            _trip.ItemsSource = choices;
            if (_existing?.TripId is int tripId)
            {
                _trip.SelectedValue = tripId;
            }
            else
            {
                _trip.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "FuelLogEditor LoadTrips");
            ShowError("Trips could not be loaded. " + ExceptionHelper.ToFriendlyMessage(ex));
        }

        if (TryParseDateTime(_fuelDate.Text, out var dt))
        {
            await UpdatePreviousAsync(vehicle.VehicleId, dt);
        }
        UpdatePriceLabel();
    }

    private async Task UpdatePreviousAsync(int vehicleId, DateTime fuelDate)
    {
        try
        {
            var previous = await _service.GetPreviousFuelLogAsync(vehicleId, fuelDate, _existing?.FuelLogId);
            _previousLabel.Text = previous.Odometer.HasValue
                ? $"{previous.Odometer:N0} km on {previous.FuelDate:dd MMM yyyy, HH:mm}"
                : "None (first log)";
        }
        catch (Exception ex)
        {
            _previousLabel.Text = "Unavailable";
            ExceptionHelper.Log(ex, "FuelLogEditor PreviousLog");
        }
    }

    private void UpdatePriceLabel()
    {
        if (TryParseDecimal(_liters.Text, out var liters) && liters > 0 &&
            TryParseDecimal(_totalCost.Text, out var totalCost) && totalCost >= 0)
        {
            _priceLabel.Text = $"₱{totalCost / liters:N2} per liter";
        }
        else
        {
            _priceLabel.Text = "—";
        }
    }

    private async Task<bool> SaveAsync()
    {
        if (_vehicle.SelectedItem is not FuelLogVehicleOption vehicle)
        {
            ShowError("Vehicle is required.");
            return false;
        }
        if (!TryParseDateTime(_fuelDate.Text, out var fuelDate))
        {
            ShowError("Fuel date is required (yyyy-MM-dd HH:mm).");
            return false;
        }
        if (!TryParseDecimal(_liters.Text, out var liters) || liters <= 0)
        {
            ShowError("Liters must be greater than zero.");
            return false;
        }
        if (!TryParseDecimal(_totalCost.Text, out var totalCost) || totalCost < 0)
        {
            ShowError("Total cost must be zero or greater and have no more than two decimal places.");
            return false;
        }
        if (!int.TryParse(_odometer.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var odometer) || odometer < 0)
        {
            ShowError("Odometer must be zero or greater.");
            return false;
        }

        var tripId = (_trip.SelectedItem as TripChoice)?.TripId;
        var request = new FuelLogRequest(vehicle.VehicleId, tripId, fuelDate, liters, totalCost, odometer);

        FuelLogAddResult result;
        try
        {
            result = _existing is null
                ? await _service.AddAsync(request)
                : await _service.UpdateAsync(_existing.FuelLogId, request);
        }
        catch (Exception ex)
        {
            ShowError(ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }

        if (!result.Success && result.Warnings is { Count: > 0 } warnings)
        {
            if (MessageDialog.Confirm(this, string.Join("\n", warnings) + "\n\nContinue saving?", "Fuel warnings") != MessageBoxResult.Yes)
            {
                return false;
            }
            try
            {
                result = _existing is null
                    ? await _service.AddAsync(request, confirmWarnings: true)
                    : await _service.UpdateAsync(_existing.FuelLogId, request, confirmWarnings: true);
            }
            catch (Exception ex)
            {
                ShowError(ExceptionHelper.ToFriendlyMessage(ex));
                return false;
            }
        }

        if (!result.Success)
        {
            ShowError(result.ErrorMessage ?? "Fuel log could not be saved.");
            return false;
        }

        if (result.IsAbnormal)
        {
            MessageDialog.Warning(this, $"Abnormal fuel use: {result.KmPerLiter:0.##} km/L vs expected {result.ExpectedKmPerLiter:0.##} km/L", "Abnormal fuel use");
        }

        return true;
    }

    private static bool TryParseDateTime(string text, out DateTime dt) =>
        DateTime.TryParse(text.Trim(), CultureInfo.CurrentCulture, DateTimeStyles.None, out dt) ||
        DateTime.TryParse(text.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out dt);

    private static bool TryParseDecimal(string text, out decimal value) =>
        decimal.TryParse(text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out value) ||
        decimal.TryParse(text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out value);
}
