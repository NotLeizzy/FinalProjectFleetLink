using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FinalProjectFleetLink.UI
{
    public class GradientPanel : Panel
    {
        private Color _gradientTopLeft = AppTheme.NavyDark;
        private Color _gradientBottomRight = AppTheme.NavyMedium;
        private float _gradientAngle = 45f;

        public GradientPanel()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "#0B2A4A")]
        public Color GradientTopLeft
        {
            get => _gradientTopLeft;
            set { _gradientTopLeft = value; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "#14507A")]
        public Color GradientBottomRight
        {
            get => _gradientBottomRight;
            set { _gradientBottomRight = value; Invalidate(); }
        }

        [Category("Appearance")]
        [Browsable(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(45f)]
        public float GradientAngle
        {
            get => _gradientAngle;
            set { _gradientAngle = value; Invalidate(); }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Suppress default background erase for double buffering
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 0 || Height <= 0) return;

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width, Height);
            using (var brush = new LinearGradientBrush(rect, _gradientTopLeft, _gradientBottomRight, _gradientAngle))
            {
                g.FillRectangle(brush, rect);
            }

            base.OnPaint(e);
        }
    }
}
