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
    private readonly TextBlock _vehicleInfo = new() { Foreground = (Brush)Application.Current.FindResource("MutedBrush"), TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _notes = new() { MaxLength = 500, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 72, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(10, 6, 10, 6) };

    public MaintenanceEditorDialog(MaintenanceService service, MaintenanceListItem? existing = null, MaintenanceRequest? prefill = null)
        : base(existing is null ? "Schedule Maintenance" : "Edit Maintenance", new Border(), "Save")
    {
        _service = service;
        _existing = existing;
        _prefill = prefill;
        Width = 560;
        Height = 470;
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

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());

        AddRow(grid, 0, "Vehicle", _vehicle, 48);
        AddRow(grid, 1, "Type", _type, 48);
        AddRow(grid, 2, "Scheduled date", _scheduledDate, 48);
        AddRow(grid, 3, "Due odometer (optional)", _dueOdometer, 48);

        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
        Grid.SetRow(_vehicleInfo, 4);
        Grid.SetColumn(_vehicleInfo, 1);
        _vehicleInfo.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(_vehicleInfo);

        AddRow(grid, 5, "Notes", _notes, 84);
        return grid;
    }

    private static void AddRow(Grid grid, int row, string labelText, Control control, double height)
    {
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(height) });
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
            MessageDialog.Error(this, "Maintenance vehicles could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Maintenance");
            DialogResult = false;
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
        _vehicleInfo.Text = $"Current odometer: {v.CurrentOdometer:N0} km; Last completed service: {(v.LastCompletedServiceDate?.ToString("yyyy-MM-dd") ?? "Never")}";
    }

    private async Task<bool> SaveAsync()
    {
        if (_vehicle.SelectedItem is not MaintenanceVehicleOption vehicle || _type.SelectedItem is not TypeOption type)
        {
            MessageDialog.Warning(this, "Vehicle and maintenance type are required.", "Maintenance");
            return false;
        }
        if (_scheduledDate.SelectedDate is not DateTime scheduledDate)
        {
            MessageDialog.Warning(this, "Scheduled date is required.", "Maintenance");
            return false;
        }

        int? dueOdometer = null;
        if (!string.IsNullOrWhiteSpace(_dueOdometer.Text))
        {
            if (!int.TryParse(_dueOdometer.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
            {
                MessageDialog.Warning(this, "Due odometer must be a positive whole number.", "Maintenance");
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
                MessageDialog.Warning(this, result.ErrorMessage ?? "Maintenance could not be saved.", "Maintenance");
                return false;
            }
            return true;
        }
        catch (ArgumentException ex)
        {
            MessageDialog.Warning(this, ExceptionHelper.ToFriendlyMessage(ex), "Maintenance");
            return false;
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Maintenance Save");
            MessageDialog.Error(this, "Maintenance could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Maintenance");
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
    private readonly TextBox _notes = new() { MaxLength = 500, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 72, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(10, 6, 10, 6) };

    public ServiceRecordRequest? Request { get; private set; }

    public RecordServiceDialog(MaintenanceListItem item)
        : base($"Record Service - {item.PlateNo}", new Border(), "Save")
    {
        _item = item;
        Width = 520;
        Height = 400;
        _odometer.Text = item.CurrentOdometer.ToString(CultureInfo.InvariantCulture);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        AddRow(grid, 0, "Completed date", _completedDate, 48);
        AddRow(grid, 1, "Odometer at service", _odometer, 48);
        AddRow(grid, 2, "Cost (optional)", _cost, 48);
        AddRow(grid, 3, "Notes (optional)", _notes, 84);
        DialogContentHost.Content = grid;
        ValidatePrimaryAsync = ValidateAsync;
    }

    private static void AddRow(Grid grid, int row, string labelText, Control control, double height)
    {
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(height) });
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

    private Task<bool> ValidateAsync()
    {
        if (_completedDate.SelectedDate is not DateTime completedDate)
        {
            MessageDialog.Warning(this, "Completed date is required.", "Record Service");
            return Task.FromResult(false);
        }
        if (completedDate.Date > DateTime.Today)
        {
            MessageDialog.Warning(this, "Completed date cannot be in the future.", "Record Service");
            return Task.FromResult(false);
        }
        if (!int.TryParse(_odometer.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var odometer) || odometer < 0)
        {
            MessageDialog.Warning(this, "Odometer at service is required and must be 0 or greater.", "Record Service");
            return Task.FromResult(false);
        }

        decimal? cost = null;
        if (!string.IsNullOrWhiteSpace(_cost.Text))
        {
            if ((!decimal.TryParse(_cost.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedCost) &&
                 !decimal.TryParse(_cost.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out parsedCost)) || parsedCost < 0)
            {
                MessageDialog.Warning(this, "Cost must be 0 or greater.", "Record Service");
                return Task.FromResult(false);
            }
            cost = parsedCost;
        }

        if (_notes.Text.Length > 500)
        {
            MessageDialog.Warning(this, "Notes cannot exceed 500 characters.", "Record Service");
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
        : base("Cancellation reason", new Border(), "OK")
    {
        Width = 440;
        Height = 220;
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "Enter the cancellation reason:", Margin = new Thickness(0, 0, 0, 8) });
        stack.Children.Add(_reason);
        DialogContentHost.Content = stack;
        ValidatePrimaryAsync = () =>
        {
            if (string.IsNullOrWhiteSpace(_reason.Text))
            {
                MessageDialog.Warning(this, "Cancellation reason is required.", "Maintenance");
                return Task.FromResult(false);
            }
            return Task.FromResult(true);
        };
    }
}
