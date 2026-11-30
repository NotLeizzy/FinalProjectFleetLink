using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace FinalProjectFleetLink.UI
{
    [DefaultEvent("TextChanged")]
    public class RoundedTextBox : UserControl
    {
        private readonly TextBox _innerTextBox;
        private readonly Button _trailingButton;
        private int _borderRadius = 8;
        private Color _borderColor = AppTheme.BorderDefault;
        private Color _focusBorderColor = AppTheme.FocusBorder;
        private Color _placeholderColor = AppTheme.TextMuted;
        private string _placeholderText = "";
        private string _leadingIcon = "";
        private bool _isPassword = false;
        private bool _hasTrailingButton = false;
        private bool _isPasswordRevealed = false;
        private bool _isHovered = false;
        private bool _trailingButtonHovered = false;

        public event EventHandler? EnterKeyPressed;
        public event EventHandler? TrailingButtonClicked;

        public RoundedTextBox()
        {
            SetStyle(ControlStyles.UserPaint | 
                     ControlStyles.AllPaintingInWmPaint | 
                     ControlStyles.OptimizedDoubleBuffer | 
                     ControlStyles.ResizeRedraw | 
                     ControlStyles.SupportsTransparentBackColor, true);

            _innerTextBox = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.BodyRegular,
                Location = new Point(12, 12),
                Width = Width - 24,
                TabStop = true
            };

            BackColor = Color.White;
            ForeColor = AppTheme.TextPrimary;
            Font = AppTheme.BodyRegular;
            Size = new Size(280, 44);
            Padding = new Padding(12, 10, 12, 10);

            _trailingButton = new Button
            {
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand,
                Visible = false,
                TabStop = false,
                AccessibleName = "Toggle password visibility"
            };
            _trailingButton.FlatAppearance.BorderSize = 0;
            _trailingButton.FlatAppearance.MouseDownBackColor = Color.Transparent;
            _trailingButton.FlatAppearance.MouseOverBackColor = Color.Transparent;
            _trailingButton.Click += (s, e) =>
            {
                if (_isPassword)
                {
                    SetPasswordRevealed(!_isPasswordRevealed);
                }
                TrailingButtonClicked?.Invoke(this, EventArgs.Empty);
            };
            _trailingButton.Paint += TrailingButton_Paint;
            _trailingButton.GotFocus += (s, e) => _trailingButton.Invalidate();
            _trailingButton.LostFocus += (s, e) => _trailingButton.Invalidate();

            _innerTextBox.GotFocus += (s, e) => { Invalidate(); };
            _innerTextBox.LostFocus += (s, e) => { Invalidate(); };
            _innerTextBox.KeyDown += InnerTextBox_KeyDown;
            _innerTextBox.TextChanged += (s, e) => { OnTextChanged(e); Invalidate(); };

            Controls.Add(_innerTextBox);
            Controls.Add(_trailingButton);
            UpdateInnerLayout();
        }

        private void InnerTextBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                EnterKeyPressed?.Invoke(this, EventArgs.Empty);
            }
            OnKeyDown(e);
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
        [DefaultValue(typeof(Color), "#E2E8F0")]
        public Color BorderColor
        {
            get => _borderColor;
            set { _borderColor = value; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "#F5A623")]
        public Color FocusBorderColor
        {
            get => _focusBorderColor;
            set { _focusBorderColor = value; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue("")]
        public string PlaceholderText
        {
            get => _placeholderText;
            set { _placeholderText = value ?? ""; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "#94A3B8")]
        public Color PlaceholderColor
        {
            get => _placeholderColor;
            set { _placeholderColor = value; Invalidate(); }
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string LeadingIcon
        {
            get => _leadingIcon;
            set { _leadingIcon = value ?? ""; UpdateInnerLayout(); Invalidate(); }
        }

        [Category("Behavior")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(false)]
        public bool IsPassword
        {
            get => _isPassword;
            set
            {
                _isPassword = value;
                _innerTextBox.UseSystemPasswordChar = _isPassword && !_isPasswordRevealed;
                Invalidate();
            }
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool HasTrailingButton
        {
            get => _hasTrailingButton;
            set { _hasTrailingButton = value; UpdateInnerLayout(); Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue("")]
        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string Text
        {
            get => _innerTextBox.Text;
            set
            {
                _innerTextBox.Text = value ?? "";
                Invalidate();
            }
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public new string? AccessibleName
        {
            get => _innerTextBox.AccessibleName ?? base.AccessibleName;
            set
            {
                base.AccessibleName = value;
                _innerTextBox.AccessibleName = value;
            }
        }

        public void SelectAll()
        {
            _innerTextBox.SelectAll();
        }

        public new bool Focus()
        {
            return _innerTextBox.Focus();
        }

        public void SetPasswordRevealed(bool revealed)
        {
            _isPasswordRevealed = revealed;
            if (_isPassword)
            {
                _innerTextBox.UseSystemPasswordChar = !_isPasswordRevealed;
            }
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateInnerLayout();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (_innerTextBox != null)
            {
                _innerTextBox.Font = Font;
                UpdateInnerLayout();
            }
        }

        private Rectangle GetTrailingButtonRect()
        {
            if (!_hasTrailingButton) return Rectangle.Empty;
            int btnSize = Height - 8;
            return new Rectangle(Width - btnSize - 6, (Height - btnSize) / 2, btnSize, btnSize);
        }

        private void UpdateInnerLayout()
        {
            if (_trailingButton != null)
            {
                if (_hasTrailingButton)
                {
                    _trailingButton.Visible = true;
                    _trailingButton.TabStop = true;
                    var btnRect = GetTrailingButtonRect();
                    _trailingButton.SetBounds(btnRect.X, btnRect.Y, btnRect.Width, btnRect.Height);
                }
                else
                {
                    _trailingButton.Visible = false;
                    _trailingButton.TabStop = false;
                }
            }

            int leftPadding = 12;
            if (!string.IsNullOrEmpty(_leadingIcon))
            {
                leftPadding += 24; // room for leading icon
            }

            int rightPadding = 12;
            if (_hasTrailingButton)
            {
                rightPadding += 30; // room for eye button
            }

            int textHeight = _innerTextBox.PreferredHeight;
            int top = (Height - textHeight) / 2;

            _innerTextBox.Location = new Point(leftPadding, top);
            _innerTextBox.Width = Math.Max(10, Width - leftPadding - rightPadding);
        }

        private void TrailingButton_Paint(object? sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            string iconGlyph = _isPasswordRevealed ? Icons.EyeSlash : Icons.EyeOpen;
            Color eyeColor = _trailingButton.Focused || _trailingButtonHovered ? AppTheme.AmberAccent : AppTheme.TextSecondary;

            using var iconFont = AppTheme.GetIconFont(10.5f);
            using var eyeBrush = new SolidBrush(eyeColor);
            var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString(iconGlyph, iconFont, eyeBrush, new Rectangle(0, 0, _trailingButton.Width, _trailingButton.Height), sf);

            if (_trailingButton.Focused)
            {
                using var focusPen = new Pen(AppTheme.AmberAccent, 1f) { DashStyle = DashStyle.Dot };
                g.DrawRectangle(focusPen, 3, 3, _trailingButton.Width - 7, _trailingButton.Height - 7);
            }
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
            _trailingButtonHovered = false;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_hasTrailingButton)
            {
                bool wasHovered = _trailingButtonHovered;
                _trailingButtonHovered = GetTrailingButtonRect().Contains(e.Location);
                if (wasHovered != _trailingButtonHovered)
                {
                    Cursor = _trailingButtonHovered ? Cursors.Hand : Cursors.IBeam;
                    Invalidate();
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_hasTrailingButton && GetTrailingButtonRect().Contains(e.Location))
            {
                if (_isPassword)
                {
                    SetPasswordRevealed(!_isPasswordRevealed);
                }
                TrailingButtonClicked?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                _innerTextBox.Focus();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = CreateRoundedRectangle(bounds, _borderRadius);

            // Background
            using (var bgBrush = new SolidBrush(BackColor))
            {
                g.FillPath(bgBrush, path);
            }

            // Focus glow or border
            bool isFocused = _innerTextBox.Focused;
            Color curBorder = isFocused ? _focusBorderColor : (_isHovered ? AppTheme.BorderHover : _borderColor);
            float borderWidth = isFocused ? 1.75f : 1.0f;

            if (isFocused)
            {
                using var ringPen = new Pen(AppTheme.FocusRingColor, 3f);
                using var ringPath = CreateRoundedRectangle(new Rectangle(1, 1, Width - 3, Height - 3), _borderRadius);
                g.DrawPath(ringPen, ringPath);
            }

            using (var borderPen = new Pen(curBorder, borderWidth))
            {
                g.DrawPath(borderPen, path);
            }

            // Draw Leading Icon
            if (!string.IsNullOrEmpty(_leadingIcon))
            {
                using var iconFont = AppTheme.GetIconFont(11f);
                using var iconBrush = new SolidBrush(isFocused ? AppTheme.NavyMedium : AppTheme.TextSecondary);
                var iconRect = new Rectangle(10, 0, 22, Height);
                var sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString(_leadingIcon, iconFont, iconBrush, iconRect, sf);
            }

            // Draw Placeholder if empty
            if (string.IsNullOrEmpty(_innerTextBox.Text) && !string.IsNullOrEmpty(_placeholderText))
            {
                using var placeholderBrush = new SolidBrush(_placeholderColor);
                var sf = new StringFormat
                {
                    Alignment = StringAlignment.Near,
                    LineAlignment = StringAlignment.Center
                };
                var placeholderRect = new Rectangle(_innerTextBox.Left, 0, _innerTextBox.Width, Height);
                g.DrawString(_placeholderText, Font, placeholderBrush, placeholderRect, sf);
            }

            // Trailing eye icon is handled and rendered by _trailingButton control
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

            // Top-left
            path.AddArc(arc, 180, 90);
            // Top-right
            arc.X = rect.Right - diameter;
            path.AddArc(arc, 270, 90);
            // Bottom-right
            arc.Y = rect.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            // Bottom-left
            arc.X = rect.Left;
            path.AddArc(arc, 90, 90);

            path.CloseFigure();
            return path;
        }
    }
}
