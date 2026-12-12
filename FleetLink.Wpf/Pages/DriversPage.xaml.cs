using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;
using FleetLink.Wpf.Helpers;

namespace FleetLink.Wpf.Pages;

public partial class DriversPage : UserControl
{
    private readonly DriverService _service = new();
    private bool _canEdit;
    private bool _loading;

    public event Action<string>? ActionChanged;

    public DriversPage(DriverStatus? initialStatus = null)
    {
        InitializeComponent();
        Header.Title = "Drivers";
        ConfigureFilters(initialStatus);
        Search.SearchTextChanged += async (_, _) =>
        {
            if (!_loading) await RefreshAsync();
        };
        Loaded += async (_, _) => await InitializeAsync();
    }

    private void ConfigureFilters(DriverStatus? initialStatus)
    {
        StatusFilter.Items.Add(new StatusFilterOption(null, "All Statuses"));
        StatusFilter.Items.Add(new StatusFilterOption(DriverStatus.Active, "Active"));
        StatusFilter.Items.Add(new StatusFilterOption(DriverStatus.OnTrip, "On Trip"));
        StatusFilter.Items.Add(new StatusFilterOption(DriverStatus.OnLeave, "On Leave"));
        StatusFilter.Items.Add(new StatusFilterOption(DriverStatus.Inactive, "Inactive"));
        StatusFilter.SelectedIndex = initialStatus switch
        {
            DriverStatus.Active => 1,
            DriverStatus.OnTrip => 2,
            DriverStatus.OnLeave => 3,
            DriverStatus.Inactive => 4,
            _ => 0
        };
    }

    private async Task InitializeAsync()
    {
        var user = Session.CurrentUser;
        if (user is null) return;

        _canEdit = Permissions.GetAccessLevel(user.Role, Module.Drivers) == AccessLevel.Full;
        Header.Subtitle = Session.IsHeadOffice
            ? "All branches"
            : $"Branch scope | {user.FullName}";

        PrimaryButton.Visibility = _canEdit ? Visibility.Visible : Visibility.Collapsed;
        EditButton.Visibility = _canEdit ? Visibility.Visible : Visibility.Collapsed;
        StateButton.Visibility = _canEdit ? Visibility.Visible : Visibility.Collapsed;

        try
        {
            _loading = true;
            BranchFilter.ItemsSource = await BranchFilterService.GetOptionsAsync(Module.Drivers);
            BranchFilter.DisplayMemberPath = nameof(BranchFilterOption.DisplayName);
            BranchFilter.SelectedValuePath = nameof(BranchFilterOption.BranchId);
            if (BranchFilter.Items.Count > 0)
            {
                BranchFilter.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Drivers Load");
            MessageDialog.Error(Window.GetWindow(this)!, "Branches could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Load Error");
        }
        finally
        {
            _loading = false;
        }

        UpdateActionButtons();
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        ActionChanged?.Invoke("Drivers");
        var status = (StatusFilter.SelectedItem as StatusFilterOption)?.Status;
        var branchId = (BranchFilter.SelectedItem as BranchFilterOption)?.BranchId;
        var includeInactive = IncludeInactive.IsChecked == true || status == DriverStatus.Inactive;

        await ServiceCallHelper.RunAsync(Window.GetWindow(this)!, async () =>
        {
            Grid.ItemsSource = await _service.GetDriversAsync(Search.Text, status, branchId, includeInactive);
            UpdateActionButtons();
        }, Busy, "Drivers Error");
    }

    private void UpdateActionButtons()
    {
        var sel = Grid.SelectedItem as DriverListItem;
        ExportButton.IsEnabled = Grid.ItemsSource is IReadOnlyList<DriverListItem>;
        EditButton.IsEnabled = _canEdit && sel is not null;
        StateButton.IsEnabled = _canEdit && sel is not null;
        if (sel is not null)
        {
            StateButton.Content = sel.StatusCode == (int)DriverStatus.Inactive ? "Activate" : "Deactivate";
        }
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.ItemsSource is not IReadOnlyList<DriverListItem> rows) return;

        var report = new ReportResult(
            "Driver list",
            ["Full Name", "Branch", "License No", "License Expiry", "Contact No", "Status"],
            rows.Select(driver => (IReadOnlyList<string>)[
                driver.FullName,
                driver.BranchName,
                driver.LicenseNo,
                driver.LicenseExpiry.ToString("yyyy-MM-dd"),
                driver.ContactNo ?? string.Empty,
                driver.StatusName
            ]).ToList());

        var branchLabel = (BranchFilter.SelectedItem as BranchFilterOption)?.DisplayName
            ?? (Session.IsHeadOffice ? "All branches" : "Assigned branch");
        ReportPdfExporter.ExportWithDialog(Window.GetWindow(this)!, report, branchLabel, "All dates");
    }

    private async void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit) return;
        ActionChanged?.Invoke("Add driver");
        var dialog = new DriverEditorDialog(_service) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Drivers");
        }
    }

    private async void EditButton_Click(object sender, RoutedEventArgs e) => await EditSelectedAsync();

    private async void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await EditSelectedAsync();

    private async Task EditSelectedAsync()
    {
        if (!_canEdit || Grid.SelectedItem is not DriverListItem sel) return;
        ActionChanged?.Invoke("Edit driver");
        var dialog = new DriverEditorDialog(_service, sel) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Edit driver");
        }
    }

    private async void StateButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit || Grid.SelectedItem is not DriverListItem sel) return;
        var owner = Window.GetWindow(this)!;

        if (sel.StatusCode == (int)DriverStatus.Inactive)
        {
            if (MessageDialog.Confirm(owner, $"Activate driver {sel.FullName}?", "Confirm Activation") != MessageBoxResult.Yes) return;
            await ServiceCallHelper.RunAsync(owner, async () =>
            {
                await _service.ActivateAsync(sel.DriverId);
                await RefreshAsync();
            }, Busy, "Driver Action Error");
        }
        else
        {
            if (MessageDialog.Confirm(owner, $"Deactivate driver {sel.FullName}?", "Confirm Deactivation") != MessageBoxResult.Yes) return;
            await ServiceCallHelper.RunAsync(owner, async () =>
            {
                var err = await _service.DeactivateAsync(sel.DriverId);
                if (err is not null)
                {
                    MessageDialog.Warning(owner, err, "Driver Action");
                    return;
                }
                await RefreshAsync();
            }, Busy, "Driver Action Error");
        }
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateActionButtons();
        if (_canEdit && Grid.SelectedItem is DriverListItem)
        {
            ActionChanged?.Invoke("Edit driver");
        }
        else
        {
            ActionChanged?.Invoke("Drivers");
        }
    }

    private async void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (IsInitialized && !_loading)
        {
            await RefreshAsync();
        }
    }

    private sealed record StatusFilterOption(DriverStatus? Status, string Display)
    {
        public override string ToString() => Display;
    }
}
