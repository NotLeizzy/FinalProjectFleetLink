using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;

namespace FleetLink.Wpf.Pages;

public partial class AssignmentsPage : UserControl
{
    private readonly AssignmentService _service = new();
    private IReadOnlyList<AssignmentRow> _allRows = [];
    private bool _loading;

    public event Action<string>? ActionChanged;

    public AssignmentsPage()
    {
        InitializeComponent();
        Header.Title = "Driver Assignments";
        ConfigureFilters();
        Search.SearchTextChanged += (_, _) => ApplySearch();
        Loaded += async (_, _) => await InitializeAsync();
    }

    private void ConfigureFilters()
    {
        StatusFilter.Items.Add(new StatusFilterOption(AssignmentStatusFilter.Current, "Current"));
        StatusFilter.Items.Add(new StatusFilterOption(AssignmentStatusFilter.Ended, "Ended"));
        StatusFilter.Items.Add(new StatusFilterOption(AssignmentStatusFilter.All, "All"));
        StatusFilter.SelectedIndex = 0;
    }

    private async Task InitializeAsync()
    {
        var user = Session.CurrentUser;
        if (user is null) return;

        Header.Subtitle = Session.IsHeadOffice
            ? "Assign vehicles to drivers, reassign active pairings, and review history."
            : $"Branch scope | {user.FullName}";

        try
        {
            _loading = true;
            BranchFilter.ItemsSource = await BranchFilterService.GetOptionsAsync(Module.Assignments);
            BranchFilter.DisplayMemberPath = nameof(BranchFilterOption.DisplayName);
            BranchFilter.SelectedValuePath = nameof(BranchFilterOption.BranchId);
            if (BranchFilter.Items.Count > 0)
            {
                BranchFilter.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Assignments Load");
            MessageDialog.Error(Window.GetWindow(this)!, "Assignments could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Assignments Error");
        }
        finally
        {
            _loading = false;
        }

        UpdateActionButtons();
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        ActionChanged?.Invoke("Assignments");
        var status = (StatusFilter.SelectedItem as StatusFilterOption)?.Filter ?? AssignmentStatusFilter.Current;
        var branchId = (BranchFilter.SelectedItem as BranchFilterOption)?.BranchId;

        await ServiceCallHelper.RunAsync(Window.GetWindow(this)!, async () =>
        {
            IReadOnlyList<AssignmentListItem> items;
            if (status == AssignmentStatusFilter.Current)
            {
                items = await _service.GetCurrentAssignmentsAsync(branchId);
            }
            else
            {
                var history = await _service.GetHistoryAsync(branchId, null, null);
                items = status == AssignmentStatusFilter.Ended
                    ? history.Where(a => a.EndDate is not null).ToList()
                    : history;
            }

            _allRows = items.Select(a => new AssignmentRow(a, a.EndDate is null, a.EndDate is null ? "Active" : "Ended")).ToList();
            ApplySearch();
        }, Busy, "Assignments Error");
    }

    private void ApplySearch()
    {
        var query = Search.Text.Trim();
        Grid.ItemsSource = string.IsNullOrWhiteSpace(query)
            ? _allRows
            : _allRows.Where(r =>
                $"{r.Item.PlateNo} {r.Item.DriverName} {r.Item.BranchName} {r.StatusText}"
                    .Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        UpdateActionButtons();
    }

    private void UpdateActionButtons()
    {
        var isCurrent = Grid.SelectedItem is AssignmentRow { IsCurrent: true };
        ReassignButton.IsEnabled = isCurrent;
        EndButton.IsEnabled = isCurrent;
    }

    private async void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        ActionChanged?.Invoke("Assign driver");
        var dialog = new AssignmentEditorDialog(_service, reassign: false) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Assignments");
        }
    }

    private async void ReassignButton_Click(object sender, RoutedEventArgs e) => await ReassignSelectedAsync();

    private async void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await ReassignSelectedAsync();

    private async Task ReassignSelectedAsync()
    {
        if (Grid.SelectedItem is not AssignmentRow { IsCurrent: true } row) return;
        ActionChanged?.Invoke("Reassign driver");
        var dialog = new AssignmentEditorDialog(_service, reassign: true, row.Item.VehicleId) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Reassign driver");
        }
    }

    private async void EndButton_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not AssignmentRow { IsCurrent: true } row) return;
        ActionChanged?.Invoke("End assignment");
        var dialog = new EndAssignmentDialog(_service, row.Item) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ToastService.Success("Saved.");
            await RefreshAsync();
        }
        else
        {
            ActionChanged?.Invoke("Assignments");
        }
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateActionButtons();
        if (Grid.SelectedItem is AssignmentRow { IsCurrent: true })
        {
            ActionChanged?.Invoke("Reassign driver");
        }
        else
        {
            ActionChanged?.Invoke("Assignments");
        }
    }

    private async void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (IsInitialized && !_loading)
        {
            await RefreshAsync();
        }
    }

    private enum AssignmentStatusFilter
    {
        Current,
        Ended,
        All
    }

    private sealed record StatusFilterOption(AssignmentStatusFilter Filter, string Display)
    {
        public override string ToString() => Display;
    }

    private sealed record AssignmentRow(AssignmentListItem Item, bool IsCurrent, string StatusText);
}
