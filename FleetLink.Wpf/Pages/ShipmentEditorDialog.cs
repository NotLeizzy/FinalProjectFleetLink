using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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
        : base(existing is null ? "Add Shipment" : "Edit Shipment", new Border(), "Save")
    {
        _service = service;
        _existing = existing;
        Width = 540;
        Height = 470;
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

        return GridOf(
            ("Branch", _branch),
            ("Reference No", _reference),
            ("Description", _description),
            ("Weight (kg)", _weight),
            ("Cargo Type", _cargoType),
            ("Origin", _origin),
            ("Destination", _destination));
    }

    private static Grid GridOf(params (string Label, Control Control)[] fields)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < fields.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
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
            MessageDialog.Error(this, "Shipment options could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Shipment Error");
            DialogResult = false;
        }
    }

    private async Task<bool> SaveAsync()
    {
        if (_branch.SelectedValue is not int branchId || _cargoType.SelectedItem is not CargoOption cargo)
        {
            MessageDialog.Warning(this, "Select a branch and cargo type.", "Validation Error");
            return false;
        }
        if (!decimal.TryParse(_weight.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var weight) &&
            !decimal.TryParse(_weight.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out weight))
        {
            MessageDialog.Warning(this, "Weight must be greater than zero.", "Validation Error");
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
                MessageDialog.Warning(this, result.ErrorMessage ?? "The shipment could not be saved.", "Shipment Error");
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
            ExceptionHelper.Log(ex, "Shipment Save");
            MessageDialog.Error(this, "The shipment could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Shipment Error");
            return false;
        }
    }

    private sealed record CargoOption(CargoType Value, string Display)
    {
        public override string ToString() => Display;
    }
}
