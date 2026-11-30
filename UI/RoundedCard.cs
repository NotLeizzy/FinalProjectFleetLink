using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace FinalProjectFleetLink.UI
{
    public class RoundedCard : Panel
    {
        private int _borderRadius = 12;
        private Color _cardColor = Color.White;
        private Color _borderColor = Color.Transparent;
        private float _borderWidth = 1f;

        public RoundedCard()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            BackColor = Color.Transparent;
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(12)]
        public int BorderRadius
        {
            get => _borderRadius;
            set { _borderRadius = Math.Max(0, value); Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "White")]
        public Color CardColor
        {
            get => _cardColor;
            set { _cardColor = value; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "Transparent")]
        public Color BorderColor
        {
            get => _borderColor;
            set { _borderColor = value; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(1f)]
        public float BorderWidth
        {
            get => _borderWidth;
            set { _borderWidth = value; Invalidate(); }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Handled in OnPaint
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 0 || Height <= 0) return;

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = CreateRoundedRectangle(bounds, _borderRadius);

            using (var brush = new SolidBrush(_cardColor))
            {
                g.FillPath(brush, path);
            }

            if (_borderColor != Color.Transparent && _borderWidth > 0)
            {
                using var pen = new Pen(_borderColor, _borderWidth);
                g.DrawPath(pen, path);
            }

            base.OnPaint(e);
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

        /// <summary>
        /// Wraps a section header and body control (e.g. DataGridView or chart) in a styled white RoundedCard.
        /// </summary>
        public static RoundedCard CreateSection(string title, Control content)
        {
            var card = new RoundedCard
            {
                Dock = DockStyle.Fill,
                CardColor = Color.White,
                BorderColor = AppTheme.BorderDefault,
                BorderWidth = 1f,
                BorderRadius = AppTheme.RadiusLarge,
                Padding = new Padding(AppTheme.SpacingLG)
            };

            var header = new Label
            {
                Text = title,
                Dock = DockStyle.Top,
                Height = 32,
                Font = AppTheme.SectionFont,
                ForeColor = AppTheme.TextPrimary,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft
            };

            content.Dock = DockStyle.Fill;
            card.Controls.Add(content);
            card.Controls.Add(header);
            return card;
        }
    }

    /// <summary>
    /// White rounded tile helper that displays the FleetLink brand logo.
    /// Draws a white rounded card with soft subtle shadow and high-quality scaled logo.
    /// Falls back to the truck glyph if the logo asset cannot be loaded.
    /// </summary>
    public class LogoTile : Control
    {
        private static Image? _cachedLogo;
        private static bool _logoAttempted;

        private int _borderRadius = 14;
        private Color _tileColor = Color.White;
        private Color _iconColor = AppTheme.NavyDark;

        public LogoTile()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            Size = new Size(180, 56);
            BackColor = Color.Transparent;
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(14)]
        public int BorderRadius
        {
            get => _borderRadius;
            set { _borderRadius = Math.Max(0, value); Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "White")]
        public Color TileColor
        {
            get => _tileColor;
            set { _tileColor = value; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "#0B2A4A")]
        public Color IconColor
        {
            get => _iconColor;
            set { _iconColor = value; Invalidate(); }
        }

        private static Image? GetLogo()
        {
            if (_logoAttempted) return _cachedLogo;
            _logoAttempted = true;

            try
            {
                // 1. Try embedded resource
                var assembly = Assembly.GetExecutingAssembly();
                foreach (var name in assembly.GetManifestResourceNames())
                {
                    if (name.EndsWith("logo.png", StringComparison.OrdinalIgnoreCase))
                    {
                        using var stream = assembly.GetManifestResourceStream(name);
                        if (stream != null)
                        {
                            _cachedLogo = Image.FromStream(stream);
                            return _cachedLogo;
                        }
                    }
                }

                // 2. Try file system paths
                string[] searchPaths = new[]
                {
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Design", "logo.png"),
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logo.png"),
                    Path.Combine(Directory.GetCurrentDirectory(), "Design", "logo.png"),
                    "Design/logo.png"
                };

                foreach (var p in searchPaths)
                {
                    if (File.Exists(p))
                    {
                        using var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read);
                        _cachedLogo = Image.FromStream(fs);
                        return _cachedLogo;
                    }
                }
            }
            catch
            {
                // Fall back gracefully without crashing
            }

            return null;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 0 || Height <= 0) return;

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int shadowOffset = 2;
            var shadowBounds = new Rectangle(1, shadowOffset + 1, Width - 3, Height - shadowOffset - 2);
            if (shadowBounds.Width > 0 && shadowBounds.Height > 0)
            {
                using var shadowPath = CreateRoundedRectangle(shadowBounds, _borderRadius);
                using var shadowBrush = new SolidBrush(Color.FromArgb(20, 0, 0, 0));
                g.FillPath(shadowBrush, shadowPath);
            }

            var tileRect = new Rectangle(0, 0, Width - 1, Height - shadowOffset - 1);
            if (tileRect.Width <= 0 || tileRect.Height <= 0) return;

            using (var path = CreateRoundedRectangle(tileRect, _borderRadius))
            {
                using (var brush = new SolidBrush(_tileColor))
                {
                    g.FillPath(brush, path);
                }

                using (var subtleBorderPen = new Pen(Color.FromArgb(18, 0, 0, 0), 1f))
                {
                    g.DrawPath(subtleBorderPen, path);
                }
            }

            // Draw Logo or fallback to Truck glyph
            var logo = GetLogo();
            if (logo != null)
            {
                int padX = 12;
                int padY = 8;
                int availW = tileRect.Width - (padX * 2);
                int availH = tileRect.Height - (padY * 2);

                if (availW > 0 && availH > 0)
                {
                    float scale = Math.Min((float)availW / logo.Width, (float)availH / logo.Height);
                    int destW = Math.Max(1, (int)(logo.Width * scale));
                    int destH = Math.Max(1, (int)(logo.Height * scale));
                    int destX = tileRect.X + (tileRect.Width - destW) / 2;
                    int destY = tileRect.Y + (tileRect.Height - destH) / 2;

                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(logo, new Rectangle(destX, destY, destW, destH));
                }
            }
            else
            {
                using var iconFont = AppTheme.GetIconFont(tileRect.Height * 0.45f);
                using var iconBrush = new SolidBrush(_iconColor);
                var sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString(Icons.Truck, iconFont, iconBrush, tileRect, sf);
            }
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
}
