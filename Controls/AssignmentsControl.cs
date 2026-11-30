using FinalProjectFleetLink.Forms;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Controls;

public sealed class AssignmentsControl : UserControl
{
    private readonly AssignmentService service = new();
    private readonly ComboBox branchComboBox = new();
    private readonly DateTimePicker historyFromPicker = new();
    private readonly DateTimePicker historyToPicker = new();
    private readonly DataGridView currentGrid = CreateGrid();
    private readonly DataGridView historyGrid = CreateGrid();
    private readonly TabControl tabs = new();
    private readonly Button assignButton = new();
    private readonly Button reassignButton = new();
    private readonly Button endButton = new();
    private readonly Button refreshButton = new();
    private bool loading;

    public AssignmentsControl()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;
        InitializeControls();
        Load += AssignmentsControl_Load;
    }

    private void InitializeControls()
    {
        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 62,
            BackColor = Color.Transparent
        };
        var title = new Label
        {
            Text = "Driver Assignments",
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        var subtitle = new Label
        {
            Text = "Assign vehicles to drivers, reassign active pairings, and review history.",
            Dock = DockStyle.Top,
            Height = 22,
            Font = AppTheme.BodySmall,
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent
        };
        headerPanel.Controls.Add(subtitle);
        headerPanel.Controls.Add(title);

        var toolbarCard = new RoundedCard
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingLG, AppTheme.SpacingMD, AppTheme.SpacingLG, AppTheme.SpacingMD)
        };

        var toolbarLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        toolbarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var leftFilters = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        branchComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        branchComboBox.Width = 200;
        branchComboBox.Margin = new Padding(0, 4, 0, 4);
        branchComboBox.SelectedIndexChanged += async (_, _) => await LoadCurrentAsync();
        leftFilters.Controls.Add(new Label
        {
            Text = "Branch",
            AutoSize = true,
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 8, 6, 4)
        });
        leftFilters.Controls.Add(branchComboBox);

        var rightButtons = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(AppTheme.SpacingMD, 2, 0, 2)
        };

        ConfigureButton(assignButton, $"{Icons.Add} Assign", isPrimary: true);
        ConfigureButton(reassignButton, $"{Icons.Edit} Reassign");
        ConfigureButton(endButton, "End Assignment");
        ConfigureButton(refreshButton, $"{Icons.Refresh} Refresh");
        assignButton.Click += AssignButton_Click;
        reassignButton.Click += ReassignButton_Click;
        endButton.Click += EndButton_Click;
        refreshButton.Click += async (_, _) => await LoadAllAsync();
        rightButtons.Controls.AddRange([refreshButton, reassignButton, endButton, assignButton]);

        toolbarLayout.Controls.Add(leftFilters, 0, 0);
        toolbarLayout.Controls.Add(rightButtons, 1, 0);
        toolbarCard.Controls.Add(toolbarLayout);

        var spacer = new Panel { Dock = DockStyle.Top, Height = AppTheme.SpacingMD, BackColor = Color.Transparent };

        var historyFilters = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 46,
            WrapContents = true,
            BackColor = Color.Transparent,
            Padding = new Padding(0, AppTheme.SpacingXS, 0, AppTheme.SpacingSM)
        };
        historyFromPicker.Format = DateTimePickerFormat.Short;
        historyFromPicker.Value = DateTime.Today.AddMonths(-1);
        historyFromPicker.Width = 115;
        historyFromPicker.Margin = new Padding(0, 4, AppTheme.SpacingMD, 4);
        historyToPicker.Format = DateTimePickerFormat.Short;
        historyToPicker.Value = DateTime.Today;
        historyToPicker.Width = 115;
        historyToPicker.Margin = new Padding(0, 4, AppTheme.SpacingMD, 4);
        var applyHistoryButton = new Button
        {
            Text = "Apply",
            Tag = "primary",
            Width = 84,
            Height = 30,
            Margin = new Padding(0, 2, 0, 2)
        };
        applyHistoryButton.Click += async (_, _) => await LoadHistoryAsync();
        historyFilters.Controls.AddRange([
            new Label { Text = "From", AutoSize = true, ForeColor = AppTheme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 8, 4, 4) }, historyFromPicker,
            new Label { Text = "To", AutoSize = true, ForeColor = AppTheme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 8, 4, 4) }, historyToPicker,
            applyHistoryButton
        ]);

        ConfigureCurrentGrid();
        ConfigureHistoryGrid();

        var currentCard = new RoundedCard
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingLG)
        };
        currentCard.Controls.Add(currentGrid);

        var historyCard = new RoundedCard
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.SpacingLG)
        };
        historyCard.Controls.Add(historyGrid);

        var currentPage = new TabPage("Current assignments")
        {
            BackColor = AppTheme.PageBackground,
            Padding = new Padding(0, AppTheme.SpacingSM, 0, 0)
        };
        currentPage.Controls.Add(currentCard);

        var historyPage = new TabPage("History")
        {
            BackColor = AppTheme.PageBackground,
            Padding = new Padding(0, AppTheme.SpacingSM, 0, 0)
        };
        historyPage.Controls.Add(historyCard);
        historyPage.Controls.Add(historyFilters);

        tabs.Dock = DockStyle.Fill;
        tabs.ItemSize = new Size(160, 34);
        tabs.TabPages.Add(currentPage);
        tabs.TabPages.Add(historyPage);

        Controls.Add(tabs);
        Controls.Add(spacer);
        Controls.Add(toolbarCard);
        Controls.Add(headerPanel);
    }

    private static void ConfigureButton(Button button, string text, bool isPrimary = false)
    {
        button.Text = text;
        button.Width = text == "End Assignment" ? 132 : 104;
        button.Height = 32;
        button.Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0);
        if (isPrimary) button.Tag = "primary";
    }

    private static DataGridView CreateGrid() => new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        RowHeadersVisible = false,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.None
    };

    private void ConfigureCurrentGrid()
    {
        currentGrid.AutoGenerateColumns = false;
        currentGrid.Columns.AddRange(
            TextColumn("AssignmentId", "Id", nameof(AssignmentListItem.AssignmentId)),
            TextColumn("PlateNo", "Vehicle plate", nameof(AssignmentListItem.PlateNo)),
            TextColumn("VehicleType", "Vehicle type", nameof(AssignmentListItem.VehicleType)),
            TextColumn("DriverName", "Driver", nameof(AssignmentListItem.DriverName)),
            TextColumn("LicenseExpiry", "License expiry", nameof(AssignmentListItem.LicenseExpiry)),
            TextColumn("StartDate", "Start Date", nameof(AssignmentListItem.StartDate)),
            TextColumn("BranchName", "Branch", nameof(AssignmentListItem.BranchName)));
        currentGrid.Columns[0].Visible = false;
    }

    private void ConfigureHistoryGrid()
    {
        historyGrid.AutoGenerateColumns = false;
        historyGrid.Columns.AddRange(
            TextColumn("PlateNo", "Vehicle plate", nameof(AssignmentListItem.PlateNo)),
            TextColumn("VehicleType", "Vehicle type", nameof(AssignmentListItem.VehicleType)),
            TextColumn("DriverName", "Driver", nameof(AssignmentListItem.DriverName)),
            TextColumn("StartDate", "Start Date", nameof(AssignmentListItem.StartDate)),
            TextColumn("EndDate", "End Date", nameof(AssignmentListItem.EndDate)),
            TextColumn("BranchName", "Branch", nameof(AssignmentListItem.BranchName)));
    }

    private static DataGridViewTextBoxColumn TextColumn(string name, string header, string property) => new()
    {
        Name = name,
        HeaderText = header,
        DataPropertyName = property
    };

    private async void AssignmentsControl_Load(object? sender, EventArgs e)
    {
        try
        {
            loading = true;
            var branches = await BranchFilterService.GetOptionsAsync(Module.Assignments);
            branchComboBox.DataSource = branches.ToList();
            branchComboBox.DisplayMember = nameof(BranchFilterOption.DisplayName);
            branchComboBox.ValueMember = nameof(BranchFilterOption.BranchId);
            await LoadAllAsync();
        }
        catch (Exception ex)
        {
            Ui.Error("Assignments could not be loaded.\n" + ExceptionHelper.ToFriendlyMessage(ex), "Assignments Error");
        }
        finally
        {
            loading = false;
        }
    }

    private async Task LoadAllAsync()
    {
        await LoadCurrentAsync();
        await LoadHistoryAsync();
    }

    private async Task LoadCurrentAsync()
    {
        if (loading) return;
        currentGrid.DataSource = (await service.GetCurrentAssignmentsAsync(GetBranchId())).ToList();
    }

    private async Task LoadHistoryAsync()
    {
        if (loading) return;
        historyGrid.DataSource = (await service.GetHistoryAsync(
            GetBranchId(),
            DateOnly.FromDateTime(historyFromPicker.Value),
            DateOnly.FromDateTime(historyToPicker.Value))).ToList();
    }

    private int? GetBranchId() => branchComboBox.SelectedItem is BranchFilterOption option ? option.BranchId : null;

    private async void AssignButton_Click(object? sender, EventArgs e)
    {
        using var form = new AssignmentForm(service, false);
        if (form.ShowDialog(this) == DialogResult.OK) await LoadAllAsync();
    }

    private async void ReassignButton_Click(object? sender, EventArgs e)
    {
        if (currentGrid.CurrentRow?.DataBoundItem is not AssignmentListItem assignment) return;
        using var form = new AssignmentForm(service, true, assignment.VehicleId);
        if (form.ShowDialog(this) == DialogResult.OK) await LoadAllAsync();
    }

    private async void EndButton_Click(object? sender, EventArgs e)
    {
        if (currentGrid.CurrentRow?.DataBoundItem is not AssignmentListItem assignment) return;
        using var picker = new DatePickerForm("End Assignment", assignment.StartDate);
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var result = await service.EndAssignmentAsync(assignment.AssignmentId, picker.SelectedDate);
            if (!result.Success) Ui.Warn(result.ErrorMessage, "End Assignment");
            else await LoadAllAsync();
        }
        catch (Exception ex)
        {
            Ui.Warn(ExceptionHelper.ToFriendlyMessage(ex), "End Assignment");
        }
    }

    private sealed class DatePickerForm : Form
    {
        private readonly DateTimePicker picker = new();
        public DateOnly SelectedDate => DateOnly.FromDateTime(picker.Value);
        public DatePickerForm(string title, DateOnly minimum)
        {
            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(340, 155);
            MinimizeBox = false;
            MaximizeBox = false;
            Padding = new Padding(AppTheme.SpacingLG);

            var card = new RoundedCard
            {
                Dock = DockStyle.Fill,
                CardColor = Color.White,
                BorderColor = AppTheme.BorderDefault,
                BorderWidth = 1f,
                BorderRadius = AppTheme.RadiusLarge,
                Padding = new Padding(AppTheme.SpacingLG)
            };

            picker.Format = DateTimePickerFormat.Short;
            picker.MinDate = minimum.ToDateTime(TimeOnly.MinValue);
            picker.MaxDate = DateTime.Today;
            picker.Value = DateTime.Today;
            picker.Dock = DockStyle.Top;

            var btnRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 40,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, AppTheme.SpacingXS, 0, 0)
            };
            var ok = new Button { Text = "End", DialogResult = DialogResult.OK, Width = 84, Height = 32, Margin = new Padding(AppTheme.SpacingSM, 0, 0, 0) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 84, Height = 32 };
            btnRow.Controls.Add(ok);
            btnRow.Controls.Add(cancel);

            card.Controls.Add(btnRow);
            card.Controls.Add(picker);
            Controls.Add(card);
            AcceptButton = ok;
            CancelButton = cancel;
            ThemeApplier.Apply(this);
        }
    }
}
