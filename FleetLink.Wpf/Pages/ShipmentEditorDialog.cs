using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public sealed class ShipmentEditorDialog : DialogWindow
{
    private readonly ShipmentService _service;
    private readonly ShipmentListItem? _existing;

    private readonly ComboBox _branch = new();
    private readonly TextBox _reference = new() { MaxLength = 30, CharacterCasing = CharacterCasing.Upper };
    private readonly TextBox _description = new() { MaxLength = 200 };
    private readonly TextBox _weight = new() { MaxLength = 14 };
    private readonly ComboBox _cargoType = new();
    private readonly TextBox _origin = new() { MaxLength = 150 };
    private readonly TextBox _destination = new() { MaxLength = 150 };

    public ShipmentEditorDialog(ShipmentService service, ShipmentListItem? existing = null)
        : base(
            existing is null ? "Add Shipment" : "Edit Shipment",
            new Border(),
            primaryText: existing is null ? "Create Shipment" : "Save Changes",
            subtitle: existing is null
                ? "Create a pending shipment ready for trip assignment."
                : $"Update pending shipment {existing.ReferenceNo}.")
    {
        _service = service;
        _existing = existing;
        Width = 540;
        DialogContentHost.Content = BuildContent();
        ValidatePrimaryAsync = SaveAsync;
        Loaded += async (_, _) => await LoadOptionsAsync();
    }

    private UIElement BuildContent()
    {
        foreach (CargoType ct in Enum.GetValues<CargoType>())
        {
            _cargoType.Items.Add(new CargoOption(ct, ct.ToString()));
        }
        _cargoType.SelectedIndex = 0;

        if (_existing is not null)
        {
            _reference.Text = _existing.ReferenceNo;
            _description.Text = _existing.Description;
            _weight.Text = _existing.WeightKg.ToString("0.##", CultureInfo.InvariantCulture);
            _origin.Text = _existing.Origin;
            _destination.Text = _existing.Destination;
            for (var i = 0; i < _cargoType.Items.Count; i++)
            {
                if (_cargoType.Items[i] is CargoOption co && co.Value == _existing.CargoType)
                {
                    _cargoType.SelectedIndex = i;
                    break;
                }
            }
        }
        else
        {
            _weight.Text = "1";
        }

        return CreateFormGrid(
            135,
            ("Branch", _branch, null),
            ("Reference No", _reference, null),
            ("Description", _description, null),
            ("Weight (kg)", _weight, null),
            ("Cargo Type", _cargoType, null),
            ("Origin", _origin, null),
            ("Destination", _destination, null));
    }

    private async Task LoadOptionsAsync()
    {
        try
        {
            var branches = await BranchFilterService.GetOptionsAsync(Module.Shipments);
            _branch.ItemsSource = branches.Where(o => o.BranchId.HasValue).ToList();
            _branch.DisplayMemberPath = nameof(BranchFilterOption.DisplayName);
            _branch.SelectedValuePath = nameof(BranchFilterOption.BranchId);
            _branch.IsEnabled = Session.IsHeadOffice;

            if (_existing is null)
            {
                _reference.Text = await _service.GetSuggestedReferenceAsync();
                if (!Session.IsHeadOffice && Session.CurrentUser?.BranchId.HasValue == true)
                {
                    _branch.SelectedValue = Session.CurrentUser.BranchId.Value;
                }
                else if (_branch.Items.Count > 0)
                {
                    _branch.SelectedIndex = 0;
                }
            }
            else
            {
                _branch.SelectedValue = _existing.BranchId;
            }
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "ShipmentEditor LoadOptions");
            ShowError("Shipment options could not be loaded. " + ExceptionHelper.ToFriendlyMessage(ex));
        }
    }

    private async Task<bool> SaveAsync()
    {
        if (_branch.SelectedValue is not int branchId || _cargoType.SelectedItem is not CargoOption cargo)
        {
            ShowError("Select a branch and cargo type.");
            return false;
        }
        if ((!decimal.TryParse(_weight.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var weight) &&
             !decimal.TryParse(_weight.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out weight)) || weight <= 0)
        {
            ShowError("Weight must be greater than zero.");
            return false;
        }

        try
        {
            var request = new ShipmentRequest(
                branchId,
                _reference.Text,
                _description.Text,
                weight,
                cargo.Value,
                _origin.Text,
                _destination.Text);
            var result = _existing is null
                ? await _service.CreateAsync(request)
                : await _service.UpdateAsync(_existing.ShipmentId, request);
            if (!result.Success)
            {
                ShowError(result.ErrorMessage ?? "The shipment could not be saved.");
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
            ExceptionHelper.Log(ex, "Shipment Save");
            ShowError("The shipment could not be saved. " + ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
    }

    private sealed record CargoOption(CargoType Value, string Display)
    {
        public override string ToString() => Display;
    }
}
