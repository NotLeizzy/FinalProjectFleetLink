using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using FinalProjectFleetLink.Helpers;

namespace FleetLink.Wpf.Controls;

public partial class DialogWindow : Window
{
    private const string BackdropTag = "__FleetLinkModalBackdrop";
    private bool _isSubmitting;
    private Border? _ownerBackdrop;
    private Grid? _ownerGrid;

    public Func<Task<bool>>? ValidatePrimaryAsync { get; set; }

    public DialogWindow(string title, object content, string primaryText = "OK", string cancelText = "Cancel", string? subtitle = null)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        SetSubtitle(subtitle);
        DialogContentHost.Content = content;
        PrimaryButton.Content = primaryText;
        CancelButton.Content = cancelText;

        Loaded += (_, _) =>
        {
            if (!double.IsNaN(Height))
            {
                BodyScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            }
            AttachOwnerBackdrop();
        };
        Closed += (_, _) => DetachOwnerBackdrop();
    }

    public static bool? ShowDialog(Window owner, string title, object content, string primaryText = "OK", string cancelText = "Cancel", string? subtitle = null)
    {
        var dialog = new DialogWindow(title, content, primaryText, cancelText, subtitle) { Owner = owner };
        return dialog.ShowDialog();
    }

    protected void SetSubtitle(string? subtitle)
    {
        if (string.IsNullOrWhiteSpace(subtitle))
        {
            SubtitleText.Text = string.Empty;
            SubtitleText.Visibility = Visibility.Collapsed;
        }
        else
        {
            SubtitleText.Text = subtitle.Trim();
            SubtitleText.Visibility = Visibility.Visible;
        }
    }

    protected void ShowError(string message)
    {
        InlineErrorText.Text = SecretRedactor.Redact(message);
        InlineErrorBanner.Visibility = Visibility.Visible;
        BodyScroll.ScrollToTop();
    }

    protected void ClearError()
    {
        InlineErrorText.Text = string.Empty;
        InlineErrorBanner.Visibility = Visibility.Collapsed;
    }

    protected static Grid CreateFormGrid(double labelWidth = 148, params (string Label, UIElement Control, string? Hint)[] rows)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());

        var mutedBrush = (Brush)Application.Current.FindResource("MutedBrush");
        for (var i = 0; i < rows.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var label = new TextBlock
            {
                Text = rows[i].Label,
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                Foreground = mutedBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 8, 12, 8),
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetRow(label, i);
            Grid.SetColumn(label, 0);
            grid.Children.Add(label);

            UIElement rightContent = rows[i].Control;
            if (!string.IsNullOrWhiteSpace(rows[i].Hint))
            {
                var stack = new StackPanel();
                if (rightContent is FrameworkElement fe)
                {
                    fe.Margin = new Thickness(0, 4, 0, 0);
                }
                stack.Children.Add(rightContent);
                stack.Children.Add(new TextBlock
                {
                    Text = rows[i].Hint,
                    FontSize = 11.5,
                    Foreground = mutedBrush,
                    Margin = new Thickness(2, 3, 0, 4),
                    TextWrapping = TextWrapping.Wrap
                });
                rightContent = stack;
            }
            else if (rightContent is FrameworkElement fe)
            {
                fe.Margin = new Thickness(0, 5, 0, 5);
            }

            Grid.SetRow(rightContent, i);
            Grid.SetColumn(rightContent, 1);
            grid.Children.Add(rightContent);
        }

        return grid;
    }

    protected static (UIElement Container, Func<string> GetPassword) CreatePasswordField()
    {
        var passwordBox = new PasswordBox();
        var visibleBox = new TextBox { Visibility = Visibility.Collapsed };

        var toggle = new Button
        {
            Width = 34,
            Height = 34,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Focusable = false,
            ToolTip = "Show password"
        };

        var icon = new TextBlock
        {
            Text = "\uE7B3",
            FontFamily = (FontFamily)Application.Current.FindResource("FluentIconsFont"),
            FontSize = 14,
            Foreground = (Brush)Application.Current.FindResource("MutedBrush"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        toggle.Content = icon;

        toggle.Click += (_, _) =>
        {
            if (visibleBox.Visibility == Visibility.Visible)
            {
                passwordBox.Password = visibleBox.Text;
                visibleBox.Visibility = Visibility.Collapsed;
                passwordBox.Visibility = Visibility.Visible;
                toggle.ToolTip = "Show password";
                icon.Text = "\uE7B3";
                passwordBox.Focus();
            }
            else
            {
                visibleBox.Text = passwordBox.Password;
                passwordBox.Visibility = Visibility.Collapsed;
                visibleBox.Visibility = Visibility.Visible;
                toggle.ToolTip = "Hide password";
                icon.Text = "\uED1A";
                visibleBox.Focus();
                visibleBox.CaretIndex = visibleBox.Text.Length;
            }
        };

        var grid = new Grid();
        grid.Children.Add(passwordBox);
        grid.Children.Add(visibleBox);
        grid.Children.Add(toggle);

        return (grid, () => passwordBox.Visibility == Visibility.Visible ? passwordBox.Password : visibleBox.Text);
    }

    private void AttachOwnerBackdrop()
    {
        if (Owner?.Content is not Grid ownerGrid)
        {
            return;
        }

        // Avoid stacking multiple dimmers if a modal opens another modal.
        foreach (UIElement child in ownerGrid.Children)
        {
            if (child is Border b && Equals(b.Tag, BackdropTag))
            {
                return;
            }
        }

        _ownerGrid = ownerGrid;
        _ownerBackdrop = new Border
        {
            Tag = BackdropTag,
            Background = new SolidColorBrush(Color.FromArgb(110, 15, 41, 66)),
            IsHitTestVisible = false
        };
        if (ownerGrid.RowDefinitions.Count > 0)
        {
            Grid.SetRowSpan(_ownerBackdrop, ownerGrid.RowDefinitions.Count);
        }
        if (ownerGrid.ColumnDefinitions.Count > 0)
        {
            Grid.SetColumnSpan(_ownerBackdrop, ownerGrid.ColumnDefinitions.Count);
        }
        Panel.SetZIndex(_ownerBackdrop, 999);
        ownerGrid.Children.Add(_ownerBackdrop);
    }

    private void DetachOwnerBackdrop()
    {
        if (_ownerGrid is not null && _ownerBackdrop is not null)
        {
            _ownerGrid.Children.Remove(_ownerBackdrop);
            _ownerBackdrop = null;
            _ownerGrid = null;
        }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
        {
            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // Ignore if mouse button was already released.
            }
        }
    }

    private async void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isSubmitting)
        {
            return;
        }

        ClearError();
        if (ValidatePrimaryAsync is null)
        {
            DialogResult = true;
            return;
        }

        _isSubmitting = true;
        var originalContent = PrimaryButton.Content;
        PrimaryButton.IsEnabled = false;
        CancelButton.IsEnabled = false;
        CloseButton.IsEnabled = false;
        PrimaryButton.Content = "Working...";
        try
        {
            if (await ValidatePrimaryAsync())
            {
                DialogResult = true;
            }
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, $"Dialog:{Title}");
            ShowError(ExceptionHelper.ToFriendlyMessage(ex));
        }
        finally
        {
            _isSubmitting = false;
            if (IsLoaded && DialogResult is null)
            {
                PrimaryButton.Content = originalContent;
                PrimaryButton.IsEnabled = true;
                CancelButton.IsEnabled = true;
                CloseButton.IsEnabled = true;
            }
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isSubmitting)
        {
            return;
        }
        DialogResult = false;
    }

    private void DialogWindow_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !_isSubmitting)
        {
            DialogResult = false;
            e.Handled = true;
        }
    }
}
