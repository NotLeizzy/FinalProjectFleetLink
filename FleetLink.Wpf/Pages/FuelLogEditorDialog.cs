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
    private readonly TextBlock _expectedLabel = new();
    private readonly TextBlock _previousLabel = new();
    private readonly TextBlock _priceLabel = new();
    private bool _loading;

    public FuelLogEditorDialog(FuelMonitorService service, FuelLogEditItem? existing = null)
        : base(existing is null ? "Record Fuel Usage" : "Edit Fuel Usage", new Border(), "Save")
    {
        _service = service;
        _existing = existing;
        Width = 560;
        Height = 560;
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
            if (!_loading && _vehicle.SelectedItem is FuelLogVehicleOption v &&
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

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());

        AddControlRow(grid, 0, "Vehicle", _vehicle);
        AddControlRow(grid, 1, "Trip (optional)", _trip);
        AddControlRow(grid, 2, "Fuel date & time", _fuelDate);
        AddControlRow(grid, 3, "Liters", _liters);
        AddControlRow(grid, 4, "Total cost", _totalCost);
        AddControlRow(grid, 5, "Odometer", _odometer);
        AddTextRow(grid, 6, "Expected km/L", _expectedLabel);
        AddTextRow(grid, 7, "Previous fuel log", _previousLabel);
        AddTextRow(grid, 8, "Cost per liter", _priceLabel);

        return grid;
    }

    private static void AddControlRow(Grid grid, int row, string labelText, Control control)
    {
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
        var label = new TextBlock
        {
            Text = labelText,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)Application.Current.FindResource("MutedBrush")
        };
        Grid.SetRow(label, row);
        grid.Children.Add(label);
        control.Margin = new Thickness(0, 4, 0, 4);
        Grid.SetRow(control, row);
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);
    }

    private static void AddTextRow(Grid grid, int row, string labelText, TextBlock valueText)
    {
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });
        var label = new TextBlock
        {
            Text = labelText,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)Application.Current.FindResource("MutedBrush")
        };
        Grid.SetRow(label, row);
        grid.Children.Add(label);
        valueText.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetRow(valueText, row);
        Grid.SetColumn(valueText, 1);
        grid.Children.Add(valueText);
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
            MessageDialog.Error(this, "Fuel vehicles could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Fuel");
            DialogResult = false;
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
            MessageDialog.Error(this, "Trips could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Fuel");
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
                ? $"{previous.Odometer:N0} km on {previous.FuelDate:yyyy-MM-dd HH:mm}"
                : "None (first log)";
        }
        catch (Exception ex)
        {
            _previousLabel.Text = "Unavailable";
            MessageDialog.Error(this, "Previous fuel log could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Fuel");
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
            _priceLabel.Text = "-";
        }
    }

    private async Task<bool> SaveAsync()
    {
        if (_vehicle.SelectedItem is not FuelLogVehicleOption vehicle)
        {
            MessageDialog.Warning(this, "Vehicle is required.", "Validation Error");
            return false;
        }
        if (!TryParseDateTime(_fuelDate.Text, out var fuelDate))
        {
            MessageDialog.Warning(this, "Fuel date is required (yyyy-MM-dd HH:mm).", "Validation Error");
            return false;
        }
        if (!TryParseDecimal(_liters.Text, out var liters))
        {
            MessageDialog.Warning(this, "Liters must be greater than zero.", "Validation Error");
            return false;
        }
        if (!TryParseDecimal(_totalCost.Text, out var totalCost))
        {
            MessageDialog.Warning(this, "Total cost must be zero or greater and have no more than two decimal places.", "Validation Error");
            return false;
        }
        if (!int.TryParse(_odometer.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var odometer))
        {
            MessageDialog.Warning(this, "Odometer must be zero or greater.", "Validation Error");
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
            MessageDialog.Warning(this, ExceptionHelper.ToFriendlyMessage(ex), "Fuel");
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
                MessageDialog.Warning(this, ExceptionHelper.ToFriendlyMessage(ex), "Fuel");
                return false;
            }
        }

        if (!result.Success)
        {
            MessageDialog.Warning(this, result.ErrorMessage ?? "Fuel log could not be saved.", "Fuel");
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
