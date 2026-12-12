using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using FleetLink.Wpf.Controls;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;

namespace FleetLink.Wpf.Pages;

public sealed class AdminEditorDialog : DialogWindow
{
    private readonly UserService? _userService;
    private readonly BranchService? _branchService;
    private readonly UserListItem? _existingUser;
    private readonly BranchListItem? _existingBranch;
    private readonly TextBox _email = Field(100);
    private readonly TextBox _fullName = Field(100);
    private readonly TextBox _code = Field(10);
    private readonly TextBox _name = Field(100);
    private readonly TextBox _address = Field(200);
    private readonly ComboBox _role = CreateRoleComboBox();
    private readonly ComboBox _branch = new();
    private readonly PasswordBox _password = new();
    private readonly PasswordBox _confirm = new();

    public AdminEditorDialog(UserService service, UserListItem? user = null) : base(user is null ? "Add User" : "Edit User", new Border())
    {
        _userService = service; _existingUser = user;
        DialogContentHost.Content = BuildUserContent();
        ValidatePrimaryAsync = SaveUserAsync;
        Loaded += async (_, _) => await LoadBranchesAsync();
    }

    public AdminEditorDialog(BranchService service, BranchListItem? branch = null) : base(branch is null ? "Add Branch" : "Edit Branch", new Border())
    {
        _branchService = service; _existingBranch = branch;
        _code.Text = branch?.BranchCode ?? string.Empty; _code.IsReadOnly = branch is not null;
        _name.Text = branch?.BranchName ?? string.Empty; _address.Text = branch?.Address ?? string.Empty;
        DialogContentHost.Content = BuildBranchContent();
        ValidatePrimaryAsync = SaveBranchAsync;
    }

    private UIElement BuildUserContent()
    {
        _email.Text = _existingUser?.Email ?? string.Empty; _email.IsReadOnly = _existingUser is not null; _fullName.Text = _existingUser?.FullName ?? string.Empty;
        _role.SelectedItem = _existingUser?.Role ?? Role.Administrator;
        return GridOf(("Email", _email), ("Full name", _fullName), ("Role", _role), ("Branch", _branch), ("Password", _password), ("Confirm password", _confirm));
    }

    private UIElement BuildBranchContent() => GridOf(("Branch Code", _code), ("Branch Name", _name), ("Address", _address));

    private static Grid GridOf(params (string Label, Control Control)[] fields)
    {
        var grid = new Grid(); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) }); grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < fields.Length; i++) { grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) }); var label = new TextBlock { Text = fields[i].Label, VerticalAlignment = VerticalAlignment.Center, Foreground = (System.Windows.Media.Brush)Application.Current.FindResource("MutedBrush") }; Grid.SetRow(label, i); grid.Children.Add(label); fields[i].Control.Margin = new Thickness(0, 5, 0, 5); Grid.SetRow(fields[i].Control, i); Grid.SetColumn(fields[i].Control, 1); grid.Children.Add(fields[i].Control); }
        return grid;
    }

    private async Task LoadBranchesAsync()
    {
        var branches = await new BranchService().GetActiveBranchesAsync();
        var options = branches.Select(x => new BranchOption(x.BranchId, $"{x.BranchCode} - {x.BranchName}"));
        if (Session.IsHeadOffice)
        {
            options = options.Prepend(new BranchOption(null, "Head Office (all branches)"));
        }

        _branch.ItemsSource = options.ToList();
        _branch.DisplayMemberPath = nameof(BranchOption.DisplayName);
        _branch.SelectedValuePath = nameof(BranchOption.BranchId);
        if (_existingUser is not null)
        {
            _branch.SelectedValue = _existingUser.BranchId;
        }
        else if (!Session.IsHeadOffice && _branch.Items.Count > 0)
        {
            _branch.SelectedIndex = 0;
            _branch.IsEnabled = false;
        }
        else
        {
            _branch.SelectedValue = null;
        }
    }

    private async Task<bool> SaveUserAsync()
    {
        if (_role.SelectedItem is not Role role || _branch.SelectedItem is not BranchOption branch) { MessageDialog.Warning(this, "Select a role and branch option.", "Validation Error"); return false; }
        if (branch.BranchId is null && role != Role.Administrator && MessageDialog.Confirm(this, "This non-administrator account will be assigned to Head Office and can access all branches. Continue?", "Head Office Assignment") != MessageBoxResult.Yes) return false;
        try { var request = new UserRequest(_email.Text, _fullName.Text, role, branch.BranchId, _existingUser is null ? _password.Password : null, _existingUser is null ? _confirm.Password : null); if (_existingUser is null) await _userService!.CreateAsync(request); else await _userService!.UpdateAsync(_existingUser.UserId, request); return true; }
        catch (ArgumentException ex) { MessageDialog.Warning(this, ExceptionHelper.ToFriendlyMessage(ex), "Validation Error"); return false; }
        catch (UnauthorizedAccessException ex) { MessageDialog.Warning(this, ExceptionHelper.ToFriendlyMessage(ex), "Access Denied"); return false; }
        catch (Exception ex) { ExceptionHelper.Log(ex, "User Save"); MessageDialog.Error(this, "The user could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Save Error"); return false; }
    }

    private async Task<bool> SaveBranchAsync()
    {
        try { var request = new BranchRequest(_code.Text, _name.Text, _address.Text); if (_existingBranch is null) await _branchService!.CreateAsync(request); else await _branchService!.UpdateAsync(_existingBranch.BranchId, request); return true; }
        catch (ArgumentException ex) { MessageDialog.Warning(this, ExceptionHelper.ToFriendlyMessage(ex), "Validation Error"); return false; }
        catch (UnauthorizedAccessException ex) { MessageDialog.Warning(this, ExceptionHelper.ToFriendlyMessage(ex), "Access Denied"); return false; }
        catch (Exception ex) { ExceptionHelper.Log(ex, "Branch Save"); MessageDialog.Error(this, "The branch could not be saved.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Save Error"); return false; }
    }

    private static ComboBox CreateRoleComboBox()
    {
        var textFactory = new FrameworkElementFactory(typeof(TextBlock));
        textFactory.SetBinding(TextBlock.TextProperty, new Binding { Converter = new FriendlyRoleConverter() });
        return new ComboBox
        {
            ItemsSource = Enum.GetValues<Role>(),
            ItemTemplate = new DataTemplate { VisualTree = textFactory }
        };
    }

    private static TextBox Field(int maxLength) => new() { MaxLength = maxLength };
    private sealed record BranchOption(int? BranchId, string DisplayName);
}

public sealed class ResetPasswordDialog : DialogWindow
{
    private readonly UserService _service;
    private readonly UserListItem _user;
    private readonly PasswordBox _password = new();
    private readonly PasswordBox _confirm = new();

    public ResetPasswordDialog(UserService service, UserListItem user)
        : base($"Reset Password - {user.FullName}", new Border(), "Reset")
    {
        _service = service;
        _user = user;
        Width = 460;
        Height = 250;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });

        AddRow(grid, 0, "New password", _password);
        AddRow(grid, 1, "Confirm password", _confirm);

        DialogContentHost.Content = grid;
        ValidatePrimaryAsync = ResetAsync;
    }

    private static void AddRow(Grid grid, int row, string labelText, Control control)
    {
        var label = new TextBlock { Text = labelText, VerticalAlignment = VerticalAlignment.Center, Foreground = (System.Windows.Media.Brush)Application.Current.FindResource("MutedBrush") };
        Grid.SetRow(label, row);
        grid.Children.Add(label);
        control.Margin = new Thickness(0, 5, 0, 5);
        Grid.SetRow(control, row);
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);
    }

    private async Task<bool> ResetAsync()
    {
        try
        {
            await _service.ResetPasswordAsync(_user.UserId, _password.Password, _confirm.Password);
            MessageDialog.Info(this, "Password has been reset.", "Reset Password");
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
            ExceptionHelper.Log(ex, "Reset Password");
            MessageDialog.Error(this, "The password could not be reset.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Reset Password Error");
            return false;
        }
    }
}
