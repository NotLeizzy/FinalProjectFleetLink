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
    private readonly (UIElement Container, Func<string> GetPassword) _passwordField = CreatePasswordField();
    private readonly (UIElement Container, Func<string> GetPassword) _confirmField = CreatePasswordField();

    public AdminEditorDialog(UserService service, UserListItem? user = null)
        : base(
            user is null ? "Add User" : "Edit User",
            new Border(),
            primaryText: user is null ? "Create User" : "Save Changes",
            subtitle: user is null
                ? "Create a new user account and assign its role and branch."
                : $"Update account details for {user.Email}.")
    {
        _userService = service;
        _existingUser = user;
        Width = 520;
        DialogContentHost.Content = BuildUserContent();
        ValidatePrimaryAsync = SaveUserAsync;
        Loaded += async (_, _) => await LoadBranchesAsync();
    }

    public AdminEditorDialog(BranchService service, BranchListItem? branch = null)
        : base(
            branch is null ? "Add Branch" : "Edit Branch",
            new Border(),
            primaryText: branch is null ? "Create Branch" : "Save Changes",
            subtitle: branch is null
                ? "Register a new operational branch."
                : $"Update branch details for {branch.BranchCode}.")
    {
        _branchService = service;
        _existingBranch = branch;
        Width = 500;
        _code.Text = branch?.BranchCode ?? string.Empty;
        _code.IsReadOnly = branch is not null;
        _code.CharacterCasing = CharacterCasing.Upper;
        _name.Text = branch?.BranchName ?? string.Empty;
        _address.Text = branch?.Address ?? string.Empty;
        DialogContentHost.Content = BuildBranchContent();
        ValidatePrimaryAsync = SaveBranchAsync;
    }

    private UIElement BuildUserContent()
    {
        _email.Text = _existingUser?.Email ?? string.Empty;
        _email.IsReadOnly = _existingUser is not null;
        _fullName.Text = _existingUser?.FullName ?? string.Empty;
        _role.SelectedItem = _existingUser?.Role ?? Role.Administrator;

        var rows = new List<(string Label, UIElement Control, string? Hint)>
        {
            ("Email", _email, _existingUser is not null ? "Email cannot be changed after creation." : null),
            ("Full name", _fullName, null),
            ("Role", _role, null),
            ("Branch", _branch, null)
        };

        if (_existingUser is null)
        {
            rows.Add(("Password", _passwordField.Container, "At least 8 characters with 1 letter and 1 number."));
            rows.Add(("Confirm password", _confirmField.Container, null));
        }

        return CreateFormGrid(145, [.. rows]);
    }

    private UIElement BuildBranchContent() => CreateFormGrid(
        130,
        ("Branch Code", _code, _existingBranch is not null ? "Branch code cannot be changed after creation." : "Letters and numbers only (max 10)."),
        ("Branch Name", _name, null),
        ("Address", _address, "Optional physical address."));

    private async Task LoadBranchesAsync()
    {
        try
        {
            var branches = await new BranchService().GetActiveBranchesAsync();
            var options = branches.Select(x => new BranchOption(x.BranchId, $"{x.BranchCode} - {x.BranchName}"));
            if (Session.IsHeadOffice)
            {
                options = options.Prepend(new BranchOption(null, "Head Office (all branches)"));
            }

            var optionsList = options.ToList();
            _branch.ItemsSource = optionsList;
            _branch.DisplayMemberPath = nameof(BranchOption.DisplayName);
            _branch.SelectedValuePath = nameof(BranchOption.BranchId);
            if (_existingUser is not null)
            {
                _branch.SelectedItem = optionsList.FirstOrDefault(o => o.BranchId == _existingUser.BranchId);
            }
            else if (optionsList.Count > 0)
            {
                _branch.SelectedIndex = 0;
                if (!Session.IsHeadOffice)
                {
                    _branch.IsEnabled = false;
                }
            }
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "AdminEditor LoadBranches");
            ShowError("Branches could not be loaded. " + ExceptionHelper.ToFriendlyMessage(ex));
        }
    }

    private async Task<bool> SaveUserAsync()
    {
        if (_role.SelectedItem is not Role role || _branch.SelectedItem is not BranchOption branch)
        {
            ShowError("Please select a role and branch option.");
            return false;
        }
        if (branch.BranchId is null && role != Role.Administrator &&
            MessageDialog.Confirm(this, "This non-administrator account will be assigned to Head Office and can access all branches. Continue?", "Head Office Assignment") != MessageBoxResult.Yes)
        {
            return false;
        }

        try
        {
            var request = new UserRequest(
                _email.Text,
                _fullName.Text,
                role,
                branch.BranchId,
                _existingUser is null ? _passwordField.GetPassword() : null,
                _existingUser is null ? _confirmField.GetPassword() : null);

            if (_existingUser is null)
            {
                await _userService!.CreateAsync(request);
            }
            else
            {
                await _userService!.UpdateAsync(_existingUser.UserId, request);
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
            ExceptionHelper.Log(ex, "User Save");
            ShowError("The user could not be saved. " + ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
    }

    private async Task<bool> SaveBranchAsync()
    {
        try
        {
            var request = new BranchRequest(_code.Text, _name.Text, _address.Text);
            if (_existingBranch is null)
            {
                await _branchService!.CreateAsync(request);
            }
            else
            {
                await _branchService!.UpdateAsync(_existingBranch.BranchId, request);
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
            ExceptionHelper.Log(ex, "Branch Save");
            ShowError("The branch could not be saved. " + ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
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
    private readonly (UIElement Container, Func<string> GetPassword) _passwordField = CreatePasswordField();
    private readonly (UIElement Container, Func<string> GetPassword) _confirmField = CreatePasswordField();

    public ResetPasswordDialog(UserService service, UserListItem user)
        : base(
            "Reset Password",
            new Border(),
            primaryText: "Reset Password",
            subtitle: $"Set a new password for {user.FullName} ({user.Email}).")
    {
        _service = service;
        _user = user;
        Width = 500;

        DialogContentHost.Content = CreateFormGrid(
            145,
            ("New password", _passwordField.Container, "At least 8 characters with 1 letter and 1 number."),
            ("Confirm password", _confirmField.Container, null));
        ValidatePrimaryAsync = ResetAsync;
    }

    private async Task<bool> ResetAsync()
    {
        try
        {
            await _service.ResetPasswordAsync(_user.UserId, _passwordField.GetPassword(), _confirmField.GetPassword());
            MessageDialog.Info(this, "Password has been reset.", "Reset Password");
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
            ExceptionHelper.Log(ex, "Reset Password");
            ShowError("The password could not be reset. " + ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
    }
}
