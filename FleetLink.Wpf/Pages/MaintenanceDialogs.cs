using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public sealed class MaintenanceEditorDialog : DialogWindow
{
    private readonly MaintenanceService _service;
    private readonly MaintenanceListItem? _existing;
    private readonly MaintenanceRequest? _prefill;

    private readonly ComboBox _vehicle = new();
    private readonly ComboBox _type = new();
    private readonly DatePicker _scheduledDate = new();
    private readonly TextBox _dueOdometer = new() { MaxLength = 12 };
    private readonly TextBlock _vehicleInfo = new() { Foreground = (Brush)Application.Current.FindResource("MutedBrush"), FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _notes = new() { MaxLength = 500, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 76, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(10, 6, 10, 6) };

    public MaintenanceEditorDialog(MaintenanceService service, MaintenanceListItem? existing = null, MaintenanceRequest? prefill = null)
        : base(
            existing is null ? "Schedule Maintenance" : "Edit Maintenance",
            new Border(),
            primaryText: existing is null ? "Schedule" : "Save Changes",
            subtitle: existing is null
                ? "Plan preventive or corrective vehicle maintenance."
                : $"Update scheduled maintenance for {existing.PlateNo}.")
    {
        _service = service;
        _existing = existing;
        _prefill = prefill;
        Width = 560;
        DialogContentHost.Content = BuildContent();
        ValidatePrimaryAsync = SaveAsync;
        Loaded += async (_, _) => await LoadVehiclesAsync();
    }

    private UIElement BuildContent()
    {
        _vehicle.DisplayMemberPath = nameof(MaintenanceVehicleOption.PlateNo);
        _vehicle.SelectedValuePath = nameof(MaintenanceVehicleOption.VehicleId);
        _vehicle.SelectionChanged += (_, _) => UpdateVehicleInfo();

        foreach (MaintenanceType mt in Enum.GetValues<MaintenanceType>())
        {
            _type.Items.Add(new TypeOption(mt, mt.ToString()));
        }
        _type.SelectedIndex = 0;

        _scheduledDate.SelectedDate = _prefill?.ScheduledDate.ToDateTime(TimeOnly.MinValue)
            ?? (_existing is null ? DateTime.Today : _existing.ScheduledDate.ToDateTime(TimeOnly.MinValue));
        _dueOdometer.Text = (_prefill?.DueOdometer ?? _existing?.DueOdometer)?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        _notes.Text = _prefill?.Notes ?? _existing?.Notes ?? string.Empty;

        var grid = CreateFormGrid(
            165,
            ("Vehicle", _vehicle, null),
            ("Type", _type, null),
            ("Scheduled date", _scheduledDate, null),
            ("Due odometer (optional)", _dueOdometer, null),
            ("Notes", _notes, "Optional service scope or remarks (max 500 chars)."));

        grid.RowDefinitions.Insert(4, new RowDefinition { Height = GridLength.Auto });
        foreach (UIElement child in grid.Children)
        {
            var r = Grid.GetRow(child);
            if (r >= 4) Grid.SetRow(child, r + 1);
        }
        _vehicleInfo.Margin = new Thickness(2, 2, 0, 6);
        Grid.SetRow(_vehicleInfo, 4);
        Grid.SetColumn(_vehicleInfo, 1);
        grid.Children.Add(_vehicleInfo);

        return grid;
    }

    private async Task LoadVehiclesAsync()
    {
        try
        {
            var vehicles = await _service.GetVehicleOptionsAsync();
            _vehicle.ItemsSource = vehicles.ToList();
            if (_existing is not null)
            {
                _vehicle.SelectedValue = _existing.VehicleId;
                SelectType(_existing.MaintenanceType);
            }
            else if (_prefill is not null)
            {
                _vehicle.SelectedValue = _prefill.VehicleId;
                SelectType(_prefill.MaintenanceType);
            }
            else if (_vehicle.Items.Count > 0)
            {
                _vehicle.SelectedIndex = 0;
            }
            UpdateVehicleInfo();
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "MaintenanceEditor LoadVehicles");
            ShowError("Maintenance vehicles could not be loaded. " + ExceptionHelper.ToFriendlyMessage(ex));
        }
    }

    private void SelectType(MaintenanceType type)
    {
        for (var i = 0; i < _type.Items.Count; i++)
        {
            if (_type.Items[i] is TypeOption opt && opt.Value == type)
            {
                _type.SelectedIndex = i;
                return;
            }
        }
    }

    private void UpdateVehicleInfo()
    {
        if (_vehicle.SelectedItem is not MaintenanceVehicleOption v)
        {
            _vehicleInfo.Text = string.Empty;
            return;
        }
        _vehicleInfo.Text = $"Current odometer: {v.CurrentOdometer:N0} km  •  Last service: {(v.LastCompletedServiceDate?.ToString("dd MMM yyyy") ?? "Never")}";
    }

    private async Task<bool> SaveAsync()
    {
        if (_vehicle.SelectedItem is not MaintenanceVehicleOption vehicle || _type.SelectedItem is not TypeOption type)
        {
            ShowError("Vehicle and maintenance type are required.");
            return false;
        }
        if (_scheduledDate.SelectedDate is not DateTime scheduledDate)
        {
            ShowError("Scheduled date is required.");
            return false;
        }

        int? dueOdometer = null;
        if (!string.IsNullOrWhiteSpace(_dueOdometer.Text))
        {
            if (!int.TryParse(_dueOdometer.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
            {
                ShowError("Due odometer must be a positive whole number.");
                return false;
            }
            dueOdometer = parsed;
        }

        var request = new MaintenanceRequest(
            vehicle.VehicleId,
            type.Value,
            DateOnly.FromDateTime(scheduledDate.Date),
            dueOdometer,
            _notes.Text);

        try
        {
            var result = _existing is null
                ? await _service.ScheduleAsync(request)
                : await _service.EditAsync(_existing.MaintenanceId, request);
            if (!result.Success)
            {
                ShowError(result.ErrorMessage ?? "Maintenance could not be saved.");
                return false;
            }
            return true;
        }
        catch (ArgumentException ex)
        {
            ShowError(ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Maintenance Save");
            ShowError("Maintenance could not be saved. " + ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
    }

    private sealed record TypeOption(MaintenanceType Value, string Display)
    {
        public override string ToString() => Display;
    }
}

public sealed class RecordServiceDialog : DialogWindow
{
    private readonly MaintenanceListItem _item;
    private readonly DatePicker _completedDate = new() { SelectedDate = DateTime.Today, DisplayDateEnd = DateTime.Today };
    private readonly TextBox _odometer = new() { MaxLength = 12 };
    private readonly TextBox _cost = new() { MaxLength = 14 };
    private readonly TextBox _notes = new() { MaxLength = 500, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 76, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(10, 6, 10, 6) };

    public ServiceRecordRequest? Request { get; private set; }

    public RecordServiceDialog(MaintenanceListItem item)
        : base(
            $"Record Service — {item.PlateNo}",
            new Border(),
            primaryText: "Complete Service",
            subtitle: $"Record completion details for {item.MaintenanceType} maintenance.")
    {
        _item = item;
        Width = 530;
        _odometer.Text = item.CurrentOdometer.ToString(CultureInfo.InvariantCulture);

        DialogContentHost.Content = CreateFormGrid(
            155,
            ("Completed date", _completedDate, null),
            ("Odometer at service", _odometer, $"Current vehicle odometer: {item.CurrentOdometer:N0} km."),
            ("Cost (optional)", _cost, "Amount in PHP (₱)."),
            ("Notes (optional)", _notes, "Max 500 characters."));
        ValidatePrimaryAsync = ValidateAsync;
    }

    private Task<bool> ValidateAsync()
    {
        if (_completedDate.SelectedDate is not DateTime completedDate)
        {
            ShowError("Completed date is required.");
            return Task.FromResult(false);
        }
        if (completedDate.Date > DateTime.Today)
        {
            ShowError("Completed date cannot be in the future.");
            return Task.FromResult(false);
        }
        if (!int.TryParse(_odometer.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var odometer) || odometer < 0)
        {
            ShowError("Odometer at service is required and must be 0 or greater.");
            return Task.FromResult(false);
        }

        decimal? cost = null;
        if (!string.IsNullOrWhiteSpace(_cost.Text))
        {
            if ((!decimal.TryParse(_cost.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedCost) &&
                 !decimal.TryParse(_cost.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out parsedCost)) || parsedCost < 0)
            {
                ShowError("Cost must be 0 or greater.");
                return Task.FromResult(false);
            }
            cost = parsedCost;
        }

        if (_notes.Text.Length > 500)
        {
            ShowError("Notes cannot exceed 500 characters.");
            return Task.FromResult(false);
        }

        if (odometer < _item.CurrentOdometer)
        {
            if (MessageDialog.Confirm(this, $"The odometer at service is below the vehicle's current odometer ({_item.CurrentOdometer:N0}). This record looks back-dated. Continue?", "Confirm back-dated odometer") != MessageBoxResult.Yes)
            {
                return Task.FromResult(false);
            }
        }

        Request = new ServiceRecordRequest(DateOnly.FromDateTime(completedDate.Date), odometer, cost, _notes.Text);
        return Task.FromResult(true);
    }
}

public sealed class CancelMaintenanceDialog : DialogWindow
{
    private readonly TextBox _reason = new() { MaxLength = 250 };
    public string Reason => _reason.Text.Trim();

    public CancelMaintenanceDialog()
        : base(
            "Cancel Maintenance",
            new Border(),
            primaryText: "Confirm Cancel",
            subtitle: "Provide a reason for cancelling this maintenance record.")
    {
        Width = 480;
        DialogContentHost.Content = CreateFormGrid(
            135,
            ("Reason", _reason, "Required (max 250 characters)."));
        ValidatePrimaryAsync = () =>
        {
            if (string.IsNullOrWhiteSpace(_reason.Text))
            {
                ShowError("Cancellation reason is required.");
                return Task.FromResult(false);
            }
            return Task.FromResult(true);
        };
    }
}
