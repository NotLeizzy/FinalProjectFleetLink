using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace FinalProjectFleetLink.UI
{
    public class RoundedButton : Button
    {
        private int _borderRadius = 8;
        private Color _normalColor = AppTheme.AmberAccent;
        private Color _hoverColor = AppTheme.AmberHover;
        private Color _pressedColor = AppTheme.AmberPressed;
        private Color _disabledColor = ColorTranslator.FromHtml("#CBD5E1");
        private Color _textColor = ColorTranslator.FromHtml("#0B2A4A");
        private Color _disabledTextColor = ColorTranslator.FromHtml("#94A3B8");

        private bool _isHovered = false;
        private bool _isPressed = false;
        private bool _isBusy = false;
        private string _busyText = "Signing in...";
        private string _trailingIcon = "";

        public RoundedButton()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = AppTheme.GetFont(11f, FontStyle.Bold);
            Size = new Size(160, 44);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(8)]
        public int BorderRadius
        {
            get => _borderRadius;
            set { _borderRadius = Math.Max(0, value); Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "#F5A623")]
        public Color NormalColor
        {
            get => _normalColor;
            set { _normalColor = value; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "#E0961E")]
        public Color HoverColor
        {
            get => _hoverColor;
            set { _hoverColor = value; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "#C78314")]
        public Color PressedColor
        {
            get => _pressedColor;
            set { _pressedColor = value; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "#0B2A4A")]
        public Color TextColor
        {
            get => _textColor;
            set { _textColor = value; Invalidate(); }
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string TrailingIcon
        {
            get => _trailingIcon;
            set { _trailingIcon = value ?? ""; Invalidate(); }
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsBusy
        {
            get => _isBusy;
            set
            {
                _isBusy = value;
                Cursor = _isBusy ? Cursors.WaitCursor : Cursors.Hand;
                Invalidate();
            }
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string BusyText
        {
            get => _busyText;
            set { _busyText = value ?? ""; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _isHovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _isHovered = false;
            _isPressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            base.OnMouseDown(mevent);
            if (mevent.Button == MouseButtons.Left)
            {
                _isPressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            base.OnMouseUp(mevent);
            _isPressed = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            var g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = CreateRoundedRectangle(bounds, _borderRadius);

            // Determine Fill Color
            Color fill;
            Color textCol;
            if (!Enabled)
            {
                fill = _disabledColor;
                textCol = _disabledTextColor;
            }
            else if (_isPressed)
            {
                fill = _pressedColor;
                textCol = _textColor;
            }
            else if (_isHovered)
            {
                fill = _hoverColor;
                textCol = _textColor;
            }
            else
            {
                fill = _normalColor;
                textCol = _textColor;
            }

            using (var brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
            }

            // Draw Text and Trailing Icon
            string displayText = _isBusy ? _busyText : Text;
            using var textBrush = new SolidBrush(textCol);

            if (_isBusy)
            {
                // Busy spinner icon + text
                using var iconFont = AppTheme.GetIconFont(11f);
                var sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString($"{Icons.Refresh}  {displayText}", Font, textBrush, bounds, sf);
            }
            else if (!string.IsNullOrEmpty(_trailingIcon))
            {
                // Measure text + icon to center together
                SizeF textSize = g.MeasureString(displayText, Font);
                using var iconFont = AppTheme.GetIconFont(11f);
                SizeF iconSize = g.MeasureString(_trailingIcon, iconFont);

                float totalW = textSize.Width + 8 + iconSize.Width;
                float startX = (Width - totalW) / 2f;
                float textY = (Height - textSize.Height) / 2f;
                float iconY = (Height - iconSize.Height) / 2f;

                g.DrawString(displayText, Font, textBrush, startX, textY);
                g.DrawString(_trailingIcon, iconFont, textBrush, startX + textSize.Width + 8, iconY);
            }
            else
            {
                var sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString(displayText, Font, textBrush, bounds, sf);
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
