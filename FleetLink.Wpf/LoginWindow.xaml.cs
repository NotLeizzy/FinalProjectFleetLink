using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;

namespace FleetLink.Wpf;

public partial class LoginWindow : Window
{
    private const int MaxFailedAttempts = 5;
    private const int LockoutDurationSeconds = 30;
    private readonly AuthService _authService = new();
    private readonly DispatcherTimer _lockoutTimer;
    private int _failedAttempts;
    private int _lockoutSecondsRemaining;
    private bool _isBusy;

    public LoginWindow()
    {
        InitializeComponent();
        _lockoutTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _lockoutTimer.Tick += LockoutTimer_Tick;
        LoadRememberedEmail();
        Loaded += (_, _) => EmailBox.Focus();
    }

    private async void SignInButton_Click(object sender, RoutedEventArgs e) => await SignInAsync();

    private async void EmailBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await SignInAsync();
        }
    }

    private async void PasswordBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await SignInAsync();
        }
    }

    private async void VisiblePasswordBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await SignInAsync();
        }
    }

    private async void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.OriginalSource is not TextBox && e.OriginalSource is not System.Windows.Controls.PasswordBox)
        {
            e.Handled = true;
            await SignInAsync();
        }
    }

    private void ShowPasswordButton_Click(object sender, RoutedEventArgs e)
    {
        if (VisiblePasswordBox.Visibility == Visibility.Visible)
        {
            PasswordBox.Password = VisiblePasswordBox.Text;
            VisiblePasswordBox.Visibility = Visibility.Collapsed;
            PasswordBox.Visibility = Visibility.Visible;
            ShowPasswordButton.ToolTip = "Show password";
            PasswordBox.Focus();
        }
        else
        {
            VisiblePasswordBox.Text = PasswordBox.Password;
            PasswordBox.Visibility = Visibility.Collapsed;
            VisiblePasswordBox.Visibility = Visibility.Visible;
            ShowPasswordButton.ToolTip = "Hide password";
            VisiblePasswordBox.Focus();
            VisiblePasswordBox.CaretIndex = VisiblePasswordBox.Text.Length;
        }
    }

    private void ForgotPasswordButton_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "To reset your password, please contact your FleetLink system administrator or branch manager.\n\nSupport Email: support@fleetlink.local",
            "Forgot Password",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private async Task SignInAsync()
    {
        if (_isBusy || _lockoutSecondsRemaining > 0)
        {
            return;
        }

        var email = EmailBox.Text.Trim().ToLowerInvariant();
        var password = PasswordBox.Visibility == Visibility.Visible ? PasswordBox.Password : VisiblePasswordBox.Text;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ShowError("Please enter your email and password.");
            return;
        }

        ClearError();
        SetBusy(true);
        try
        {
            var result = await _authService.LoginAsync(email, password);
            if (!result.Success)
            {
                if (string.Equals(result.ErrorMessage, "Invalid email or password", StringComparison.Ordinal))
                {
                    RegisterFailedAttempt();
                }

                ShowError(result.ErrorMessage ?? "Invalid email or password");
                return;
            }

            _failedAttempts = 0;
            SaveRememberedEmail(email);
            var mainWindow = new MainWindow();
            Application.Current.MainWindow = mainWindow;
            mainWindow.Show();
            Close();
        }
        catch (Exception ex)
        {
            ShowError(SecretRedactor.Redact($"Login failed. {ex.Message}"));
        }
        finally
        {
            if (!IsClosed && _lockoutSecondsRemaining == 0)
            {
                SetBusy(false);
            }
        }
    }

    private bool IsClosed => !IsLoaded || Dispatcher.HasShutdownStarted;

    private void RegisterFailedAttempt()
    {
        _failedAttempts++;
        if (_failedAttempts >= MaxFailedAttempts)
        {
            _failedAttempts = 0;
            _lockoutSecondsRemaining = LockoutDurationSeconds;
            _lockoutTimer.Start();
            UpdateLockoutState();
        }
    }

    private void LockoutTimer_Tick(object? sender, EventArgs e)
    {
        _lockoutSecondsRemaining--;
        if (_lockoutSecondsRemaining <= 0)
        {
            _lockoutSecondsRemaining = 0;
            _lockoutTimer.Stop();
            SetBusy(false);
            ClearError();
            SignInButton.Content = "Sign in securely";
            return;
        }

        UpdateLockoutState();
    }

    private void UpdateLockoutState()
    {
        SignInButton.IsEnabled = false;
        SignInButton.Content = $"Try again in {_lockoutSecondsRemaining}s";
        ShowError($"Too many failed attempts. Try again in {_lockoutSecondsRemaining} seconds.");
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        SignInButton.IsEnabled = !busy && _lockoutSecondsRemaining == 0;
        SignInButton.Content = busy ? "Signing in..." : "Sign in securely";
        EmailBox.IsEnabled = !busy && _lockoutSecondsRemaining == 0;
        PasswordBox.IsEnabled = !busy && _lockoutSecondsRemaining == 0;
        VisiblePasswordBox.IsEnabled = !busy && _lockoutSecondsRemaining == 0;
        ShowPasswordButton.IsEnabled = !busy && _lockoutSecondsRemaining == 0;
        RememberEmailCheckBox.IsEnabled = !busy && _lockoutSecondsRemaining == 0;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void ClearError()
    {
        ErrorText.Text = string.Empty;
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private static string RememberFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "FleetLink",
        "login.json");

    private void LoadRememberedEmail()
    {
        try
        {
            if (!File.Exists(RememberFilePath))
            {
                return;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(RememberFilePath));
            if (document.RootElement.TryGetProperty("rememberedEmail", out var email) && !string.IsNullOrWhiteSpace(email.GetString()))
            {
                EmailBox.Text = email.GetString();
                RememberEmailCheckBox.IsChecked = true;
            }
        }
        catch (JsonException)
        {
            // Corrupt preference data is ignored and can be recreated on the next sign-in.
        }
        catch (IOException)
        {
            // Preference storage is optional; sign-in remains available.
        }
    }

    private void SaveRememberedEmail(string email)
    {
        try
        {
            if (RememberEmailCheckBox.IsChecked == true)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(RememberFilePath)!);
                File.WriteAllText(RememberFilePath, JsonSerializer.Serialize(new { rememberedEmail = email }));
            }
            else if (File.Exists(RememberFilePath))
            {
                File.Delete(RememberFilePath);
            }
        }
        catch (IOException)
        {
            // Preference storage is optional and must not prevent a successful sign-in.
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _lockoutTimer.Stop();
        _lockoutTimer.Tick -= LockoutTimer_Tick;
        base.OnClosed(e);
    }
}
