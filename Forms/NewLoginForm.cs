using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Forms
{
    public sealed class NewLoginForm : Form
    {
        private readonly LeftHeroPanel _leftPanel;
        private readonly RightLoginPanel _rightPanel;

        public NewLoginForm()
        {
            InitializeComponent();
            _leftPanel = new LeftHeroPanel();
            _rightPanel = new RightLoginPanel(this);

            Controls.Add(_leftPanel);
            Controls.Add(_rightPanel);

            UpdatePanelBounds();
        }

        private void InitializeComponent()
        {
            Text = "FleetLink - Sign in";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1100, 700);
            ClientSize = new Size(1200, 750);
            BackColor = Color.White;
            Font = AppTheme.BodyRegular;
            DoubleBuffered = true;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdatePanelBounds();
        }

        private void UpdatePanelBounds()
        {
            if (_leftPanel == null || _rightPanel == null) return;
            int leftWidth = (int)Math.Round(ClientSize.Width * 0.46f);
            _leftPanel.SetBounds(0, 0, leftWidth, ClientSize.Height);
            _rightPanel.SetBounds(leftWidth, 0, ClientSize.Width - leftWidth, ClientSize.Height);
        }

        public LeftHeroPanel LeftPanel => _leftPanel;
        public RightLoginPanel RightPanel => _rightPanel;
    }

    /// <summary>
    /// Left hero panel featuring navy gradient, white logo tile, headline,
    /// description, decorative route with orange nodes and truck badge,
    /// three true facts, and bottom lock security note.
    /// </summary>
    public sealed class LeftHeroPanel : Panel
    {
        private readonly LogoTile _logoTile;

        public LeftHeroPanel()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            BackColor = AppTheme.NavyDark;

            _logoTile = new LogoTile();
            Controls.Add(_logoTile);
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            UpdateLayout();
            Invalidate();
        }

        private void UpdateLayout()
        {
            if (Width <= 0 || Height <= 0) return;

            int padLeft = Math.Max(36, (int)(Width * 0.09f));
            int padTop = Math.Max(32, (int)(Height * 0.052f));

            int tileW = Math.Clamp((int)(Width * 0.42f), 180, 215);
            int tileH = (int)(tileW * 0.34f);
            _logoTile.Size = new Size(tileW, tileH);
            _logoTile.Location = new Point(padLeft, padTop);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 0 || Height <= 0) return;

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var bounds = new Rectangle(0, 0, Width, Height);
            g.SetClip(bounds);

            // 1. Navy linear gradient background
            using (var brush = new LinearGradientBrush(bounds, AppTheme.NavyDark, AppTheme.NavyMedium, 55f))
            {
                g.FillRectangle(brush, bounds);
            }

            // 2. Subtle background concentric depth arcs
            DrawBackgroundAtmosphere(g);

            // Responsive padding
            int padLeft = Math.Max(36, (int)(Width * 0.09f));
            int padRight = Math.Max(28, (int)(Width * 0.075f));
            int contentWidth = Width - padLeft - padRight;

            // 3. Eyebrow: "FLEET OPERATIONS, CONNECTED"
            float eyebrowTop = _logoTile.Bottom + Math.Max(42, Height * 0.075f);
            using (var eyebrowFont = AppTheme.GetFont(9f, FontStyle.Bold))
            using (var eyebrowBrush = new SolidBrush(AppTheme.AmberAccent))
            {
                g.DrawString("FLEET OPERATIONS, CONNECTED", eyebrowFont, eyebrowBrush, padLeft, eyebrowTop);
            }

            // 4. Headline: "Move every delivery forward with confidence."
            float headlineTop = eyebrowTop + 24;
            float headlineFontSize = Math.Clamp(Width * 0.060f, 24f, 32f);
            using (var headlineFont = AppTheme.GetFont(headlineFontSize, FontStyle.Bold))
            using (var headlineBrush = new SolidBrush(AppTheme.TextOnNavy))
            {
                var headlineRect = new RectangleF(padLeft, headlineTop, contentWidth, Height * 0.28f);
                var sf = new StringFormat
                {
                    Alignment = StringAlignment.Near,
                    LineAlignment = StringAlignment.Near,
                    FormatFlags = StringFormatFlags.FitBlackBox
                };
                g.DrawString("Move every delivery\nforward with\nconfidence.", headlineFont, headlineBrush, headlineRect, sf);

                SizeF headlineMeasured = g.MeasureString("Move every delivery\nforward with\nconfidence.", headlineFont, contentWidth);
                headlineTop += headlineMeasured.Height;
            }

            // 5. Description
            float descTop = headlineTop + 14;
            float descFontSize = Math.Clamp(Width * 0.023f, 10f, 11.5f);
            using (var descFont = AppTheme.GetFont(descFontSize, FontStyle.Regular))
            using (var descBrush = new SolidBrush(ColorTranslator.FromHtml("#C0D4E7")))
            {
                var descRect = new RectangleF(padLeft, descTop, contentWidth, Height * 0.16f);
                var sf = new StringFormat
                {
                    Alignment = StringAlignment.Near,
                    LineAlignment = StringAlignment.Near
                };
                g.DrawString("One secure workspace for vehicles, drivers, dispatch,\nmaintenance, and fuel performance across every branch.", descFont, descBrush, descRect, sf);
            }

            // 6. Bottom Lock Note
            float bottomNoteY = Height - Math.Max(34, (int)(Height * 0.055f));
            DrawBottomLockNote(g, padLeft, bottomNoteY);

            // 7. Decorative route with 3 facts
            float factsBottomY = bottomNoteY - 42;
            DrawRouteAndFacts(g, padLeft, contentWidth, factsBottomY);

            g.ResetClip();
        }

        private void DrawBackgroundAtmosphere(Graphics g)
        {
            int arcCenterX = (int)(Width * 0.58f);
            int arcCenterY = (int)(Height * 0.92f);

            using var penGlow = new Pen(Color.FromArgb(18, 20, 85, 135), 65f);
            using var penOuter = new Pen(Color.FromArgb(14, 255, 255, 255), 1.5f);
            using var penInner = new Pen(Color.FromArgb(10, 255, 255, 255), 1.2f);

            g.DrawEllipse(penGlow, arcCenterX - 340, arcCenterY - 340, 680, 680);
            g.DrawEllipse(penOuter, arcCenterX - 240, arcCenterY - 240, 480, 480);
            g.DrawEllipse(penInner, arcCenterX - 150, arcCenterY - 150, 300, 300);
        }

        private void DrawRouteAndFacts(Graphics g, int left, int width, float bottomY)
        {
            float colWidth = width / 3f;

            float x1 = left + 28;
            float x2 = left + colWidth + 28;
            float x3 = left + (colWidth * 2f) + 38;
            float xEnd = left + width - 10;

            float routeY = bottomY - 60;

            using (var routePen = new Pen(Color.FromArgb(130, 184, 208, 229), 2f))
            {
                routePen.DashStyle = DashStyle.Dash;
                routePen.DashPattern = new float[] { 3.5f, 3.5f };

                PointF[] curvePoints = new[]
                {
                    new PointF(left - 15, routeY + 4),
                    new PointF(x1, routeY),
                    new PointF(x2, routeY - 5),
                    new PointF(x3, routeY - 12),
                    new PointF(xEnd + 20, routeY - 16)
                };
                g.DrawCurve(routePen, curvePoints, 0.32f);
            }

            DrawRouteNode(g, x1, routeY);
            DrawRouteNode(g, x2, routeY - 5);

            int badgeSize = 38;
            var badgeRect = new RectangleF(x3 - (badgeSize / 2f), routeY - 12 - (badgeSize / 2f), badgeSize, badgeSize);
            using (var badgePath = CreateRoundedRectangle(Rectangle.Round(badgeRect), 9))
            using (var badgeBrush = new SolidBrush(AppTheme.AmberAccent))
            {
                g.FillPath(badgeBrush, badgePath);
            }

            DrawDeliveryTruck(g, badgeRect, AppTheme.NavyDark);
            DrawRouteNode(g, xEnd, routeY - 15);

            float factsY = routeY + 22;
            DrawSingleFact(g, "128", "Connected vehicles", left, colWidth, factsY);
            DrawSingleFact(g, "6", "Active branches", left + colWidth, colWidth, factsY);
            DrawSingleFact(g, "99.9%", "System uptime", left + (colWidth * 2f), colWidth, factsY);
        }

        private static void DrawRouteNode(Graphics g, float cx, float cy)
        {
            float outerR = 6.5f;
            float innerR = 3.2f;

            using var outerPen = new Pen(AppTheme.AmberAccent, 2.5f);
            g.DrawEllipse(outerPen, cx - outerR, cy - outerR, outerR * 2, outerR * 2);

            using var innerBrush = new SolidBrush(AppTheme.NavyDark);
            g.FillEllipse(innerBrush, cx - innerR, cy - innerR, innerR * 2, innerR * 2);
        }

        private static void DrawDeliveryTruck(Graphics g, RectangleF bounds, Color color)
        {
            float w = bounds.Width * 0.58f;
            float h = bounds.Height * 0.42f;
            float ox = bounds.X + (bounds.Width - w) / 2f - 1;
            float oy = bounds.Y + (bounds.Height - h) / 2f;

            using var pen = new Pen(color, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            using var fillBrush = new SolidBrush(color);

            float boxW = w * 0.60f;
            float boxH = h * 0.72f;
            using var boxPath = CreateRoundedRectangle(new Rectangle((int)ox, (int)oy, (int)boxW, (int)boxH), 2);
            g.DrawPath(pen, boxPath);

            float cabX = ox + boxW;
            float cabRoofY = oy + (boxH * 0.28f);
            float hoodY = oy + (boxH * 0.62f);
            float cabFrontX = ox + w;
            float cabBaseY = oy + boxH;

            PointF[] cab = new[]
            {
                new PointF(cabX, cabRoofY),
                new PointF(cabX + (w * 0.18f), cabRoofY),
                new PointF(cabFrontX, hoodY),
                new PointF(cabFrontX, cabBaseY),
                new PointF(cabX, cabBaseY)
            };
            g.DrawLines(pen, cab);

            float wheelD = h * 0.26f;
            float wheelY = oy + boxH - (wheelD * 0.35f);
            float wheel1X = ox + (boxW * 0.25f);
            float wheel2X = cabX + (w * 0.18f);

            g.FillEllipse(fillBrush, wheel1X, wheelY, wheelD, wheelD);
            g.FillEllipse(fillBrush, wheel2X, wheelY, wheelD, wheelD);
        }

        private static void DrawSingleFact(Graphics g, string stat, string label, float colX, float colW, float topY)
        {
            using var statFont = AppTheme.GetFont(21f, FontStyle.Bold);
            using var statBrush = new SolidBrush(AppTheme.TextOnNavy);
            var statRect = new RectangleF(colX, topY, colW, 32);
            var sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Near };
            g.DrawString(stat, statFont, statBrush, statRect, sf);

            using var labelFont = AppTheme.GetFont(9f, FontStyle.Regular);
            using var labelBrush = new SolidBrush(ColorTranslator.FromHtml("#B8D0E5"));
            var labelRect = new RectangleF(colX, topY + 32, colW, 36);
            g.DrawString(label, labelFont, labelBrush, labelRect, sf);
        }

        private static void DrawBottomLockNote(Graphics g, int left, float y)
        {
            using var lockFont = AppTheme.GetIconFont(10.5f);
            using var textFont = AppTheme.GetFont(9f, FontStyle.Regular);
            using var noteBrush = new SolidBrush(ColorTranslator.FromHtml("#8EA7C0"));

            g.DrawString(Icons.Lock, lockFont, noteBrush, left, y - 2);
            g.DrawString("Role-based access protected", textFont, noteBrush, left + 18, y);
        }

        private static GraphicsPath CreateRoundedRectangle(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }

            int diameter = radius * 2;
            var arc = new Rectangle(rect.Location, new Size(diameter, diameter));

            path.AddArc(arc, 180, 90);
            arc.X = rect.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = rect.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = rect.Left;
            path.AddArc(arc, 90, 90);

            path.CloseFigure();
            return path;
        }
    }

    /// <summary>
    /// Right panel hosting the login form fields, validation, lockout timer,
    /// and authentication logic against AuthService.
    /// </summary>
    public sealed class RightLoginPanel : Panel
    {
        private readonly Form _parentForm;
        private readonly AuthService _authService = new();
        private readonly System.Windows.Forms.Timer _lockoutTimer = new() { Interval = 1000 };

        private readonly Panel _container;
        private readonly Label _eyebrowLabel;
        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;
        private readonly Label _emailLabel;
        private readonly RoundedTextBox _emailBox;
        private readonly Label _passwordLabel;
        private readonly RoundedTextBox _passwordBox;
        private readonly Label _errorLabel;
        private readonly CheckBox _rememberCheckBox;
        private readonly LinkLabel _forgotPasswordLink;
        private readonly RoundedButton _loginButton;

        private int _failedAttempts = 0;
        private int _lockoutSecondsRemaining = 0;

        public RightLoginPanel(Form parentForm)
        {
            _parentForm = parentForm;

            SetStyle(ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint, true);

            BackColor = Color.White;

            _container = new Panel { BackColor = Color.Transparent };

            _eyebrowLabel = new Label
            {
                Text = "WELCOME BACK",
                ForeColor = AppTheme.AmberAccent,
                Font = AppTheme.GetFont(9.5f, FontStyle.Bold),
                AutoSize = true
            };

            _titleLabel = new Label
            {
                Text = "Sign in to FleetLink",
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.GetFont(23f, FontStyle.Bold),
                AutoSize = true
            };

            _subtitleLabel = new Label
            {
                Text = "Enter your credentials to access your workspace.",
                ForeColor = AppTheme.TextSecondary,
                Font = AppTheme.GetFont(10f, FontStyle.Regular),
                AutoSize = true
            };

            _emailLabel = new Label
            {
                Text = "Email",
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.GetFont(9.5f, FontStyle.Bold),
                AutoSize = true
            };

            _emailBox = new RoundedTextBox
            {
                LeadingIcon = Icons.Person,
                PlaceholderText = "name@company.com",
                AccessibleName = "Email",
                TabIndex = 0
            };

            _passwordLabel = new Label
            {
                Text = "Password",
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.GetFont(9.5f, FontStyle.Bold),
                AutoSize = true
            };

            _passwordBox = new RoundedTextBox
            {
                LeadingIcon = Icons.Lock,
                IsPassword = true,
                HasTrailingButton = true,
                AccessibleName = "Password",
                TabIndex = 1
            };

            _errorLabel = new Label
            {
                ForeColor = AppTheme.ErrorText,
                Font = AppTheme.GetFont(9f, FontStyle.Regular),
                AutoSize = false,
                Height = 22,
                Visible = false
            };

            _rememberCheckBox = new CheckBox
            {
                Text = "Remember my email",
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.GetFont(9.5f, FontStyle.Regular),
                AutoSize = true,
                Cursor = Cursors.Hand,
                TabIndex = 2
            };

            _forgotPasswordLink = new LinkLabel
            {
                Text = "Forgot password?",
                Font = AppTheme.GetFont(9.5f, FontStyle.Bold),
                LinkColor = AppTheme.NavyDark,
                ActiveLinkColor = AppTheme.AmberAccent,
                VisitedLinkColor = AppTheme.NavyDark,
                LinkBehavior = LinkBehavior.HoverUnderline,
                AutoSize = true,
                Cursor = Cursors.Hand,
                TabIndex = 3
            };

            _loginButton = new RoundedButton
            {
                Text = "Sign in securely",
                TrailingIcon = Icons.ChevronRight,
                NormalColor = AppTheme.AmberAccent,
                TextColor = AppTheme.NavyDark,
                BorderRadius = 8,
                Height = 46,
                Font = AppTheme.GetFont(10.5f, FontStyle.Bold),
                TabIndex = 4
            };

            _container.Controls.Add(_eyebrowLabel);
            _container.Controls.Add(_titleLabel);
            _container.Controls.Add(_subtitleLabel);
            _container.Controls.Add(_emailLabel);
            _container.Controls.Add(_emailBox);
            _container.Controls.Add(_passwordLabel);
            _container.Controls.Add(_passwordBox);
            _container.Controls.Add(_errorLabel);
            _container.Controls.Add(_rememberCheckBox);
            _container.Controls.Add(_forgotPasswordLink);
            _container.Controls.Add(_loginButton);

            Controls.Add(_container);

            // Wire events
            _loginButton.Click += async (s, e) => await AuthenticateAsync();
            _emailBox.EnterKeyPressed += async (s, e) => await AuthenticateAsync();
            _passwordBox.EnterKeyPressed += async (s, e) => await AuthenticateAsync();
            _forgotPasswordLink.Click += ForgotPasswordLink_Click;
            _lockoutTimer.Tick += LockoutTimer_Tick;

            _parentForm.AcceptButton = _loginButton;
            _parentForm.Shown += ParentForm_Shown;

            LoadRememberedEmail();
        }

        private void ParentForm_Shown(object? sender, EventArgs e)
        {
            if (_rememberCheckBox.Checked && !string.IsNullOrWhiteSpace(_emailBox.Text))
            {
                _passwordBox.Focus();
            }
            else
            {
                _emailBox.Focus();
            }
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            UpdateContainerLayout();
        }

        private void UpdateContainerLayout()
        {
            if (Width <= 0 || Height <= 0) return;

            int containerW = Math.Clamp((int)(Width * 0.76f), 380, 440);
            int containerH = 410;

            int containerX = (Width - containerW) / 2;
            int containerY = Math.Max(30, (Height - containerH) / 2);

            _container.SetBounds(containerX, containerY, containerW, containerH);

            int y = 0;
            _eyebrowLabel.Location = new Point(0, y);
            y += 24;

            _titleLabel.Location = new Point(0, y);
            y += 42;

            _subtitleLabel.Location = new Point(0, y);
            y += 40;

            _emailLabel.Location = new Point(0, y);
            y += 22;

            _emailBox.SetBounds(0, y, containerW, 44);
            y += 56;

            _passwordLabel.Location = new Point(0, y);
            y += 22;

            _passwordBox.SetBounds(0, y, containerW, 44);
            y += 48;

            _errorLabel.SetBounds(0, y, containerW, 20);
            y += 26;

            int linkW = TextRenderer.MeasureText(_forgotPasswordLink.Text, _forgotPasswordLink.Font).Width + 4;
            _rememberCheckBox.Location = new Point(0, y);
            _forgotPasswordLink.SetBounds(containerW - linkW, y + 2, linkW, 20);
            y += 38;

            _loginButton.SetBounds(0, y, containerW, 46);
        }

        private async Task AuthenticateAsync()
        {
            if (!_loginButton.Enabled || _lockoutSecondsRemaining > 0)
            {
                return;
            }

            var email = _emailBox.Text.Trim().ToLowerInvariant();
            var password = _passwordBox.Text;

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

                // Successful login
                _failedAttempts = 0;
                SaveRememberedEmail(email);

                _parentForm.Hide();

                if (Session.MustChangePassword)
                {
                    MessageBox.Show(
                        "Please change your password",
                        "Password Change Required",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }

                using var mainForm = new MainForm();
                mainForm.ShowDialog(_parentForm);

                if (!_parentForm.IsDisposed)
                {
                    _parentForm.Show();
                    _passwordBox.Text = string.Empty;
                    ClearError();

                    if (_rememberCheckBox.Checked && !string.IsNullOrWhiteSpace(_emailBox.Text))
                    {
                        _passwordBox.Focus();
                    }
                    else
                    {
                        _emailBox.Focus();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Login failed. Please try again.\n" + ex.Message,
                    "Login Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                if (!_parentForm.IsDisposed && _lockoutSecondsRemaining == 0)
                {
                    SetBusy(false);
                }
            }
        }

        private void RegisterFailedAttempt()
        {
            _failedAttempts++;
            if (_failedAttempts >= 5)
            {
                _lockoutSecondsRemaining = 30;
                _lockoutTimer.Start();
                UpdateLockoutState();
            }
        }

        private void LockoutTimer_Tick(object? sender, EventArgs e)
        {
            _lockoutSecondsRemaining--;
            if (_lockoutSecondsRemaining <= 0)
            {
                _lockoutTimer.Stop();
                _failedAttempts = 0;
                _lockoutSecondsRemaining = 0;

                _loginButton.Enabled = true;
                _loginButton.Text = "Sign in securely";
                _loginButton.TrailingIcon = Icons.ChevronRight;
                ClearError();
                SetBusy(false);
            }
            else
            {
                UpdateLockoutState();
            }
        }

        private void UpdateLockoutState()
        {
            _loginButton.Enabled = false;
            _loginButton.TrailingIcon = string.Empty;
            _loginButton.Text = $"Try again in {_lockoutSecondsRemaining}s";
            ShowError($"Too many failed attempts. Try again in {_lockoutSecondsRemaining} seconds.");
        }

        private void SetBusy(bool busy)
        {
            _loginButton.IsBusy = busy;
            _loginButton.Enabled = !busy && _lockoutSecondsRemaining == 0;
            _emailBox.Enabled = !busy && _lockoutSecondsRemaining == 0;
            _passwordBox.Enabled = !busy && _lockoutSecondsRemaining == 0;
            _rememberCheckBox.Enabled = !busy && _lockoutSecondsRemaining == 0;
            _forgotPasswordLink.Enabled = !busy && _lockoutSecondsRemaining == 0;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        }

        private void ShowError(string message)
        {
            _errorLabel.Text = message;
            _errorLabel.Visible = true;
        }

        private void ClearError()
        {
            _errorLabel.Text = string.Empty;
            _errorLabel.Visible = false;
        }

        private void ForgotPasswordLink_Click(object? sender, EventArgs e)
        {
            MessageBox.Show(
                "To reset your password, please contact your FleetLink system administrator or branch manager.\n\nSupport Email: support@fleetlink.local",
                "Forgot Password",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private static string GetRememberFilePath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "FleetLink", "login.json");
        }

        private void LoadRememberedEmail()
        {
            try
            {
                string path = GetRememberFilePath();
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("rememberedEmail", out var prop))
                    {
                        string? email = prop.GetString();
                        if (!string.IsNullOrWhiteSpace(email))
                        {
                            _emailBox.Text = email;
                            _rememberCheckBox.Checked = true;
                        }
                    }
                }
            }
            catch
            {
                // Graceful fallback if storage cannot be read
            }
        }

        private void SaveRememberedEmail(string email)
        {
            try
            {
                string path = GetRememberFilePath();
                string dir = Path.GetDirectoryName(path)!;

                if (_rememberCheckBox.Checked)
                {
                    Directory.CreateDirectory(dir);
                    var payload = new { rememberedEmail = email };
                    string json = JsonSerializer.Serialize(payload);
                    File.WriteAllText(path, json);
                }
                else
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
            }
            catch
            {
                // Graceful fallback if storage cannot be written
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _lockoutTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
