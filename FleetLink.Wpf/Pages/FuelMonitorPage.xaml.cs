using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public partial class FuelMonitorPage : UserControl
{
    private readonly FuelMonitorService _service = new();
    private IReadOnlyList<FuelMonitorRowDisplay> _rows = [];
    private bool _loading;
    private bool _canEdit;

    public event Action<string>? ActionChanged;

    public FuelMonitorPage(bool initialAbnormalOnly = false)
    {
        InitializeComponent();
        Header.Title = "Fuel Monitor";
        FromDate.SelectedDate = DateTime.Today.AddDays(-30);
        ToDate.SelectedDate = DateTime.Today;
        AbnormalOnly.IsChecked = initialAbnormalOnly;
        Search.SearchTextChanged += (_, _) => ApplyPlateSearch();
        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        var user = Session.CurrentUser;
        if (user is null) return;

        _canEdit = Permissions.GetAccessLevel(user.Role, Module.FuelMonitor) == AccessLevel.Full;
        RecordButton.Visibility = _canEdit ? Visibility.Visible : Visibility.Collapsed;
        EditButton.Visibility = _canEdit ? Visibility.Visible : Visibility.Collapsed;

        Header.Subtitle = user.Role == Role.FleetManager
            ? $"View-only fuel monitoring | {(Session.IsHeadOffice ? "All branches" : user.FullName)}"
            : "Track fuel consumption, abnormal efficiency flags, and vehicle fuel history.";

        try
        {
            _loading = true;
            BranchFilter.ItemsSource = await BranchFilterService.GetOptionsAsync(Module.FuelMonitor);
            BranchFilter.DisplayMemberPath = nameof(BranchFilterOption.DisplayName);
            BranchFilter.SelectedValuePath = nameof(BranchFilterOption.BranchId);
            if (BranchFilter.Items.Count > 0)
            {
                BranchFilter.SelectedIndex = 0;
            }
            if (!Session.IsHeadOffice)
            {
                BranchFilter.Visibility = Visibility.Collapsed;
            }
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Fuel Monitor Load");
            MessageDialog.Error(Window.GetWindow(this)!, "Fuel monitor filters could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Fuel Monitor Error");
        }
        finally
        {
            _loading = false;
        }

        UpdateButtons();
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        ActionChanged?.Invoke("Fuel Monitor");
        var branchId = (BranchFilter.SelectedItem as BranchFilterOption)?.BranchId;
        if (!Session.IsHeadOffice && branchId is null)
        {
            branchId = Session.CurrentUser?.BranchId;
        }

        var from = FromDate.SelectedDate?.Date;
        var to = ToDate.SelectedDate?.Date;
        var abnormalOnly = AbnormalOnly.IsChecked == true;

        await ServiceCallHelper.RunAsync(Window.GetWindow(this)!, async () =>
        {
            var result = await _service.GetAsync(branchId, null, from, to, abnormalOnly);
            _rows = result.Rows.Select(r => new FuelMonitorRowDisplay(
                r,
                $"₱{r.TotalCost:N2}",
                r.KmPerLiter?.ToString("0.##") ?? "-",
                r.IsAbnormal ? "Abnormal" : "Normal")).ToList();

            TotalLitersCard.Value = $"{result.Summary.TotalLiters:N2} L";
            TotalCostCard.Value = $"₱{result.Summary.TotalCost:N2}";
            AverageKmLCard.Value = result.Summary.AverageKmPerLiter > 0
                ? result.Summary.AverageKmPerLiter.ToString("0.##")
                : "-";
            AbnormalCountCard.Value = result.Summary.AbnormalCount.ToString("N0");

            ApplyPlateSearch();
        }, Busy, "Fuel Monitor Error");
    }

    private void ApplyPlateSearch()
    {
        var query = Search.Text.Trim();
        Grid.ItemsSource = string.IsNullOrWhiteSpace(query)
            ? _rows
            : _rows.Where(r => r.Row.PlateNo.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var item = Grid.SelectedItem as FuelMonitorRowDisplay;
        HistoryButton.IsEnabled = item is not null;
        RecordButton.IsEnabled = _canEdit;
        EditButton.IsEnabled = _canEdit && item is not null && item.Row.FuelDate >= DateTime.Now.AddDays(-FuelSettings.MaxEditAgeDays);
    }

    private async void RecordButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit) return;
        ActionChanged?.Invoke("Record fuel usage");
        var dialog = new FuelLogEditorDialog(_service) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Fuel Monitor");
        }
    }

    private async void EditButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit || Grid.SelectedItem is not FuelMonitorRowDisplay item) return;
        var owner = Window.GetWindow(this)!;
        var editItem = await ServiceCallHelper.RunAsync(owner, () => _service.GetForEditAsync(item.Row.FuelLogId), Busy, "Fuel Monitor Error");
        if (editItem is null) return;

        ActionChanged?.Invoke("Edit fuel usage");
        var dialog = new FuelLogEditorDialog(_service, editItem) { Owner = owner };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Fuel log details");
        }
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateButtons();
        ActionChanged?.Invoke(Grid.SelectedItem is FuelMonitorRowDisplay ? "Fuel log details" : "Fuel Monitor");
    }

    private async void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await OpenHistoryAsync();

    private async void HistoryButton_Click(object sender, RoutedEventArgs e) => await OpenHistoryAsync();

    private async Task OpenHistoryAsync()
    {
        if (Grid.SelectedItem is not FuelMonitorRowDisplay item) return;
        var owner = Window.GetWindow(this)!;
        var history = await ServiceCallHelper.RunAsync(owner, () => _service.GetVehicleHistoryAsync(item.Row.VehicleId), Busy, "Fuel History Error");
        if (history is null) return;

        var dialog = new VehicleFuelHistoryDialog(history) { Owner = owner };
        dialog.ShowDialog();
    }

    private async void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (IsInitialized && !_loading)
        {
            await RefreshAsync();
        }
    }

    private async void DateFilterChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (IsInitialized && !_loading)
        {
            await RefreshAsync();
        }
    }

    private sealed record FuelMonitorRowDisplay(
        FuelMonitorRow Row,
        string CostDisplay,
        string KmPerLiterDisplay,
        string FlagText);
}

public sealed class VehicleFuelHistoryDialog : DialogWindow
{
    public VehicleFuelHistoryDialog(FuelHistoryResult history)
        : base($"Vehicle Fuel History — {history.PlateNo}", new Border(), "Close", "Close")
    {
        Width = 740;
        Height = 460;
        CancelButton.Visibility = Visibility.Collapsed;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var summary = new TextBlock
        {
            Text = $"Vehicle: {history.PlateNo}   |   Expected Km/L: {history.ExpectedKmPerLiter:0.##}   |   Entries: {history.Rows.Count:N0}",
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 12)
        };
        Grid.SetRow(summary, 0);
        root.Children.Add(summary);

        var grid = new DataGrid
        {
            IsReadOnly = true,
            AutoGenerateColumns = false,
            ItemsSource = history.Rows
        };
        grid.Columns.Add(new DataGridTextColumn { Header = "Date", Binding = new System.Windows.Data.Binding(nameof(FuelHistoryRow.FuelDate)) { StringFormat = "yyyy-MM-dd HH:mm" }, Width = 140 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Liters", Binding = new System.Windows.Data.Binding(nameof(FuelHistoryRow.Liters)) { StringFormat = "0.##" }, Width = 80 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Cost", Binding = new System.Windows.Data.Binding(nameof(FuelHistoryRow.TotalCost)) { StringFormat = "0.00" }, Width = 95 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Odometer", Binding = new System.Windows.Data.Binding(nameof(FuelHistoryRow.Odometer)) { StringFormat = "N0" }, Width = 95 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Km/L", Binding = new System.Windows.Data.Binding(nameof(FuelHistoryRow.KmPerLiter)) { StringFormat = "0.##" }, Width = 75 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Abnormal", Binding = new System.Windows.Data.Binding(nameof(FuelHistoryRow.IsAbnormal)), Width = 80 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Recorded By", Binding = new System.Windows.Data.Binding(nameof(FuelHistoryRow.RecordedBy)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });

        Grid.SetRow(grid, 1);
        root.Children.Add(grid);
        DialogContentHost.Content = root;
    }
}
