using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace FinalProjectFleetLink.UI
{
    /// <summary>
    /// Shared dashboard KPI stat card: white rounded card with 1px border,
    /// tinted icon badge, large metric number, and muted label.
    /// </summary>
    public class StatCard : RoundedCard
    {
        private string _title = string.Empty;
        private string _value = "-";
        private string _iconGlyph = Icons.Dashboard;
        private Color _accentColor = AppTheme.AmberAccent;

        public StatCard()
        {
            BorderRadius = AppTheme.RadiusLarge;
            CardColor = Color.White;
            BorderColor = AppTheme.BorderDefault;
            BorderWidth = 1f;
            Size = new Size(192, 96);
            Margin = new Padding(0, 0, AppTheme.SpacingMD, AppTheme.SpacingMD);
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue("")]
        public string Title
        {
            get => _title;
            set { _title = value ?? string.Empty; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue("-")]
        public string Value
        {
            get => _value;
            set { _value = value ?? "-"; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(Icons.Dashboard)]
        public string IconGlyph
        {
            get => _iconGlyph;
            set { _iconGlyph = value ?? Icons.Dashboard; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color AccentColor
        {
            get => _accentColor;
            set { _accentColor = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            if (Width <= 0 || Height <= 0) return;

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int padX = AppTheme.SpacingLG;
            int padY = AppTheme.SpacingMD;
            int badgeSize = 36;

            // Tinted icon badge on top-right
            var badgeRect = new Rectangle(Width - padX - badgeSize, padY, badgeSize, badgeSize);
            using (var badgePath = CreateRoundedRect(badgeRect, AppTheme.RadiusMedium))
            using (var badgeBrush = new SolidBrush(Color.FromArgb(26, _accentColor)))
            {
                g.FillPath(badgeBrush, badgePath);
            }

            if (!string.IsNullOrEmpty(_iconGlyph))
            {
                using var iconFont = AppTheme.GetIconFont(13f);
                using var iconBrush = new SolidBrush(_accentColor);
                var sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString(_iconGlyph, iconFont, iconBrush, badgeRect, sf);
            }

            // Big number on top-left
            int valueWidth = Math.Max(40, badgeRect.Left - padX - AppTheme.SpacingSM);
            var valueRect = new Rectangle(padX, padY, valueWidth, 36);
            using var valueFont = AppTheme.GetFont(18f, FontStyle.Bold);
            TextRenderer.DrawText(
                g,
                _value,
                valueFont,
                valueRect,
                AppTheme.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            // Small label at bottom
            var titleRect = new Rectangle(padX, Height - padY - 28, Width - padX * 2, 28);
            using var titleFont = AppTheme.GetFont(8.5f, FontStyle.Regular);
            TextRenderer.DrawText(
                g,
                _title,
                titleFont,
                titleRect,
                AppTheme.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        private static GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            var arc = new Rectangle(rect.Location, new Size(d, d));
            path.AddArc(arc, 180, 90);
            arc.X = rect.Right - d;
            path.AddArc(arc, 270, 90);
            arc.Y = rect.Bottom - d;
            path.AddArc(arc, 0, 90);
            arc.X = rect.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
