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
        : base(
            existing is null ? "Add Vehicle" : "Edit Vehicle",
            new Border(),
            primaryText: existing is null ? "Add Vehicle" : "Save Changes",
            subtitle: existing is null
                ? "Register a fleet vehicle and set its capacity and fuel baseline."
                : $"Update vehicle details for {existing.PlateNo}.")
    {
        _service = service;
        _existing = existing;
        Width = 540;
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

        var rows = new List<(string Label, UIElement Control, string? Hint)>
        {
            ("Plate No.", _plate, null),
            ("Vehicle Type", _type, null),
            ("Make / Model", _makeModel, "Optional (e.g., Isuzu Elf NHR)."),
            ("Capacity (kg)", _capacity, null),
            ("Reg. Expiry", _regExpiry, null),
            ("Expected km/L", _kmPerLiter, "Baseline used to detect abnormal fuel usage."),
            ("Odometer (km)", _odometer, null),
            ("Branch", _branch, null)
        };
        if (_existing is not null)
        {
            rows.Add(("Status", _status, null));
        }

        return CreateFormGrid(145, [.. rows]);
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
            ExceptionHelper.Log(ex, "VehicleEditor LoadBranches");
            ShowError("Branches could not be loaded. " + ExceptionHelper.ToFriendlyMessage(ex));
        }
    }

    private async Task<bool> SaveAsync()
    {
        if (_branch.SelectedItem is not BranchOption branch)
        {
            ShowError("Please select a branch.");
            return false;
        }
        if (_type.SelectedItem is not EnumOption<VehicleType> vtype)
        {
            ShowError("Please select a vehicle type.");
            return false;
        }
        if ((!decimal.TryParse(_capacity.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var capacity) &&
             !decimal.TryParse(_capacity.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out capacity)) || capacity <= 0)
        {
            ShowError("Capacity (kg) must be a positive number.");
            return false;
        }
        if (_regExpiry.SelectedDate is not DateTime regDate)
        {
            ShowError("Registration expiry date is required.");
            return false;
        }
        if ((!decimal.TryParse(_kmPerLiter.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var kmPerLiter) &&
             !decimal.TryParse(_kmPerLiter.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out kmPerLiter)) || kmPerLiter <= 0)
        {
            ShowError("Expected km/L must be a positive number.");
            return false;
        }
        if ((!int.TryParse(_odometer.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var odometer) &&
             !int.TryParse(_odometer.Text.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out odometer)) || odometer < 0)
        {
            ShowError("Current odometer must be a non-negative whole number.");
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
            ExceptionHelper.Log(ex, "Vehicle Save");
            ShowError("The vehicle could not be saved. " + ExceptionHelper.ToFriendlyMessage(ex));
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
