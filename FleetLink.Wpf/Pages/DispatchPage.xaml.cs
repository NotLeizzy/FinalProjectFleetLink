using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public partial class DispatchPage : UserControl
{
    private readonly DispatchService _dispatchService = new();
    private readonly TripService _tripService = new();
    private IReadOnlyList<CheckResult> _checks = [];
    private bool _loading;

    public event Action<string>? ActionChanged;

    public DispatchPage()
    {
        InitializeComponent();
        Header.Title = "Dispatch";
        Header.Subtitle = "Run pre-dispatch checks (C1–C7 + shipments) and dispatch scheduled trips.";
        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        ActionChanged?.Invoke("Dispatch");
        try
        {
            _loading = true;
            var branches = await BranchFilterService.GetOptionsAsync(Module.Dispatch);
            BranchFilter.ItemsSource = branches.ToList();
            BranchFilter.DisplayMemberPath = nameof(BranchFilterOption.DisplayName);
            BranchFilter.SelectedValuePath = nameof(BranchFilterOption.BranchId);
            if (BranchFilter.Items.Count > 0) BranchFilter.SelectedIndex = 0;
            if (!Session.IsHeadOffice) BranchFilter.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Dispatch Load");
            MessageDialog.Error(Window.GetWindow(this)!, "Dispatch filters could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Dispatch Error");
        }
        finally
        {
            _loading = false;
        }

        await LoadTripsAsync();
    }

    private int? GetBranchId()
    {
        var branchId = (BranchFilter.SelectedItem as BranchFilterOption)?.BranchId;
        if (!Session.IsHeadOffice && branchId is null)
        {
            branchId = Session.CurrentUser?.BranchId;
        }
        return branchId;
    }

    private async Task LoadTripsAsync()
    {
        var branchId = GetBranchId();
        await ServiceCallHelper.RunAsync(Window.GetWindow(this)!, async () =>
        {
            var scheduled = await _tripService.GetTripsAsync(TripStatus.Scheduled, null, null, null, branchId, false);
            var options = scheduled.Select(t => new TripOption(t.TripId, $"Trip {t.TripId} — {t.VehiclePlate} / {t.DriverName} ({t.ShipmentCount} shipments)")).ToList();
            TripComboBox.ItemsSource = options;
            TripComboBox.DisplayMemberPath = nameof(TripOption.Display);
            TripComboBox.SelectedValuePath = nameof(TripOption.TripId);
            if (options.Count > 0)
            {
                TripComboBox.SelectedIndex = 0;
            }
            else
            {
                _checks = [];
                ChecksGrid.ItemsSource = Array.Empty<CheckRow>();
                SummaryText.Text = "No scheduled trips available to dispatch.";
                SummaryBanner.Background = new SolidColorBrush(Color.FromRgb(241, 245, 249));
                SummaryText.Foreground = (Brush)FindResource("NavyBrush");
                DispatchButton.IsEnabled = false;
            }

            var dispatched = await _tripService.GetTripsAsync(TripStatus.Dispatched, null, null, null, branchId, false);
            DispatchedGrid.ItemsSource = dispatched.Select(t => new DispatchedTripRow(t, (int)t.Status)).ToList();
        }, Busy, "Dispatch Error");
    }

    private async Task LoadChecksAsync()
    {
        if (TripComboBox.SelectedItem is not TripOption trip)
        {
            return;
        }

        ActionChanged?.Invoke($"Dispatch trip {trip.TripId}");
        RecheckButton.IsEnabled = false;
        DispatchButton.IsEnabled = false;

        try
        {
            _checks = await _dispatchService.RunChecksAsync(trip.TripId);
            ChecksGrid.ItemsSource = _checks.Select(c => new CheckRow(c.Code, c.Name, c.Passed, c.Passed ? "Pass" : "Fail", c.Message)).ToList();
            var passed = _checks.Count(c => c.Passed);
            var failed = _checks.Count - passed;
            SummaryText.Text = failed == 0
                ? $"All {passed} checks passed. Dispatch is available."
                : $"{failed} check(s) failed. Resolve the failures before dispatching.";
            SummaryBanner.Background = new SolidColorBrush(failed == 0 ? Color.FromRgb(220, 252, 231) : Color.FromRgb(254, 226, 226));
            SummaryText.Foreground = new SolidColorBrush(failed == 0 ? Color.FromRgb(22, 101, 52) : Color.FromRgb(185, 28, 28));
            DispatchButton.IsEnabled = _checks.Count > 0 && failed == 0;
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Dispatch Checks");
            SummaryText.Text = ExceptionHelper.ToFriendlyMessage(ex);
            SummaryBanner.Background = new SolidColorBrush(Color.FromRgb(254, 226, 226));
            SummaryText.Foreground = new SolidColorBrush(Color.FromRgb(185, 28, 28));
        }
        finally
        {
            RecheckButton.IsEnabled = true;
        }
    }

    private async void TripComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading && TripComboBox.SelectedItem is TripOption)
        {
            await LoadChecksAsync();
        }
    }

    private async void BranchFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsInitialized && !_loading)
        {
            await LoadTripsAsync();
        }
    }

    private async void RecheckButton_Click(object sender, RoutedEventArgs e) => await LoadChecksAsync();

    private async void DispatchButton_Click(object sender, RoutedEventArgs e)
    {
        if (TripComboBox.SelectedItem is not TripOption trip) return;
        var owner = Window.GetWindow(this)!;
        DispatchButton.IsEnabled = false;

        try
        {
            var result = await _dispatchService.DispatchAsync(trip.TripId);
            _checks = result.Checks;
            if (!result.Success)
            {
                ChecksGrid.ItemsSource = _checks.Select(c => new CheckRow(c.Code, c.Name, c.Passed, c.Passed ? "Pass" : "Fail", c.Message)).ToList();
                MessageDialog.Warning(owner, result.ErrorMessage ?? "Dispatch failed.", "Dispatch");
                await LoadChecksAsync();
                return;
            }

            ToastService.Success("Trip dispatched.");
            await LoadTripsAsync();
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Dispatch");
            ToastService.Error("The trip could not be dispatched: " + ExceptionHelper.ToFriendlyMessage(ex));
        }
        finally
        {
            DispatchButton.IsEnabled = _checks.Count > 0 && _checks.All(c => c.Passed);
        }
    }

    private sealed record TripOption(int TripId, string Display);
    private sealed record CheckRow(string Code, string Name, bool Passed, string ResultText, string Message);
    private sealed record DispatchedTripRow(TripListItem Item, int StatusCode);
}
