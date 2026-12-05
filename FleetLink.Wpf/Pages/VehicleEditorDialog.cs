using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public sealed class VehicleEditorDialog : DialogWindow
{
    private readonly VehicleService _service;
    private readonly VehicleListItem? _existing;

    private readonly TextBox _plate = new() { MaxLength = 15, CharacterCasing = CharacterCasing.Upper };
    private readonly ComboBox _type = new();
    private readonly TextBox _makeModel = new() { MaxLength = 100 };
    private readonly TextBox _capacity = new() { MaxLength = 12 };
    private readonly DatePicker _regExpiry = new() { SelectedDate = DateTime.Today };
    private readonly TextBox _kmPerLiter = new() { MaxLength = 10 };
    private readonly TextBox _odometer = new() { MaxLength = 10 };
    private readonly ComboBox _branch = new();
    private readonly ComboBox _status = new();

    public VehicleEditorDialog(VehicleService service, VehicleListItem? existing = null)
        : base(existing is null ? "Add Vehicle" : "Edit Vehicle", new Border(), "Save")
    {
        _service = service;
        _existing = existing;
        Width = 540;
        Height = existing is null ? 540 : 590;
        DialogContentHost.Content = BuildContent();
        ValidatePrimaryAsync = SaveAsync;
        Loaded += async (_, _) => await LoadBranchesAsync();
    }

    private UIElement BuildContent()
    {
        foreach (VehicleType vt in Enum.GetValues<VehicleType>())
        {
            _type.Items.Add(new EnumOption<VehicleType>(vt, VehicleService.ToVehicleTypeName((int)vt)));
        }
        _type.SelectedIndex = 0;

        foreach (VehicleStatus vs in Enum.GetValues<VehicleStatus>())
        {
            _status.Items.Add(new EnumOption<VehicleStatus>(vs, VehicleService.ToStatusName((int)vs)));
        }
        _status.SelectedIndex = 0;

        if (_existing is not null)
        {
            _plate.Text = _existing.PlateNo;
            _makeModel.Text = _existing.MakeModel ?? string.Empty;
            _capacity.Text = _existing.CapacityKg.ToString("0.##", CultureInfo.InvariantCulture);
            _regExpiry.SelectedDate = _existing.RegistrationExpiry.ToDateTime(TimeOnly.MinValue);
            _kmPerLiter.Text = _existing.ExpectedKmPerLiter.ToString("0.##", CultureInfo.InvariantCulture);
            _odometer.Text = _existing.CurrentOdometer.ToString(CultureInfo.InvariantCulture);

            SelectEnum<VehicleType>(_type, _existing.VehicleTypeCode);
            SelectEnum<VehicleStatus>(_status, _existing.StatusCode);
        }
        else
        {
            _capacity.Text = "0";
            _kmPerLiter.Text = "0";
            _odometer.Text = "0";
        }

        var fields = new List<(string Label, Control Control)>
        {
            ("Plate No.", _plate),
            ("Vehicle Type", _type),
            ("Make / Model", _makeModel),
            ("Capacity (kg)", _capacity),
            ("Reg. Expiry", _regExpiry),
            ("Expected km/L", _kmPerLiter),
            ("Odometer (km)", _odometer),
            ("Branch", _branch)
        };
        if (_existing is not null)
        {
            fields.Add(("Status", _status));
        }

        return GridOf([.. fields]);
    }

    private static Grid GridOf(params (string Label, Control Control)[] fields)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < fields.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
            var label = new TextBlock
            {
                Text = fields[i].Label,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (System.Windows.Media.Brush)Application.Current.FindResource("MutedBrush")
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

    private async Task LoadBranchesAsync()
    {
        try
        {
            var branches = await _service.GetActiveBranchesAsync();
            _branch.ItemsSource = branches.Select(b => new BranchOption(b.BranchId, $"{b.BranchCode} – {b.BranchName}")).ToList();
            _branch.DisplayMemberPath = nameof(BranchOption.Display);
            _branch.SelectedValuePath = nameof(BranchOption.Id);

            if (_existing is not null)
            {
                _branch.SelectedValue = _existing.BranchId;
            }
            else if (_branch.Items.Count > 0)
            {
                _branch.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            MessageDialog.Error(this, "Branches could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Load Error");
        }
    }

    private async Task<bool> SaveAsync()
    {
        if (_branch.SelectedItem is not BranchOption branch)
        {
            MessageDialog.Warning(this, "Please select a branch.", "Validation Error");
            return false;
        }
        if (_type.SelectedItem is not EnumOption<VehicleType> vtype)
        {
            MessageDialog.Warning(this, "Please select a vehicle type.", "Validation Error");
            return false;
        }
        if (!decimal.TryParse(_capacity.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var capacity) &&
            !decimal.TryParse(_capacity.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out capacity))
        {
            MessageDialog.Warning(this, "Capacity (kg) must be a positive number.", "Validation Error");
            return false;
        }
        if (_regExpiry.SelectedDate is not DateTime regDate)
        {
            MessageDialog.Warning(this, "Registration expiry date is required.", "Validation Error");
            return false;
        }
        if (!decimal.TryParse(_kmPerLiter.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var kmPerLiter) &&
            !decimal.TryParse(_kmPerLiter.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out kmPerLiter))
        {
            MessageDialog.Warning(this, "Expected km/L must be a positive number.", "Validation Error");
            return false;
        }
        if (!int.TryParse(_odometer.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var odometer) &&
            !int.TryParse(_odometer.Text.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out odometer))
        {
            MessageDialog.Warning(this, "Current odometer must be a non-negative whole number.", "Validation Error");
            return false;
        }

        var statusCode = (int)VehicleStatus.Available;
        if (_existing is not null && _status.SelectedItem is EnumOption<VehicleStatus> vs)
        {
            statusCode = (int)vs.Value;
        }

        try
        {
            var request = new VehicleRequest(
                branch.Id,
                _plate.Text,
                (int)vtype.Value,
                _makeModel.Text,
                capacity,
                DateOnly.FromDateTime(regDate),
                kmPerLiter,
                odometer,
                statusCode);

            if (_existing is null)
            {
                await _service.CreateAsync(request);
            }
            else
            {
                await _service.UpdateAsync(_existing.VehicleId, request);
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
            ExceptionHelper.Log(ex, "Vehicle Save");
            MessageDialog.Error(this, "The vehicle could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Save Error");
            return false;
        }
    }

    private static void SelectEnum<T>(ComboBox combo, int code) where T : struct, Enum
    {
        for (var i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is EnumOption<T> item && Convert.ToInt32(item.Value) == code)
            {
                combo.SelectedIndex = i;
                return;
            }
        }
    }

    private sealed record EnumOption<T>(T Value, string Display) where T : struct, Enum
    {
        public override string ToString() => Display;
    }

    private sealed record BranchOption(int Id, string Display);
}
