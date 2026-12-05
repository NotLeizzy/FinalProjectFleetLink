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
    private readonly TextBlock _vehicleInfo = new() { Foreground = (Brush)Application.Current.FindResource("WarningBrush"), TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _driverInfo = new() { Foreground = (Brush)Application.Current.FindResource("WarningBrush"), TextWrapping = TextWrapping.Wrap };

    public AssignmentEditorDialog(AssignmentService service, bool reassign, int? vehicleId = null)
        : base(reassign ? "Reassign Driver" : "Assign Driver", new Border(), reassign ? "Reassign" : "Assign")
    {
        _service = service;
        _reassign = reassign;
        _initialVehicleId = vehicleId;
        Width = 540;
        Height = 360;
        DialogContentHost.Content = BuildContent();
        ValidatePrimaryAsync = SaveAsync;
        Loaded += async (_, _) => await LoadOptionsAsync();
    }

    private UIElement BuildContent()
    {
        _vehicle.DisplayMemberPath = nameof(VehicleAssignmentOption.PlateNo);
        _vehicle.SelectedValuePath = nameof(VehicleAssignmentOption.VehicleId);
        _vehicle.SelectionChanged += async (_, _) => await RefreshDriversAsync();

        _driver.DisplayMemberPath = nameof(DriverAssignmentOption.FullName);
        _driver.SelectedValuePath = nameof(DriverAssignmentOption.DriverId);
        _driver.SelectionChanged += (_, _) => UpdateDriverInfo();

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());

        AddRow(grid, 0, "Vehicle", _vehicle);
        AddRow(grid, 1, "Driver", _driver);
        AddRow(grid, 2, "Start Date", _startDate);

        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(28) });
        Grid.SetRow(_vehicleInfo, 3);
        Grid.SetColumn(_vehicleInfo, 1);
        grid.Children.Add(_vehicleInfo);

        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(28) });
        Grid.SetRow(_driverInfo, 4);
        Grid.SetColumn(_driverInfo, 1);
        grid.Children.Add(_driverInfo);

        return grid;
    }

    private static void AddRow(Grid grid, int row, string labelText, Control control)
    {
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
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

    private async Task LoadOptionsAsync()
    {
        try
        {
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
            await RefreshDriversAsync();
        }
        catch (Exception ex)
        {
            MessageDialog.Error(this, "Assignment options could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Assignment Error");
            DialogResult = false;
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

        _vehicleInfo.Text = vehicle.IsAvailable
            ? $"Branch: {vehicle.BranchName}"
            : $"Unavailable: {vehicle.UnavailableReason}";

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
            MessageDialog.Error(this, "Driver options could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Assignment Error");
        }
    }

    private void UpdateDriverInfo()
    {
        if (_driver.SelectedItem is not DriverAssignmentOption driver)
        {
            _driverInfo.Text = string.Empty;
            return;
        }

        _driverInfo.Text = driver.IsAvailable
            ? $"Branch: {driver.BranchName}"
            : $"Unavailable: {driver.UnavailableReason}";
    }

    private async Task<bool> SaveAsync()
    {
        if (_vehicle.SelectedItem is not VehicleAssignmentOption vehicle ||
            _driver.SelectedItem is not DriverAssignmentOption driver)
        {
            MessageDialog.Warning(this, "Select a vehicle and a driver.", "Validation Error");
            return false;
        }
        if (!vehicle.IsAvailable || !driver.IsAvailable)
        {
            MessageDialog.Warning(this, "The selected vehicle or driver is unavailable.", "Validation Error");
            return false;
        }
        if (_startDate.SelectedDate is not DateTime startDate)
        {
            MessageDialog.Warning(this, "Please select a start date.", "Validation Error");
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
                MessageDialog.Warning(this, result.ErrorMessage ?? "The assignment could not be saved.", "Assignment Error");
                return false;
            }

            return true;
        }
        catch (ArgumentException ex)
        {
            MessageDialog.Warning(this, ExceptionHelper.ToFriendlyMessage(ex), "Validation Error");
            return false;
        }
        catch (InvalidOperationException ex)
        {
            MessageDialog.Warning(this, ExceptionHelper.ToFriendlyMessage(ex), "Assignment Error");
            return false;
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Assignment Save");
            MessageDialog.Error(this, "The assignment could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Assignment Error");
            return false;
        }
    }
}

public sealed class EndAssignmentDialog : DialogWindow
{
    private readonly AssignmentService _service;
    private readonly int _assignmentId;
    private readonly DatePicker _endDate = new() { SelectedDate = DateTime.Today };

    public EndAssignmentDialog(AssignmentService service, AssignmentListItem assignment)
        : base("End Assignment", new Border(), "End")
    {
        _service = service;
        _assignmentId = assignment.AssignmentId;
        Width = 400;
        Height = 230;
        _endDate.DisplayDateStart = assignment.StartDate.ToDateTime(TimeOnly.MinValue);
        _endDate.DisplayDateEnd = DateTime.Today;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
        var label = new TextBlock
        {
            Text = "End Date",
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)Application.Current.FindResource("MutedBrush")
        };
        Grid.SetRow(label, 0);
        grid.Children.Add(label);
        _endDate.Margin = new Thickness(0, 4, 0, 4);
        Grid.SetRow(_endDate, 0);
        Grid.SetColumn(_endDate, 1);
        grid.Children.Add(_endDate);

        DialogContentHost.Content = grid;
        ValidatePrimaryAsync = EndAsync;
    }

    private async Task<bool> EndAsync()
    {
        if (_endDate.SelectedDate is not DateTime endDate)
        {
            MessageDialog.Warning(this, "Please select an end date.", "End Assignment");
            return false;
        }

        try
        {
            var result = await _service.EndAssignmentAsync(_assignmentId, DateOnly.FromDateTime(endDate));
            if (!result.Success)
            {
                MessageDialog.Warning(this, result.ErrorMessage ?? "The assignment could not be ended.", "End Assignment");
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            MessageDialog.Warning(this, ExceptionHelper.ToFriendlyMessage(ex), "End Assignment");
            return false;
        }
    }
}
