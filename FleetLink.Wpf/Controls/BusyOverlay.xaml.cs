using System.Windows;
using System.Windows.Controls;

namespace FleetLink.Wpf.Controls;

public partial class BusyOverlay : UserControl
{
    public static readonly DependencyProperty IsBusyProperty = DependencyProperty.Register(nameof(IsBusy), typeof(bool), typeof(BusyOverlay), new PropertyMetadata(false));
    public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(nameof(Message), typeof(string), typeof(BusyOverlay), new PropertyMetadata("Working..."));

    private readonly object _gate = new();
    private int _busyCount;

    public bool IsBusy
    {
        get => (bool)GetValue(IsBusyProperty);
        set => SetValue(IsBusyProperty, value);
    }

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public BusyOverlay() => InitializeComponent();

    public void BeginBusy(string? message = null)
    {
        bool show;
        lock (_gate)
        {
            _busyCount++;
            show = _busyCount > 0;
        }
        UpdateUi(show, message);
    }

    public void EndBusy()
    {
        bool show;
        lock (_gate)
        {
            _busyCount = Math.Max(0, _busyCount - 1);
            show = _busyCount > 0;
        }
        UpdateUi(show, null);
    }

    private void UpdateUi(bool show, string? message)
    {
        if (Dispatcher.CheckAccess())
        {
            if (message is not null) Message = message;
            IsBusy = show;
        }
        else
        {
            _ = Dispatcher.InvokeAsync(() =>
            {
                if (message is not null) Message = message;
                IsBusy = show;
            });
        }
    }
}
