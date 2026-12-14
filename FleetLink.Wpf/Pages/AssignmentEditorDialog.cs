using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public sealed class AssignmentEditorDialog : DialogWindow
{
    private readonly AssignmentService _service;
    private readonly bool _reassign;
    private readonly int? _initialVehicleId;

    private readonly ComboBox _vehicle = new();
    private readonly ComboBox _driver = new();
    private readonly DatePicker _startDate = new() { SelectedDate = DateTime.Today };
    private readonly TextBlock _vehicleInfo = new() { Foreground = (Brush)Application.Current.FindResource("WarningBrush"), FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _driverInfo = new() { Foreground = (Brush)Application.Current.FindResource("WarningBrush"), FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private bool _loading;

    public AssignmentEditorDialog(AssignmentService service, bool reassign, int? vehicleId = null)
        : base(
            reassign ? "Reassign Driver" : "Assign Driver",
            new Border(),
            primaryText: reassign ? "Reassign Driver" : "Assign Driver",
            subtitle: reassign
                ? "Assign a different available driver to this vehicle."
                : "Pair an available vehicle with an available driver in the same branch.")
    {
        _service = service;
        _reassign = reassign;
        _initialVehicleId = vehicleId;
        Width = 540;
        DialogContentHost.Content = BuildContent();
        ValidatePrimaryAsync = SaveAsync;
        Loaded += async (_, _) => await LoadOptionsAsync();
    }

    private UIElement BuildContent()
    {
        _vehicle.DisplayMemberPath = nameof(VehicleAssignmentOption.PlateNo);
        _vehicle.SelectedValuePath = nameof(VehicleAssignmentOption.VehicleId);
        _vehicle.SelectionChanged += async (_, _) => { if (!_loading) await RefreshDriversAsync(); };

        _driver.DisplayMemberPath = nameof(DriverAssignmentOption.FullName);
        _driver.SelectedValuePath = nameof(DriverAssignmentOption.DriverId);
        _driver.SelectionChanged += (_, _) => UpdateDriverInfo();

        var grid = CreateFormGrid(
            130,
            ("Vehicle", _vehicle, null),
            ("Driver", _driver, null),
            ("Start Date", _startDate, null));

        var infoRowStart = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _vehicleInfo.Margin = new Thickness(2, 4, 0, 2);
        Grid.SetRow(_vehicleInfo, infoRowStart);
        Grid.SetColumn(_vehicleInfo, 1);
        grid.Children.Add(_vehicleInfo);

        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _driverInfo.Margin = new Thickness(2, 2, 0, 2);
        Grid.SetRow(_driverInfo, infoRowStart + 1);
        Grid.SetColumn(_driverInfo, 1);
        grid.Children.Add(_driverInfo);

        return grid;
    }

    private async Task LoadOptionsAsync()
    {
        try
        {
            _loading = true;
            var branchId = Session.CurrentUser!.IsHeadOffice ? null : Session.CurrentUser.BranchId;
            var vehicleOptions = await _service.GetVehicleOptionsAsync(branchId);
            var visibleVehicles = vehicleOptions
                .Where(option => !_reassign || option.VehicleId == _initialVehicleId)
                .Select(option => _reassign && option.VehicleId == _initialVehicleId
                    ? option with { IsAvailable = true, UnavailableReason = null }
                    : option)
                .ToList();
            _vehicle.ItemsSource = visibleVehicles;
            if (visibleVehicles.Count > 0)
            {
                _vehicle.SelectedIndex = 0;
            }
            _loading = false;
            await RefreshDriversAsync();
        }
        catch (Exception ex)
        {
            _loading = false;
            ExceptionHelper.Log(ex, "AssignmentEditor LoadOptions");
            ShowError("Assignment options could not be loaded. " + ExceptionHelper.ToFriendlyMessage(ex));
        }
    }

    private async Task RefreshDriversAsync()
    {
        if (_vehicle.SelectedItem is not VehicleAssignmentOption vehicle)
        {
            _driver.ItemsSource = null;
            _vehicleInfo.Text = string.Empty;
            _driverInfo.Text = string.Empty;
            return;
        }

        _vehicleInfo.Foreground = (Brush)Application.Current.FindResource(vehicle.IsAvailable ? "MutedBrush" : "WarningBrush");
        _vehicleInfo.Text = vehicle.IsAvailable
            ? $"Vehicle branch: {vehicle.BranchName}"
            : $"Vehicle unavailable: {vehicle.UnavailableReason}";

        try
        {
            var driverOptions = await _service.GetDriverOptionsAsync(vehicle.BranchId);
            _driver.ItemsSource = driverOptions.ToList();
            if (driverOptions.Count > 0)
            {
                _driver.SelectedIndex = 0;
            }
            UpdateDriverInfo();
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "AssignmentEditor RefreshDrivers");
            ShowError("Driver options could not be loaded. " + ExceptionHelper.ToFriendlyMessage(ex));
        }
    }

    private void UpdateDriverInfo()
    {
        if (_driver.SelectedItem is not DriverAssignmentOption driver)
        {
            _driverInfo.Text = string.Empty;
            return;
        }

        _driverInfo.Foreground = (Brush)Application.Current.FindResource(driver.IsAvailable ? "MutedBrush" : "WarningBrush");
        _driverInfo.Text = driver.IsAvailable
            ? $"Driver branch: {driver.BranchName}"
            : $"Driver unavailable: {driver.UnavailableReason}";
    }

    private async Task<bool> SaveAsync()
    {
        if (_vehicle.SelectedItem is not VehicleAssignmentOption vehicle ||
            _driver.SelectedItem is not DriverAssignmentOption driver)
        {
            ShowError("Select a vehicle and a driver.");
            return false;
        }
        if (!vehicle.IsAvailable || !driver.IsAvailable)
        {
            ShowError("The selected vehicle or driver is unavailable.");
            return false;
        }
        if (_startDate.SelectedDate is not DateTime startDate)
        {
            ShowError("Please select a start date.");
            return false;
        }

        try
        {
            var request = new AssignmentRequest(vehicle.VehicleId, driver.DriverId, DateOnly.FromDateTime(startDate));
            var result = _reassign
                ? await _service.ReassignAsync(request, false)
                : await _service.AssignAsync(request, false);

            if (result.RequiresConfirmation)
            {
                var warningText = string.Join(Environment.NewLine, result.Warnings ?? []);
                if (MessageDialog.Confirm(this, warningText + Environment.NewLine + Environment.NewLine + "Continue anyway?", "Expiry Warning") != MessageBoxResult.Yes)
                {
                    return false;
                }

                result = _reassign
                    ? await _service.ReassignAsync(request, true)
                    : await _service.AssignAsync(request, true);
            }

            if (!result.Success)
            {
                ShowError(result.ErrorMessage ?? "The assignment could not be saved.");
                return false;
            }

            return true;
        }
        catch (ArgumentException ex)
        {
            ShowError(ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
        catch (InvalidOperationException ex)
        {
            ShowError(ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Assignment Save");
            ShowError("The assignment could not be saved. " + ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
    }
}

public sealed class EndAssignmentDialog : DialogWindow
{
    private readonly AssignmentService _service;
    private readonly int _assignmentId;
    private readonly DatePicker _endDate = new();

    public EndAssignmentDialog(AssignmentService service, AssignmentListItem assignment)
        : base(
            "End Assignment",
            new Border(),
            primaryText: "End Assignment",
            subtitle: $"Record the end date for {assignment.PlateNo} ({assignment.DriverName}).")
    {
        _service = service;
        _assignmentId = assignment.AssignmentId;
        Width = 460;

        var startDateTime = assignment.StartDate.ToDateTime(TimeOnly.MinValue);
        var maxDate = startDateTime > DateTime.Today ? startDateTime : DateTime.Today;
        _endDate.DisplayDateStart = startDateTime;
        _endDate.DisplayDateEnd = maxDate;
        _endDate.SelectedDate = DateTime.Today < startDateTime ? startDateTime : DateTime.Today;

        DialogContentHost.Content = CreateFormGrid(
            120,
            ("End Date", _endDate, $"Must be on or after {assignment.StartDate:dd MMM yyyy}."));
        ValidatePrimaryAsync = EndAsync;
    }

    private async Task<bool> EndAsync()
    {
        if (_endDate.SelectedDate is not DateTime endDate)
        {
            ShowError("Please select an end date.");
            return false;
        }

        try
        {
            var result = await _service.EndAssignmentAsync(_assignmentId, DateOnly.FromDateTime(endDate));
            if (!result.Success)
            {
                ShowError(result.ErrorMessage ?? "The assignment could not be ended.");
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            ShowError(ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
    }
}
