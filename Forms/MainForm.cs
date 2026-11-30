using FinalProjectFleetLink.Controls;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.UI;
using Microsoft.EntityFrameworkCore;
using System.Drawing.Drawing2D;

namespace FinalProjectFleetLink.Forms;

public sealed class MainForm : Form
{
    // ── Original fields (untouched names/types) ───────────────────────────────
    private readonly Panel contentPanel = new();
    private readonly FlowLayoutPanel sidebarPanel = new();
    private readonly Label branchLabel = new();
    private readonly Dictionary<Module, Button> moduleButtons = new();
    private Button? activeButton;

    // ── New visual fields ─────────────────────────────────────────────────────
    private readonly Panel sidebarContainer = new();
    private readonly Panel topBar = new();
    private readonly Label pageTitleLabel = new();
    private readonly Panel branchChip = new();
    private readonly Label branchChipLabel = new();
    private string _currentBranchName = "Loading…";

    public MainForm()
    {
        if (!Session.IsLoggedIn)
            throw new InvalidOperationException("A logged-in user is required to open the main form.");

        InitializeForm();
        Load += MainForm_Load;
        FormClosed += (_, _) => Session.Logout();
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Form initialisation
    // ─────────────────────────────────────────────────────────────────────────

    private void InitializeForm()
    {
        Text = "FleetLink";
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(1000, 640);
        Font = AppTheme.BodyFont;
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;

        BuildTopBar();
        BuildSidebarContainer();
        BuildContentPanel();

        // Z-order: top bar front, sidebar second, content fills the rest
        Controls.Add(contentPanel);
        Controls.Add(sidebarContainer);
        Controls.Add(topBar);

        BuildSidebar(Session.CurrentUser!.Role);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Top bar
    // ─────────────────────────────────────────────────────────────────────────

    private void BuildTopBar()
    {
        topBar.Dock = DockStyle.Top;
        topBar.Height = 60;
        topBar.BackColor = AppTheme.TopBarBackground;
        topBar.Padding = new Padding(AppTheme.Spacing2XL, 0, AppTheme.SpacingXL, 0);

        // Bottom separator line
        topBar.Paint += (s, e) =>
        {
            if (s is not Panel p) return;
            using var pen = new Pen(AppTheme.BorderDefault, 1);
            e.Graphics.DrawLine(pen, 0, p.Height - 1, p.Width, p.Height - 1);
        };

        // Page title (left)
        pageTitleLabel.AutoSize = false;
        pageTitleLabel.Height = 60;
        pageTitleLabel.Width = 400;
        pageTitleLabel.TextAlign = ContentAlignment.MiddleLeft;
        pageTitleLabel.Font = AppTheme.SectionFont;
        pageTitleLabel.ForeColor = AppTheme.TextPrimary;
        pageTitleLabel.Text = "Dashboard";
        pageTitleLabel.Location = new Point(AppTheme.Spacing2XL, 0);

        // Right cluster
        var rightPanel = new Panel
        {
            Dock = DockStyle.Right,
            Width = 320,
            BackColor = Color.Transparent
        };

        // Branch chip
        branchChip.Height = 28;
        branchChip.Width = 150;
        branchChipLabel.AutoSize = true;
        branchChipLabel.ForeColor = AppTheme.TextSecondary;
        branchChipLabel.Font = AppTheme.SmallFont;
        branchChipLabel.Text = "Loading…";
        branchChip.Controls.Add(branchChipLabel);
        branchChip.Paint += (s, e) =>
        {
            if (s is not Panel p) return;
            var rect = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
            using var path = RoundedRect(rect, AppTheme.RadiusSmall);
            using var bg = new SolidBrush(AppTheme.SurfaceBackground);
            using var border = new Pen(AppTheme.BorderDefault, 1);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.FillPath(bg, path);
            e.Graphics.DrawPath(border, path);
        };

        // User initials badge
        var user = Session.CurrentUser!;
        var initials = GetInitials(user.FullName);
        var userBadge = new Panel { Width = 36, Height = 36 };
        userBadge.Paint += (s, e) =>
        {
            if (s is not Panel p) return;
            var rect = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
            using var bg = new SolidBrush(AppTheme.AmberAccent);
            using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var font = AppTheme.GetFont(9f, System.Drawing.FontStyle.Bold);
            using var brush = new SolidBrush(AppTheme.TextPrimary);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.FillEllipse(bg, rect);
            e.Graphics.DrawString(initials, font, brush, new RectangleF(0, 0, p.Width, p.Height), fmt);
        };

        // Layout right items
        rightPanel.Resize += (_, _) =>
        {
            userBadge.Left   = rightPanel.Width - userBadge.Width - AppTheme.SpacingLG;
            userBadge.Top    = (rightPanel.Height - userBadge.Height) / 2;
            branchChip.Width = Math.Max(80, rightPanel.Width - userBadge.Width - AppTheme.SpacingLG * 3 - 4);
            branchChip.Left  = rightPanel.Width - userBadge.Width - AppTheme.SpacingLG * 2 - branchChip.Width;
            branchChip.Top   = (rightPanel.Height - branchChip.Height) / 2;
            branchChipLabel.Left = AppTheme.SpacingSM;
            branchChipLabel.Top  = (branchChip.Height - branchChipLabel.Height) / 2;
        };

        rightPanel.Controls.Add(branchChip);
        rightPanel.Controls.Add(userBadge);
        topBar.Controls.Add(rightPanel);
        topBar.Controls.Add(pageTitleLabel);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Sidebar container (navy gradient panel + sidebarPanel flow)
    // ─────────────────────────────────────────────────────────────────────────

    private void BuildSidebarContainer()
    {
        sidebarContainer.Dock = DockStyle.Left;
        sidebarContainer.Width = 240;
        sidebarContainer.BackColor = AppTheme.SidebarBackground;

        // Navy gradient paint
        sidebarContainer.Paint += (s, e) =>
        {
            if (s is not Panel p) return;
            using var brush = new LinearGradientBrush(
                new Point(0, 0), new Point(0, p.Height),
                AppTheme.NavyDark, AppTheme.NavyMedium);
            e.Graphics.FillRectangle(brush, p.ClientRectangle);
        };

        // ── Logo tile at the top ───────────────────────────────────────────
        var logoArea = new Panel
        {
            Height = 72,
            Dock = DockStyle.Top,
            BackColor = Color.Transparent
        };
        // Reuse the existing LogoTile from the login screen
        var logoTile = new LogoTile
        {
            Width = 44,
            Height = 44
        };
        var logoWordmark = new Label
        {
            Text = "FleetLink",
            AutoSize = true,
            ForeColor = Color.White,
            Font = AppTheme.GetFont(13f, System.Drawing.FontStyle.Bold),
            BackColor = Color.Transparent
        };
        logoArea.Controls.Add(logoTile);
        logoArea.Controls.Add(logoWordmark);
        logoArea.Resize += (_, _) =>
        {
            logoTile.Left   = AppTheme.SpacingLG;
            logoTile.Top    = (logoArea.Height - logoTile.Height) / 2;
            logoWordmark.Left = logoTile.Right + AppTheme.SpacingSM;
            logoWordmark.Top  = logoTile.Top + (logoTile.Height - logoWordmark.Height) / 2;
        };

        // ── Menu scroll area ───────────────────────────────────────────────
        sidebarPanel.Dock = DockStyle.Fill;
        sidebarPanel.FlowDirection = FlowDirection.TopDown;
        sidebarPanel.WrapContents = false;
        sidebarPanel.AutoScroll = true;
        sidebarPanel.BackColor = Color.Transparent;
        sidebarPanel.Padding = new Padding(0, AppTheme.SpacingMD, 0, 0);

        // ── User card + sign-out at the bottom ────────────────────────────
        var bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 90,
            BackColor = Color.Transparent,
            Padding = new Padding(AppTheme.SpacingSM, AppTheme.SpacingSM, AppTheme.SpacingSM, AppTheme.SpacingSM)
        };
        // Separator line above
        bottomPanel.Paint += (s, e) =>
        {
            if (s is not Panel p) return;
            using var pen = new Pen(Color.FromArgb(40, 255, 255, 255), 1);
            e.Graphics.DrawLine(pen, AppTheme.SpacingSM, 0, p.Width - AppTheme.SpacingSM, 0);
        };

        // Initials badge
        var user = Session.CurrentUser!;
        var userInitials = GetInitials(user.FullName);
        var sideBadge = new Panel { Width = 32, Height = 32, Left = AppTheme.SpacingMD, Top = 10 };
        sideBadge.Paint += (s, e) =>
        {
            if (s is not Panel p) return;
            var rect = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
            using var bg = new SolidBrush(AppTheme.AmberAccent);
            using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var font = AppTheme.GetFont(8.5f, System.Drawing.FontStyle.Bold);
            using var brush = new SolidBrush(AppTheme.TextPrimary);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.FillEllipse(bg, rect);
            e.Graphics.DrawString(userInitials, font, brush, new RectangleF(0, 0, p.Width, p.Height), fmt);
        };

        var nameLabel = new Label
        {
            Text = user.FullName,
            AutoSize = false,
            Width = 140,
            Height = 16,
            ForeColor = Color.White,
            Font = AppTheme.GetFont(9f, System.Drawing.FontStyle.Bold),
            BackColor = Color.Transparent,
            Left = sideBadge.Right + AppTheme.SpacingSM,
            Top = sideBadge.Top
        };
        var roleLabel = new Label
        {
            Text = GetRoleName(user.Role),
            AutoSize = false,
            Width = 140,
            Height = 14,
            ForeColor = Color.FromArgb(180, 255, 255, 255),
            Font = AppTheme.SmallFont,
            BackColor = Color.Transparent,
            Left = nameLabel.Left,
            Top = nameLabel.Bottom + 1
        };

        // Sign-out button (bottom of sidebar)
        var logoutButton = new Button
        {
            Text = $"{Icons.Logout}  Sign out",
            Dock = DockStyle.Bottom,
            Height = 36,
            FlatStyle = FlatStyle.Flat,
            ForeColor = Color.FromArgb(200, 255, 255, 255),
            BackColor = Color.Transparent,
            Font = AppTheme.GetFont(9.5f),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(AppTheme.SpacingMD, 0, 0, 0),
            Cursor = Cursors.Hand
        };
        logoutButton.FlatAppearance.BorderSize = 0;
        logoutButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 255, 255, 255);
        logoutButton.FlatAppearance.MouseDownBackColor = Color.FromArgb(50, 255, 255, 255);

        // ── ORIGINAL logout logic (unchanged) ─────────────────────────────
        logoutButton.Click += (_, _) =>
        {
            Session.Logout();
            Close();
        };

        bottomPanel.Controls.Add(logoutButton);
        bottomPanel.Controls.Add(sideBadge);
        bottomPanel.Controls.Add(nameLabel);
        bottomPanel.Controls.Add(roleLabel);

        sidebarContainer.Controls.Add(sidebarPanel);
        sidebarContainer.Controls.Add(bottomPanel);
        sidebarContainer.Controls.Add(logoArea);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Content panel
    // ─────────────────────────────────────────────────────────────────────────

    private void BuildContentPanel()
    {
        contentPanel.Dock = DockStyle.Fill;
        contentPanel.BackColor = AppTheme.PageBackground;
        contentPanel.Padding = new Padding(AppTheme.Spacing2XL); // 24 px
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Sidebar menu items  — SAME logic as original BuildSidebar
    // ─────────────────────────────────────────────────────────────────────────

    private void BuildSidebar(Role role)
    {
        foreach (var module in Enum.GetValues<Module>())
        {
            if (!Permissions.CanAccess(role, module))
                continue;

            var moduleButton = new Button
            {
                Text = $"  {GetModuleIcon(module)}  {GetModuleName(module)}",
                Tag = module,
                Width = 220,
                Height = 44,
                Margin = new Padding(0, 1, 0, 1),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(210, 255, 255, 255),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(AppTheme.SpacingMD, 0, 0, 0),
                Cursor = Cursors.Hand,
                Font = AppTheme.GetFont(9.5f)
            };
            moduleButton.FlatAppearance.BorderSize = 0;
            moduleButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 255, 255, 255);
            moduleButton.FlatAppearance.MouseDownBackColor = Color.FromArgb(50, 255, 255, 255);

            // Orange left-bar + lighter bg when selected — via owner draw
            moduleButton.Paint += SidebarButton_Paint;

            // ── ORIGINAL click handler (unchanged) ────────────────────────
            moduleButton.Click += ModuleButton_Click;
            moduleButtons[module] = moduleButton;
            sidebarPanel.Controls.Add(moduleButton);
        }
    }

    private void SidebarButton_Paint(object? sender, PaintEventArgs e)
    {
        if (sender is not Button btn) return;
        bool isActive = btn == activeButton;

        // Background
        Color bg = isActive
            ? Color.FromArgb(50, 255, 255, 255)
            : (btn.ClientRectangle.Contains(btn.PointToClient(Control.MousePosition))
               ? Color.FromArgb(25, 255, 255, 255)
               : Color.Transparent);

        using var bgBrush = new SolidBrush(bg);
        e.Graphics.FillRectangle(bgBrush, btn.ClientRectangle);

        // Orange left accent bar (3 px)
        if (isActive)
        {
            using var accent = new SolidBrush(AppTheme.AmberAccent);
            e.Graphics.FillRectangle(accent, 0, 4, 3, btn.Height - 8);
        }

        // Text
        TextRenderer.DrawText(
            e.Graphics,
            btn.Text,
            btn.Font,
            btn.ClientRectangle,
            isActive ? Color.White : Color.FromArgb(210, 255, 255, 255),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Module navigation — SAME logic as original
    // ─────────────────────────────────────────────────────────────────────────

    private void ModuleButton_Click(object? sender, EventArgs e)
    {
        if (sender is Button { Tag: Module module } button)
            ShowModule(module, button);
    }

    private void ShowModule(Module module, Button button)
    {
        // ── ORIGINAL active-state tracking ────────────────────────────────
        activeButton?.Invalidate();   // repaint old (removes accent bar)
        activeButton = button;
        activeButton.Invalidate();    // repaint new (shows accent bar)

        // Update top-bar page title
        pageTitleLabel.Text = GetModuleName(module);

        // ── ORIGINAL control swap (unchanged) ─────────────────────────────
        var nextControl = CreateModuleControl(module);

        // Apply theme to child screen in one central place
        ThemeApplier.Apply(nextControl);

        var oldControl = contentPanel.Controls.Count == 0 ? null : contentPanel.Controls[0];
        contentPanel.Controls.Clear();
        oldControl?.Dispose();

        nextControl.Dock = DockStyle.Fill;
        contentPanel.Controls.Add(nextControl);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ORIGINAL CreateModuleControl — unchanged
    // ─────────────────────────────────────────────────────────────────────────

    private static UserControl CreateModuleControl(Module module)
    {
        return module switch
        {
            Module.Branches    => new BranchesControl(),
            Module.Users       => new UsersControl(),
            Module.Dashboard   => Session.CurrentUser?.Role switch
            {
                Role.Dispatcher        => new DispatcherDashboardControl(),
                Role.MaintenanceOfficer => new MaintenanceDashboardControl(),
                Role.FuelFinanceClerk  => new FuelDashboardControl(),
                _                      => new DashboardControl()
            },
            Module.Reports     => new ReportsControl(),
            Module.FuelMonitor => new FuelMonitorControl(),
            Module.Assignments => new AssignmentsControl(),
            Module.Shipments   => new ShipmentsControl(),
            Module.Trips       => new TripsControl(),
            Module.Maintenance => new MaintenanceControl(),
            Module.Vehicles    => new VehiclesControl(),
            Module.Drivers     => new DriversControl(),
            _                  => new PlaceholderControl(module)
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ORIGINAL Load handler — unchanged logic
    // ─────────────────────────────────────────────────────────────────────────

    private async void MainForm_Load(object? sender, EventArgs e)
    {
        // Apply theme to the shell itself
        ThemeApplier.Apply(this);

        if (Session.CurrentUser!.IsHeadOffice)
        {
            _currentBranchName = "Head Office";
        }
        else
        {
            try
            {
                await using var db = DbContextFactory.Create();
                _currentBranchName = await db.Branches
                    .Where(branch => branch.BranchId == Session.CurrentUser.BranchId)
                    .Select(branch => branch.BranchName)
                    .SingleOrDefaultAsync() ?? "Unknown branch";
            }
            catch
            {
                _currentBranchName = "Unknown branch";
            }
        }

        // ── branchLabel kept for compatibility (not shown visually, but field intact) ──
        branchLabel.Text = _currentBranchName;

        // Update branch chip in top bar
        branchChipLabel.Text = _currentBranchName;
        branchChip.Width = Math.Max(80, TextRenderer.MeasureText(_currentBranchName, branchChipLabel.Font).Width + AppTheme.SpacingLG * 2);
        branchChip.Invalidate();

        // ── ORIGINAL: open Dashboard on startup ───────────────────────────
        var dashboardButton = moduleButtons.GetValueOrDefault(Module.Dashboard);
        if (dashboardButton is not null)
            ShowModule(Module.Dashboard, dashboardButton);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ORIGINAL helpers — unchanged
    // ─────────────────────────────────────────────────────────────────────────

    private static string GetRoleName(Role role) => role switch
    {
        Role.Administrator      => "Administrator",
        Role.FleetManager       => "Fleet Manager",
        Role.Dispatcher         => "Dispatcher",
        Role.MaintenanceOfficer => "Maintenance Officer",
        Role.FuelFinanceClerk   => "Fuel/Finance Clerk",
        _                       => role.ToString()
    };

    private static string GetModuleName(Module module) => module switch
    {
        Module.Users       => "Users",
        Module.Branches    => "Branches",
        Module.Vehicles    => "Vehicles",
        Module.Drivers     => "Drivers",
        Module.Assignments => "Assignments",
        Module.Shipments   => "Shipments",
        Module.Trips       => "Trips",
        Module.Dispatch    => "Dispatch",
        Module.Maintenance => "Maintenance",
        Module.FuelMonitor => "Fuel Monitor",
        Module.Reports     => "Reports",
        _                  => "Dashboard"
    };

    // ── New helpers ───────────────────────────────────────────────────────────

    private static string GetModuleIcon(Module module) => module switch
    {
        Module.Dashboard   => Icons.Dashboard,
        Module.Users       => Icons.Users,
        Module.Branches    => Icons.Branches,
        Module.Vehicles    => Icons.Vehicles,
        Module.Drivers     => Icons.Drivers,
        Module.Assignments => Icons.Assignments,
        Module.Shipments   => Icons.Shipments,
        Module.Trips       => Icons.Trips,
        Module.Dispatch    => Icons.Dispatch,
        Module.Maintenance => Icons.Maintenance,
        Module.FuelMonitor => Icons.Fuel,
        Module.Reports     => Icons.Reports,
        _                  => Icons.Dashboard
    };

    private static string GetInitials(string fullName)
    {
        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2
            ? $"{parts[0][0]}{parts[^1][0]}".ToUpperInvariant()
            : (fullName.Length >= 2 ? fullName[..2].ToUpperInvariant() : fullName.ToUpperInvariant());
    }

    private static GraphicsPath RoundedRect(Rectangle rect, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
