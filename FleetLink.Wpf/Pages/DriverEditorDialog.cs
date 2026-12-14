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
        : base(
            existing is null ? "Add Driver" : "Edit Driver",
            new Border(),
            primaryText: existing is null ? "Add Driver" : "Save Changes",
            subtitle: existing is null
                ? "Add a driver profile and license expiry details."
                : $"Update driver details for {existing.FullName}.")
    {
        _service = service;
        _existing = existing;
        Width = 520;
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

        var rows = new List<(string Label, UIElement Control, string? Hint)>
        {
            ("Full Name", _fullName, null),
            ("License No.", _license, null),
            ("License Expiry", _licenseExpiry, null),
            ("Contact No.", _contact, "Optional phone number."),
            ("Branch", _branch, null)
        };
        if (_existing is not null)
        {
            rows.Add(("Status", _status, null));
        }

        return CreateFormGrid(135, [.. rows]);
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
            ExceptionHelper.Log(ex, "DriverEditor LoadBranches");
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
        if (_licenseExpiry.SelectedDate is not DateTime expiryDate)
        {
            ShowError("License expiry date is required.");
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
            ExceptionHelper.Log(ex, "Driver Save");
            ShowError("The driver could not be saved. " + ExceptionHelper.ToFriendlyMessage(ex));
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
