using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using FleetLink.Wpf.Controls;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;

namespace FleetLink.Wpf.Pages;

public partial class AdminListPage : UserControl
{
    private readonly UserService _userService = new();
    private readonly BranchService _branchService = new();
    private readonly bool _users;
    private readonly bool _canEdit;
    private IReadOnlyList<UserListItem> _userRows = [];
    private IReadOnlyList<BranchListItem> _branchRows = [];

    public event Action<string>? ActionChanged;

    public AdminListPage(bool users)
    {
        _users = users;
        _canEdit = users || Session.IsHeadOffice;
        InitializeComponent();
        Header.Title = users ? "Users and Roles" : "Branches";
        Header.Subtitle = users
            ? "Manage user accounts, roles, and branch access"
            : (_canEdit ? "Manage operational branches and their status" : "View your assigned branch (head office administrators manage branches)");
        PrimaryButton.Content = users ? "Add user" : "Add branch";
        PrimaryButton.Visibility = _canEdit ? Visibility.Visible : Visibility.Collapsed;
        EditButton.Visibility = _canEdit ? Visibility.Visible : Visibility.Collapsed;
        StateButton.Visibility = _canEdit ? Visibility.Visible : Visibility.Collapsed;
        IncludeInactive.Visibility = Visibility.Visible;
        ResetPasswordButton.Visibility = users ? Visibility.Visible : Visibility.Collapsed;
        ConfigureGrid();
        Search.SearchTextChanged += (_, _) => ApplyFilter();
        Loaded += async (_, _) => await LoadAsync();
        UpdateButtons();
    }

    private async void Grid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (!_canEdit) return;
        if (_users && Grid.SelectedItem is UserListItem user)
        {
            ActionChanged?.Invoke("Edit user");
            if (new AdminEditorDialog(_userService, user).ShowDialog() == true) await LoadAsync();
        }
        else if (!_users && Grid.SelectedItem is BranchListItem branch)
        {
            ActionChanged?.Invoke("Edit branch");
            if (new AdminEditorDialog(_branchService, branch).ShowDialog() == true) await LoadAsync();
        }
    }

    private void ConfigureGrid()
    {
        Grid.AutoGenerateColumns = false;
        if (_users)
        {
            AddColumn("Email", nameof(UserListItem.Email), 1.3, 170);
            AddColumn("Full name", nameof(UserListItem.FullName), 1.1, 130);
            AddColumn("Role", nameof(UserListItem.Role), 1.0, 135, new FriendlyRoleConverter());
            AddColumn("Branch", nameof(UserListItem.BranchName), 1.0, 115, new EmptyTextConverter());
            AddStatusColumn("Status", nameof(UserListItem.IsActive));
            AddColumn("Created", nameof(UserListItem.CreatedAt), 1.1, 165, new FriendlyDateTimeConverter());
        }
        else
        {
            AddColumn("Code", nameof(BranchListItem.BranchCode), 0.7, 85);
            AddColumn("Branch name", nameof(BranchListItem.BranchName), 1.2, 140);
            AddColumn("Address", nameof(BranchListItem.Address), 1.5, 150, new EmptyTextConverter());
            AddStatusColumn("Status", nameof(BranchListItem.IsActive));
            AddNumericColumn("Active vehicles", nameof(BranchListItem.ActiveVehicles), 0.8, 115);
            AddNumericColumn("Active drivers", nameof(BranchListItem.ActiveDrivers), 0.8, 110);
            AddNumericColumn("Users", nameof(BranchListItem.Users), 0.7, 80);
        }
    }

    private void AddColumn(string header, string path, double starWeight, double minWidth, IValueConverter? converter = null)
    {
        Grid.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            Binding = new Binding(path) { Converter = converter },
            Width = new DataGridLength(starWeight, DataGridLengthUnitType.Star),
            MinWidth = minWidth
        });
    }

    private void AddNumericColumn(string header, string path, double starWeight, double minWidth)
    {
        Grid.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            HeaderStyle = (Style)FindResource("RightAlignedHeaderStyle"),
            ElementStyle = (Style)FindResource("RightAlignedCellStyle"),
            Binding = new Binding(path) { Converter = new FriendlyNumberConverter() },
            Width = new DataGridLength(starWeight, DataGridLengthUnitType.Star),
            MinWidth = minWidth
        });
    }

    private void AddStatusColumn(string header, string path)
    {
        var factory = new FrameworkElementFactory(typeof(StatusChip));
        factory.SetBinding(StatusChip.IsActiveProperty, new Binding(path));
        Grid.Columns.Add(new DataGridTemplateColumn
        {
            Header = header,
            SortMemberPath = path,
            Width = new DataGridLength(115),
            MinWidth = 105,
            CellTemplate = new DataTemplate { VisualTree = factory }
        });
    }

    private async Task LoadAsync()
    {
        ActionChanged?.Invoke(_users ? "Users" : "Branches");
        await ServiceCallHelper.RunAsync(Window.GetWindow(this)!, async () =>
        {
            if (_users) _userRows = await _userService.GetUsersAsync(null, null, null, includeInactive: true);
            else _branchRows = await _branchService.GetBranchesAsync(IncludeInactive.IsChecked == true);
            ApplyFilter();
        }, Busy, _users ? "Users Error" : "Branches Error");
    }

    private void ApplyFilter()
    {
        var query = Search.Text.Trim();
        if (_users) Grid.ItemsSource = _userRows.Where(x => string.IsNullOrWhiteSpace(query) || $"{x.Email} {x.FullName} {x.Role} {x.BranchName}".Contains(query, StringComparison.OrdinalIgnoreCase)).Where(x => IncludeInactive.IsChecked == true || x.IsActive).ToList();
        else Grid.ItemsSource = _branchRows.Where(x => string.IsNullOrWhiteSpace(query) || $"{x.BranchCode} {x.BranchName} {x.Address}".Contains(query, StringComparison.OrdinalIgnoreCase)).Where(x => IncludeInactive.IsChecked == true || x.IsActive).ToList();
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        if (_users)
        {
            var user = Grid.SelectedItem as UserListItem;
            EditButton.IsEnabled = user is not null;
            StateButton.IsEnabled = user is not null;
            ResetPasswordButton.IsEnabled = user is not null;
            if (user is not null) StateButton.Content = user.IsActive ? "Deactivate" : "Activate";
        }
        else
        {
            var branch = Grid.SelectedItem as BranchListItem;
            EditButton.IsEnabled = _canEdit && branch is not null;
            StateButton.IsEnabled = _canEdit && branch is not null;
            if (branch is not null) StateButton.Content = branch.IsActive ? "Deactivate" : "Activate";
        }
    }

    private async void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit) return;
        ActionChanged?.Invoke(_users ? "Add user" : "Add branch");
        var dialog = _users ? new AdminEditorDialog(_userService) : new AdminEditorDialog(_branchService);
        dialog.Owner = Window.GetWindow(this);
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await LoadAsync();
        }
    }

    private async void EditButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit) return;
        if (_users && Grid.SelectedItem is UserListItem user)
        {
            ActionChanged?.Invoke("Edit user");
            var dialog = new AdminEditorDialog(_userService, user) { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() == true)
            {
                ToastService.Success("Saved.");
                await LoadAsync();
            }
        }
        else if (!_users && Grid.SelectedItem is BranchListItem branch)
        {
            ActionChanged?.Invoke("Edit branch");
            var dialog = new AdminEditorDialog(_branchService, branch) { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() == true)
            {
                ToastService.Success("Saved.");
                await LoadAsync();
            }
        }
    }

    private async void StateButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit) return;
        var owner = Window.GetWindow(this)!;
        if (_users && Grid.SelectedItem is UserListItem user)
        {
            var nextActive = !user.IsActive;
            if (MessageDialog.Confirm(owner, $"{(nextActive ? "Activate" : "Deactivate")} user {user.FullName}?", "Confirm Status Change") != MessageBoxResult.Yes) return;
            await ServiceCallHelper.RunAsync(owner, async () =>
            {
                await _userService.SetActiveAsync(user.UserId, nextActive);
                await LoadAsync();
            }, Busy, "Users Error");
        }
        else if (!_users && Grid.SelectedItem is BranchListItem branch)
        {
            if (!branch.IsActive)
            {
                if (MessageDialog.Confirm(owner, $"Activate branch {branch.BranchName}?", "Confirm Activation") != MessageBoxResult.Yes) return;
                await ServiceCallHelper.RunAsync(owner, async () =>
                {
                    await _branchService.ActivateAsync(branch.BranchId);
                    await LoadAsync();
                }, Busy, "Branches Error");
            }
            else
            {
                if (MessageDialog.Confirm(owner, $"Deactivate branch {branch.BranchName}?", "Confirm Deactivation") != MessageBoxResult.Yes) return;
                await ServiceCallHelper.RunAsync(owner, async () =>
                {
                    var result = await _branchService.DeactivateAsync(branch.BranchId, allowActiveUsers: false);
                    if (!result.Success && result.DeactivationCheck is { ActiveUsers: > 0, HasBlockingRecords: false })
                    {
                        if (MessageDialog.Confirm(owner, $"This branch still has {result.DeactivationCheck.ActiveUsers} active user(s). Deactivate anyway?", "Active Users Warning") == MessageBoxResult.Yes)
                        {
                            result = await _branchService.DeactivateAsync(branch.BranchId, allowActiveUsers: true);
                        }
                        else return;
                    }
                    if (!result.Success)
                    {
                        MessageDialog.Warning(owner, result.ErrorMessage ?? "Branch could not be deactivated.", "Branches");
                        return;
                    }
                    await LoadAsync();
                }, Busy, "Branches Error");
            }
        }
    }

    private async void ResetPasswordButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_users || Grid.SelectedItem is not UserListItem user) return;
        var owner = Window.GetWindow(this)!;
        ActionChanged?.Invoke("Reset password");
        var dialog = new ResetPasswordDialog(_userService, user) { Owner = owner };
        if (dialog.ShowDialog() == true) await LoadAsync();
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateButtons();
        if (_users && Grid.SelectedItem is UserListItem) ActionChanged?.Invoke("Edit user");
        else if (!_users && Grid.SelectedItem is BranchListItem) ActionChanged?.Invoke("Edit branch");
    }

    private async void FilterChanged(object sender, RoutedEventArgs e) { if (IsInitialized) await LoadAsync(); }
}
