using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FleetLink.Wpf.Helpers;

namespace FleetLink.Wpf;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private static ImageSource? _sharedWindowIcon;

    public static SyncCoordinator SyncCoordinator { get; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Ensure every Window (including future dialogs) inherits the FleetLink icon even if it omits AppWindowStyle.
        EventManager.RegisterClassHandler(
            typeof(Window),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) =>
            {
                if (sender is Window window && window.Icon is null)
                {
                    window.Icon = GetSharedWindowIcon();
                }
            }));

        SyncCoordinator.Start();

        var loginWindow = new LoginWindow();
        MainWindow = loginWindow;
        loginWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SyncCoordinator.Shutdown();
        base.OnExit(e);
    }

    private static ImageSource GetSharedWindowIcon()
    {
        if (_sharedWindowIcon is null)
        {
            var frame = BitmapFrame.Create(
                new Uri("pack://application:,,,/FleetLink;component/Assets/FleetLink.ico", UriKind.Absolute));
            frame.Freeze();
            _sharedWindowIcon = frame;
        }
        return _sharedWindowIcon;
    }
}

