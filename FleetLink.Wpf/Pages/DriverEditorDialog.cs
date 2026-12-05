using System.Windows;
using System.Windows.Controls;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public sealed class DriverEditorDialog : DialogWindow
{
    private readonly DriverService _service;
    private readonly DriverListItem? _existing;

    private readonly TextBox _fullName = new() { MaxLength = 100 };
    private readonly TextBox _license = new() { MaxLength = 30, CharacterCasing = CharacterCasing.Upper };
    private readonly DatePicker _licenseExpiry = new() { SelectedDate = DateTime.Today };
    private readonly TextBox _contact = new() { MaxLength = 20 };
    private readonly ComboBox _branch = new();
    private readonly ComboBox _status = new();

    public DriverEditorDialog(DriverService service, DriverListItem? existing = null)
        : base(existing is null ? "Add Driver" : "Edit Driver", new Border(), "Save")
    {
        _service = service;
        _existing = existing;
        Width = 520;
        Height = existing is null ? 400 : 450;
        DialogContentHost.Content = BuildContent();
        ValidatePrimaryAsync = SaveAsync;
        Loaded += async (_, _) => await LoadBranchesAsync();
    }

    private UIElement BuildContent()
    {
        foreach (DriverStatus ds in Enum.GetValues<DriverStatus>())
        {
            _status.Items.Add(new EnumOption(ds, DriverService.ToStatusName((int)ds)));
        }
        _status.SelectedIndex = 0;

        if (_existing is not null)
        {
            _fullName.Text = _existing.FullName;
            _license.Text = _existing.LicenseNo;
            _licenseExpiry.SelectedDate = _existing.LicenseExpiry.ToDateTime(TimeOnly.MinValue);
            _contact.Text = _existing.ContactNo ?? string.Empty;
            SelectStatus(_existing.StatusCode);
        }

        var fields = new List<(string Label, Control Control)>
        {
            ("Full Name", _fullName),
            ("License No.", _license),
            ("License Expiry", _licenseExpiry),
            ("Contact No.", _contact),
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
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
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
        if (_licenseExpiry.SelectedDate is not DateTime expiryDate)
        {
            MessageDialog.Warning(this, "License expiry date is required.", "Validation Error");
            return false;
        }

        var statusCode = (int)DriverStatus.Active;
        if (_existing is not null && _status.SelectedItem is EnumOption ei)
        {
            statusCode = (int)ei.Value;
        }

        try
        {
            var request = new DriverRequest(
                branch.Id,
                _fullName.Text,
                _license.Text,
                DateOnly.FromDateTime(expiryDate),
                _contact.Text,
                statusCode);

            if (_existing is null)
            {
                await _service.CreateAsync(request);
            }
            else
            {
                await _service.UpdateAsync(_existing.DriverId, request);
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
            ExceptionHelper.Log(ex, "Driver Save");
            MessageDialog.Error(this, "The driver could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Save Error");
            return false;
        }
    }

    private void SelectStatus(int code)
    {
        for (var i = 0; i < _status.Items.Count; i++)
        {
            if (_status.Items[i] is EnumOption ei && (int)ei.Value == code)
            {
                _status.SelectedIndex = i;
                return;
            }
        }
    }

    private sealed record EnumOption(DriverStatus Value, string Display)
    {
        public override string ToString() => Display;
    }

    private sealed record BranchOption(int Id, string Display);
}
