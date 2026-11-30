using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FinalProjectFleetLink.UI
{
    /// <summary>
    /// Styled dialog helpers. Each method is a drop-in replacement for the
    /// corresponding MessageBox.Show overload and returns the same DialogResult.
    /// </summary>
    public static class Ui
    {
        // ── Public API ────────────────────────────────────────────────────────

        /// <summary>OK-only informational dialog.</summary>
        public static DialogResult Info(string? message, string title = "Information", IWin32Window? owner = null)
            => Show(owner, title, message ?? string.Empty, DialogKind.Info, DialogButtons.Ok);

        /// <summary>OK-only success dialog.</summary>
        public static DialogResult Success(string? message, string title = "Success", IWin32Window? owner = null)
            => Show(owner, title, message ?? string.Empty, DialogKind.Success, DialogButtons.Ok);

        /// <summary>OK-only warning dialog.</summary>
        public static DialogResult Warn(string? message, string title = "Warning", IWin32Window? owner = null)
            => Show(owner, title, message ?? string.Empty, DialogKind.Warning, DialogButtons.Ok);

        /// <summary>OK-only error dialog.</summary>
        public static DialogResult Error(string? message, string title = "Error", IWin32Window? owner = null)
            => Show(owner, title, message ?? string.Empty, DialogKind.Error, DialogButtons.Ok);

        /// <summary>Yes/No confirmation dialog — returns DialogResult.Yes or No.</summary>
        public static DialogResult Confirm(string? message, string title = "Confirm", IWin32Window? owner = null)
            => Show(owner, title, message ?? string.Empty, DialogKind.Warning, DialogButtons.YesNo);

        // ── Internals ─────────────────────────────────────────────────────────

        private enum DialogKind  { Info, Success, Warning, Error }
        private enum DialogButtons { Ok, YesNo }

        private const int DlgWidth  = 420;
        private const int DlgRadius = 12;

        private static DialogResult Show(
            IWin32Window? owner,
            string title,
            string message,
            DialogKind kind,
            DialogButtons buttons)
        {
            using var dlg = new ThemedDialog(title, message, kind, buttons);
            return dlg.RunDialog(owner);
        }

        // ── ThemedDialog (inner form) ─────────────────────────────────────────

        private sealed class ThemedDialog : Form
        {
            private readonly DialogKind _kind;
            private readonly DialogButtons _buttons;
            private DialogResult _choice = DialogResult.Cancel;

            internal ThemedDialog(string title, string message, DialogKind kind, DialogButtons buttons)
            {
                _kind    = kind;
                _buttons = buttons;

                FormBorderStyle = FormBorderStyle.None;
                StartPosition   = FormStartPosition.CenterParent;
                BackColor       = Color.White;
                Width           = DlgWidth;
                AutoSize        = false;
                DoubleBuffered  = true;
                ShowInTaskbar   = false;
                KeyPreview      = true;
                Padding         = new Padding(0);

                Build(title, message);

                // Esc = Cancel/No; Enter = OK/Yes handled via AcceptButton
                KeyDown += (_, e) =>
                {
                    if (e.KeyCode == Keys.Escape) { _choice = DialogResult.Cancel; Close(); }
                };

                // Rounded shadow border via region
                Region = RoundedRegion(Width, Height, DlgRadius);
            }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                // Reapply region after layout stabilises
                Region = RoundedRegion(Width, Height, DlgRadius);
            }

            internal DialogResult RunDialog(IWin32Window? owner)
            {
                if (owner is not null)
                    base.ShowDialog(owner);
                else
                    base.ShowDialog();
                return _choice;
            }

            // ── Layout ────────────────────────────────────────────────────────

            private void Build(string title, string message)
            {
                // Accent strip at top
                var strip = new Panel
                {
                    Dock      = DockStyle.Top,
                    Height    = 4,
                    BackColor = KindAccentColor(_kind)
                };

                // Icon + title row
                var titlePanel = new Panel
                {
                    Dock    = DockStyle.Top,
                    Height  = 56,
                    Padding = new Padding(AppTheme.SpacingXL, 0, AppTheme.SpacingXL, 0),
                    BackColor = Color.White
                };
                var iconLabel = new Label
                {
                    Text      = KindIcon(_kind),
                    Font      = AppTheme.GetIconFont(14f),
                    ForeColor = KindAccentColor(_kind),
                    AutoSize  = true,
                    BackColor = Color.Transparent
                };
                var titleLabel = new Label
                {
                    Text      = title,
                    Font      = AppTheme.SectionFont,
                    ForeColor = AppTheme.TextPrimary,
                    AutoSize  = true,
                    BackColor = Color.Transparent
                };
                titlePanel.Controls.Add(iconLabel);
                titlePanel.Controls.Add(titleLabel);
                titlePanel.Paint += (_, _) => { };  // needed to trigger layout
                titlePanel.Resize += (_, _) =>
                {
                    iconLabel.Left = AppTheme.SpacingXL;
                    iconLabel.Top  = (titlePanel.Height - iconLabel.Height) / 2;
                    titleLabel.Left = iconLabel.Right + AppTheme.SpacingSM;
                    titleLabel.Top  = (titlePanel.Height - titleLabel.Height) / 2;
                };

                // Separator
                var sep = new Panel
                {
                    Dock      = DockStyle.Top,
                    Height    = 1,
                    BackColor = AppTheme.BorderDefault
                };

                // Message area
                var msgLabel = new Label
                {
                    Text      = message,
                    Font      = AppTheme.BodyFont,
                    ForeColor = AppTheme.TextSecondary,
                    AutoSize  = false,
                    Dock      = DockStyle.Top,
                    Padding   = new Padding(AppTheme.SpacingXL, AppTheme.SpacingLG, AppTheme.SpacingXL, AppTheme.SpacingLG),
                    MinimumSize = new Size(DlgWidth, 0),
                    MaximumSize = new Size(DlgWidth, 300),
                    BackColor = Color.White
                };
                // Measure height
                using (var g = msgLabel.CreateGraphics())
                {
                    var sz = g.MeasureString(message, msgLabel.Font, DlgWidth - AppTheme.SpacingXL * 2);
                    msgLabel.Height = (int)sz.Height + AppTheme.SpacingLG * 2 + 4;
                }

                // Button row
                var btnPanel = new Panel
                {
                    Dock      = DockStyle.Top,
                    Height    = 56,
                    BackColor = AppTheme.SurfaceBackground,
                    Padding   = new Padding(AppTheme.SpacingXL, AppTheme.SpacingMD, AppTheme.SpacingXL, AppTheme.SpacingMD)
                };

                if (_buttons == DialogButtons.YesNo)
                {
                    var noBtn = MakeButton("No",  primary: false);
                    var yesBtn = MakeButton("Yes", primary: true);
                    noBtn.Click  += (_, _) => { _choice = DialogResult.No;  Close(); };
                    yesBtn.Click += (_, _) => { _choice = DialogResult.Yes; Close(); };
                    AcceptButton = yesBtn;
                    btnPanel.Controls.Add(noBtn);
                    btnPanel.Controls.Add(yesBtn);
                    btnPanel.Resize += (_, _) =>
                    {
                        yesBtn.Left = btnPanel.Width - AppTheme.SpacingXL - yesBtn.Width;
                        yesBtn.Top  = (btnPanel.Height - yesBtn.Height) / 2;
                        noBtn.Left  = yesBtn.Left - AppTheme.SpacingSM - noBtn.Width;
                        noBtn.Top   = yesBtn.Top;
                    };
                }
                else
                {
                    var okBtn = MakeButton("OK", primary: true);
                    okBtn.Click += (_, _) => { _choice = DialogResult.OK; Close(); };
                    AcceptButton = okBtn;
                    btnPanel.Controls.Add(okBtn);
                    btnPanel.Resize += (_, _) =>
                    {
                        okBtn.Left = btnPanel.Width - AppTheme.SpacingXL - okBtn.Width;
                        okBtn.Top  = (btnPanel.Height - okBtn.Height) / 2;
                    };
                }

                // Compose (bottom-up because Dock=Top stacks)
                Controls.Add(btnPanel);
                Controls.Add(msgLabel);
                Controls.Add(sep);
                Controls.Add(titlePanel);
                Controls.Add(strip);

                // Fix total height
                Height = strip.Height + titlePanel.Height + sep.Height + msgLabel.Height + btnPanel.Height;
            }

            private static Button MakeButton(string text, bool primary)
            {
                var btn = new Button
                {
                    Text      = text,
                    Width     = 90,
                    Height    = 34,
                    FlatStyle = FlatStyle.Flat,
                    Font      = AppTheme.BodyBoldFont,
                    Cursor    = Cursors.Hand
                };

                if (primary)
                {
                    btn.BackColor = AppTheme.AmberAccent;
                    btn.ForeColor = AppTheme.TextPrimary;
                    btn.FlatAppearance.BorderSize = 0;
                    btn.FlatAppearance.MouseOverBackColor   = AppTheme.AmberHover;
                    btn.FlatAppearance.MouseDownBackColor   = AppTheme.AmberPressed;
                }
                else
                {
                    btn.BackColor = Color.White;
                    btn.ForeColor = AppTheme.TextPrimary;
                    btn.FlatAppearance.BorderSize  = 1;
                    btn.FlatAppearance.BorderColor = AppTheme.BorderDefault;
                    btn.FlatAppearance.MouseOverBackColor   = AppTheme.SurfaceBackground;
                    btn.FlatAppearance.MouseDownBackColor   = AppTheme.BorderSubtle;
                }

                // Rounded paint
                btn.Paint += (s, e) =>
                {
                    if (s is not Button b) return;
                    int r = AppTheme.RadiusSmall;
                    using var path = RoundedPath(new Rectangle(0, 0, b.Width - 1, b.Height - 1), r);
                    using var bg   = new SolidBrush(b.BackColor);
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.FillPath(bg, path);
                    if (!primary)
                    {
                        using var pen = new Pen(b.FlatAppearance.BorderColor);
                        e.Graphics.DrawPath(pen, path);
                    }
                    TextRenderer.DrawText(e.Graphics, b.Text, b.Font,
                        new Rectangle(0, 0, b.Width, b.Height),
                        b.ForeColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                };
                return btn;
            }

            // ── Helpers ───────────────────────────────────────────────────────

            private static Color KindAccentColor(DialogKind kind) => kind switch
            {
                DialogKind.Success => AppTheme.SuccessText,
                DialogKind.Warning => AppTheme.WarningText,
                DialogKind.Error   => AppTheme.ErrorText,
                _                  => AppTheme.InfoText
            };

            private static string KindIcon(DialogKind kind) => kind switch
            {
                DialogKind.Success => Icons.Check,
                DialogKind.Warning => Icons.Warning,
                DialogKind.Error   => Icons.Error,
                _                  => Icons.Info
            };

            private static Region RoundedRegion(int w, int h, int r)
            {
                var path = RoundedPath(new Rectangle(0, 0, w - 1, h - 1), r);
                return new Region(path);
            }

            private static GraphicsPath RoundedPath(Rectangle rect, int radius)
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
    }
}
