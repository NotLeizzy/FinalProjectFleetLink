using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public sealed class TripShipmentsDialog : DialogWindow
{
    private readonly TripShipmentService _service = new();
    private readonly int _tripId;
    private readonly SearchBox _search = new() { Width = 240, Margin = new Thickness(0, 0, 10, 0) };
    private readonly ComboBox _cargoType = new() { Width = 160 };
    private readonly TextBlock _summary = new() { FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _cargoRule = new() { FontSize = 12.5, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap };
    private readonly ListBox _assignedList = new() { DisplayMemberPath = nameof(ShipmentDisplayOption.Display) };
    private readonly ListBox _availableList = new() { DisplayMemberPath = nameof(ShipmentDisplayOption.Display) };
    private readonly Button _addButton = new() { Content = "<< Add", Margin = new Thickness(0, 0, 0, 8), ToolTip = "Assign selected pending shipment to this trip" };
    private readonly Button _removeButton = new() { Content = "Remove >>", ToolTip = "Remove selected shipment from this trip" };
    private bool _loading;
    private bool _mutating;
    private bool _canModify;

    public TripShipmentsDialog(int tripId)
        : base(
            $"Manage Shipments — Trip {tripId}",
            new Border(),
            primaryText: "Done",
            subtitle: "Assign pending shipments to this trip or remove them before dispatch.")
    {
        _tripId = tripId;
        Width = 880;
        Height = 600;
        CancelButton.Visibility = Visibility.Collapsed;
        DialogContentHost.Content = BuildContent();
        Loaded += async (_, _) => await InitializeAsync();
    }

    private UIElement BuildContent()
    {
        _addButton.Style = (Style)Application.Current.FindResource("PrimaryButtonStyle");
        _removeButton.Style = (Style)Application.Current.FindResource("SecondaryButtonStyle");
        _addButton.Click += async (_, _) => await AddSelectedAsync();
        _removeButton.Click += async (_, _) => await RemoveSelectedAsync();

        _search.SearchTextChanged += async (_, _) => { if (!_loading) await LoadViewAsync(); };
        _cargoType.SelectionChanged += async (_, _) => { if (!_loading) await LoadViewAsync(); };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var filters = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        filters.Children.Add(_search);
        filters.Children.Add(_cargoType);
        Grid.SetRow(filters, 0);
        root.Children.Add(filters);

        var summaryCard = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            BorderBrush = (Brush)Application.Current.FindResource("BorderBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 0, 12)
        };
        var summaryStack = new StackPanel();
        summaryStack.Children.Add(_summary);
        summaryStack.Children.Add(_cargoRule);
        summaryCard.Child = summaryStack;
        Grid.SetRow(summaryCard, 1);
        root.Children.Add(summaryCard);

        var lists = new Grid();
        lists.ColumnDefinitions.Add(new ColumnDefinition());
        lists.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(136) });
        lists.ColumnDefinitions.Add(new ColumnDefinition());

        var assignedPanel = BuildListSection("Shipments on this trip", _assignedList);
        Grid.SetColumn(assignedPanel, 0);
        lists.Children.Add(assignedPanel);

        var btnStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
        btnStack.Children.Add(_addButton);
        btnStack.Children.Add(_removeButton);
        Grid.SetColumn(btnStack, 1);
        lists.Children.Add(btnStack);

        var availablePanel = BuildListSection("Pending shipments available", _availableList);
        Grid.SetColumn(availablePanel, 2);
        lists.Children.Add(availablePanel);

        Grid.SetRow(lists, 2);
        root.Children.Add(lists);
        return root;
    }

    private static Grid BuildListSection(string title, ListBox list)
    {
        var g = new Grid();
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var header = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
        Grid.SetRow(header, 0);
        g.Children.Add(header);
        Grid.SetRow(list, 1);
        g.Children.Add(list);
        return g;
    }

    private async Task InitializeAsync()
    {
        _loading = true;
        _cargoType.ItemsSource = new List<CargoOption> { new(null, "All Cargo") }
            .Concat(Enum.GetValues<CargoType>().Select(c => new CargoOption(c, c.ToString())))
            .ToList();
        _cargoType.DisplayMemberPath = nameof(CargoOption.Display);
        _cargoType.SelectedIndex = 0;
        _loading = false;
        await LoadViewAsync();
    }

    private async Task LoadViewAsync()
    {
        try
        {
            ClearError();
            var cargo = (_cargoType.SelectedItem as CargoOption)?.Value;
            var view = await _service.GetViewAsync(_tripId, _search.Text, cargo);
            _assignedList.ItemsSource = view.AssignedShipments.Select(ToDisplayOption).ToList();
            _availableList.ItemsSource = view.AvailableShipments.Select(ToDisplayOption).ToList();
            _summary.Text = $"Trip {view.Trip.TripId}  •  Vehicle: {view.Trip.VehiclePlate}  •  Weight: {view.Summary.TotalWeightKg:N2} / {view.Summary.CapacityKg:N2} kg  •  Remaining: {view.Summary.RemainingCapacityKg:N2} kg";
            _summary.Foreground = (Brush)Application.Current.FindResource(view.Summary.OverCapacity ? "ErrorBrush" : "NavyBrush");
            _cargoRule.Text = view.Summary.CargoTypesCompatible ? "Cargo types are compatible with the vehicle." : view.Summary.CargoRuleMessage ?? string.Empty;
            _cargoRule.Foreground = (Brush)Application.Current.FindResource(view.Summary.CargoTypesCompatible ? "SuccessBrush" : "ErrorBrush");
            _canModify = view.Trip.Status == TripStatus.Scheduled;
            UpdateActionButtons();
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "TripShipments Load");
            ShowError("Trip shipments could not be loaded. " + ExceptionHelper.ToFriendlyMessage(ex));
        }
    }

    private void UpdateActionButtons()
    {
        _addButton.IsEnabled = _canModify && !_mutating;
        _removeButton.IsEnabled = _canModify && !_mutating;
    }

    private async Task AddSelectedAsync()
    {
        if (_mutating || _availableList.SelectedItem is not ShipmentDisplayOption option) return;
        _mutating = true;
        UpdateActionButtons();
        try
        {
            ClearError();
            var result = await _service.AddAsync(_tripId, option.Item.ShipmentId);
            if (!result.Success)
            {
                ShowError(result.ErrorMessage ?? "Could not add shipment.");
            }
            else
            {
                await LoadViewAsync();
            }
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "TripShipments Add");
            ShowError(ExceptionHelper.ToFriendlyMessage(ex));
        }
        finally
        {
            _mutating = false;
            UpdateActionButtons();
        }
    }

    private async Task RemoveSelectedAsync()
    {
        if (_mutating || _assignedList.SelectedItem is not ShipmentDisplayOption option) return;
        _mutating = true;
        UpdateActionButtons();
        try
        {
            ClearError();
            var result = await _service.RemoveAsync(_tripId, option.Item.ShipmentId);
            if (!result.Success)
            {
                ShowError(result.ErrorMessage ?? "Could not remove shipment.");
            }
            else
            {
                await LoadViewAsync();
            }
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "TripShipments Remove");
            ShowError(ExceptionHelper.ToFriendlyMessage(ex));
        }
        finally
        {
            _mutating = false;
            UpdateActionButtons();
        }
    }

    private static ShipmentDisplayOption ToDisplayOption(TripShipmentItem item) =>
        new(item, $"{item.ReferenceNo}  •  {item.WeightKg:N0} kg ({item.CargoType})  •  {item.Origin} → {item.Destination}");

    private sealed record ShipmentDisplayOption(TripShipmentItem Item, string Display);
    private sealed record CargoOption(CargoType? Value, string Display);
}

public sealed class TripStatusDialog : DialogWindow
{
    private readonly TripStatusService _service = new();
    private readonly int _tripId;
    private readonly TripStatus _status;
    private readonly CheckBox _distanceCheck = new() { Content = "Enter actual distance (km)", Margin = new Thickness(0, 10, 0, 6) };
    private readonly TextBox _distanceInput = new() { IsEnabled = false, MaxLength = 14 };

    public TripStatusDialog(int tripId, TripStatus status)
        : base(
            $"Update Trip Status — Trip {tripId}",
            new Border(),
            primaryText: status == TripStatus.Dispatched ? "Start Trip" : "Complete Trip",
            subtitle: status == TripStatus.Dispatched
                ? "Confirm departure and mark this trip as In Transit."
                : "Record completion and optional actual distance traveled.")
    {
        _tripId = tripId;
        _status = status;
        Width = 480;

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = $"Current status: {status}", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });

        if (status == TripStatus.InTransit)
        {
            _distanceCheck.Checked += (_, _) => _distanceInput.IsEnabled = true;
            _distanceCheck.Unchecked += (_, _) => _distanceInput.IsEnabled = false;
            stack.Children.Add(_distanceCheck);
            stack.Children.Add(_distanceInput);
        }

        DialogContentHost.Content = stack;
        ValidatePrimaryAsync = ApplyAsync;
    }

    private async Task<bool> ApplyAsync()
    {
        try
        {
            if (_status == TripStatus.Dispatched)
            {
                var result = await _service.StartAsync(_tripId);
                if (!result.Success)
                {
                    ShowError(result.ErrorMessage ?? "Could not start trip.");
                    return false;
                }
                return true;
            }
            if (_status == TripStatus.InTransit)
            {
                decimal? distance = null;
                if (_distanceCheck.IsChecked == true)
                {
                    if ((!decimal.TryParse(_distanceInput.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) &&
                         !decimal.TryParse(_distanceInput.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out parsed)) || parsed <= 0)
                    {
                        ShowError("Distance must be greater than 0 km when entered.");
                        return false;
                    }
                    distance = parsed;
                }

                var result = await _service.CompleteAsync(_tripId, distance);
                if (!result.Success)
                {
                    ShowError(result.ErrorMessage ?? "Could not complete trip.");
                    return false;
                }
                return true;
            }

            ShowError("Only Dispatched or InTransit trips can be updated.");
            return false;
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "TripStatus Update");
            ShowError(ExceptionHelper.ToFriendlyMessage(ex));
            return false;
        }
    }
}
