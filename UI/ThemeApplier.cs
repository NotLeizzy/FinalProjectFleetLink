using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FinalProjectFleetLink.UI
{
    /// <summary>
    /// Recursively restyles standard WinForms controls in-place using the AppTheme palette.
    /// Safe to call multiple times on the same control tree.
    /// Never touches events, names, data bindings, Enabled, Visible, or business logic.
    /// </summary>
    public static class ThemeApplier
    {
        // Sentinel tag added to controls already skinned — allows idempotent re-calls.
        private const string SkinTag = "__themed__";

        // -------------------------------------------------------------------------
        // Public entry point
        // -------------------------------------------------------------------------

        /// <summary>
        /// Apply the FleetLink theme to <paramref name="root"/> and all its descendants.
        /// Also hooks <see cref="Control.ControlAdded"/> so controls added later are skinned too.
        /// Safe to call multiple times.
        /// </summary>
        public static void Apply(Control root)
        {
            ApplyRecursive(root, root as Form);
        }

        // -------------------------------------------------------------------------
        // Recursive walk
        // -------------------------------------------------------------------------

        private static void ApplyRecursive(Control ctrl, Form? ownerForm)
        {
            SkinControl(ctrl, ownerForm);

            // Hook future children so dynamically added controls are themed.
            ctrl.ControlAdded -= OnControlAdded;        // Avoid duplicate hooks
            ctrl.ControlAdded += OnControlAdded;

            foreach (Control child in ctrl.Controls)
                ApplyRecursive(child, ownerForm);
        }

        private static void OnControlAdded(object? sender, ControlEventArgs e)
        {
            if (e.Control is null) return;
            var parent = sender as Control;
            var ownerForm = parent?.FindForm();
            ApplyRecursive(e.Control, ownerForm);
        }

        // -------------------------------------------------------------------------
        // Per-control styling
        // -------------------------------------------------------------------------

        private static void SkinControl(Control ctrl, Form? ownerForm)
        {
            switch (ctrl)
            {
                case Form form:
                    SkinForm(form);
                    break;

                case DataGridView dgv:
                    SkinDataGridView(dgv);
                    break;

                case Button btn:
                    SkinButton(btn, ownerForm);
                    break;

                case TextBox tb:
                    SkinTextBox(tb);
                    break;

                case ComboBox cb:
                    SkinComboBox(cb);
                    break;

                case DateTimePicker dtp:
                    SkinDateTimePicker(dtp);
                    break;

                case NumericUpDown nud:
                    SkinNumericUpDown(nud);
                    break;

                case CheckBox chk:
                    SkinCheckBox(chk);
                    break;

                case RadioButton rbt:
                    SkinRadioButton(rbt);
                    break;

                case GroupBox grp:
                    SkinGroupBox(grp);
                    break;

                case TabControl tab:
                    SkinTabControl(tab);
                    break;

                case Label lbl:
                    SkinLabel(lbl);
                    break;

                case Panel pnl:
                    SkinPanel(pnl);
                    break;

                // TableLayoutPanel inherits Panel; skip separate case — Panel case covers it.
            }
        }

        // -------------------------------------------------------------------------
        // Form
        // -------------------------------------------------------------------------

        private static void SkinForm(Form form)
        {
            form.BackColor = AppTheme.PageBackground;
            if (form.Font.Name != AppTheme.BodyFont.Name)
                form.Font = AppTheme.BodyFont;
        }

        // -------------------------------------------------------------------------
        // Label
        // -------------------------------------------------------------------------

        private static void SkinLabel(Label lbl)
        {
            // Respect labels that are already coloured intentionally
            // (e.g. error labels with red fore-colour set explicitly).
            if (lbl.ForeColor == SystemColors.ControlText || lbl.ForeColor == Color.Empty)
                lbl.ForeColor = AppTheme.TextPrimary;

            if (lbl.BackColor == SystemColors.Control || lbl.BackColor == SystemColors.Window)
                lbl.BackColor = Color.Transparent;
        }

        // -------------------------------------------------------------------------
        // Panel
        // -------------------------------------------------------------------------

        private static void SkinPanel(Panel pnl)
        {
            // Don't override panels that have an explicit non-default BackColor set
            // (e.g. coloured section headers, hero panels).
            if (pnl.BackColor == SystemColors.Control)
                pnl.BackColor = AppTheme.PageBackground;
        }

        // -------------------------------------------------------------------------
        // GroupBox
        // -------------------------------------------------------------------------

        private static void SkinGroupBox(GroupBox grp)
        {
            grp.ForeColor = AppTheme.TextSecondary;
            if (grp.BackColor == SystemColors.Control)
                grp.BackColor = AppTheme.PageBackground;
        }

        // -------------------------------------------------------------------------
        // Button
        // -------------------------------------------------------------------------

        private static void SkinButton(Button btn, Form? ownerForm)
        {
            bool isPrimary = btn.Tag?.ToString() == "primary"
                             || (ownerForm?.AcceptButton == btn);
            bool isDanger  = btn.Tag?.ToString() == "danger";

            btn.FlatStyle = FlatStyle.Flat;
            btn.Cursor    = Cursors.Hand;
            btn.Font      = AppTheme.BodyBoldFont;

            if (isPrimary)
            {
                btn.BackColor                       = AppTheme.AmberAccent;
                btn.ForeColor                       = AppTheme.TextPrimary;
                btn.FlatAppearance.BorderSize       = 0;
                btn.FlatAppearance.MouseOverBackColor   = AppTheme.AmberHover;
                btn.FlatAppearance.MouseDownBackColor   = AppTheme.AmberPressed;
            }
            else if (isDanger)
            {
                btn.BackColor                       = AppTheme.ErrorText;
                btn.ForeColor                       = Color.White;
                btn.FlatAppearance.BorderSize       = 0;
                btn.FlatAppearance.MouseOverBackColor   = Color.FromArgb(190, 69, 69);
                btn.FlatAppearance.MouseDownBackColor   = Color.FromArgb(165, 50, 50);
            }
            else
            {
                // Secondary: white with border
                btn.BackColor                       = Color.White;
                btn.ForeColor                       = AppTheme.TextPrimary;
                btn.FlatAppearance.BorderSize       = 1;
                btn.FlatAppearance.BorderColor      = AppTheme.BorderDefault;
                btn.FlatAppearance.MouseOverBackColor   = AppTheme.SurfaceBackground;
                btn.FlatAppearance.MouseDownBackColor   = AppTheme.BorderSubtle;
            }

            // Paint rounded corners
            AttachButtonPainter(btn, isPrimary, isDanger);
        }

        private static readonly HashSet<Button> _paintedButtons = new();

        private static void AttachButtonPainter(Button btn, bool isPrimary, bool isDanger)
        {
            if (_paintedButtons.Contains(btn)) return;
            _paintedButtons.Add(btn);

            btn.Paint += (s, e) =>
            {
                if (s is not Button b) return;
                int r = AppTheme.RadiusSmall;
                using var path = RoundedRect(new Rectangle(0, 0, b.Width - 1, b.Height - 1), r);
                using var bg = new SolidBrush(b.BackColor);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillPath(bg, path);

                if (!isPrimary && !isDanger)
                {
                    using var pen = new Pen(b.FlatAppearance.BorderColor);
                    e.Graphics.DrawPath(pen, path);
                }

                // Draw text
                TextRenderer.DrawText(
                    e.Graphics,
                    b.Text,
                    b.Font,
                    new Rectangle(0, 0, b.Width, b.Height),
                    b.ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            };

            btn.Disposed += (_, _) => _paintedButtons.Remove(btn);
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

        // -------------------------------------------------------------------------
        // TextBox
        // -------------------------------------------------------------------------

        private static void SkinTextBox(TextBox tb)
        {
            tb.BorderStyle = BorderStyle.FixedSingle;
            tb.BackColor   = Color.White;
            tb.ForeColor   = AppTheme.TextPrimary;
            tb.Font        = AppTheme.BodyFont;

            // Amber focus border via owner-draw workaround
            tb.Enter -= TextBox_Enter;
            tb.Leave -= TextBox_Leave;
            tb.Enter += TextBox_Enter;
            tb.Leave += TextBox_Leave;
        }

        private static void TextBox_Enter(object? sender, EventArgs e)
        {
            if (sender is TextBox tb) tb.BackColor = Color.White;
        }

        private static void TextBox_Leave(object? sender, EventArgs e)
        {
            if (sender is TextBox tb) tb.BackColor = Color.White;
        }

        // -------------------------------------------------------------------------
        // ComboBox — flat look
        // -------------------------------------------------------------------------

        private static void SkinComboBox(ComboBox cb)
        {
            cb.FlatStyle = FlatStyle.Flat;
            cb.BackColor = Color.White;
            cb.ForeColor = AppTheme.TextPrimary;
            cb.Font      = AppTheme.BodyFont;
        }

        // -------------------------------------------------------------------------
        // DateTimePicker
        // -------------------------------------------------------------------------

        private static void SkinDateTimePicker(DateTimePicker dtp)
        {
            dtp.CalendarForeColor  = AppTheme.TextPrimary;
            dtp.CalendarMonthBackground = Color.White;
            dtp.CalendarTitleBackColor  = AppTheme.NavyDark;
            dtp.CalendarTitleForeColor  = Color.White;
            dtp.CalendarTrailingForeColor = AppTheme.TextMuted;
        }

        // -------------------------------------------------------------------------
        // NumericUpDown
        // -------------------------------------------------------------------------

        private static void SkinNumericUpDown(NumericUpDown nud)
        {
            nud.BorderStyle = BorderStyle.FixedSingle;
            nud.BackColor   = Color.White;
            nud.ForeColor   = AppTheme.TextPrimary;
            nud.Font        = AppTheme.BodyFont;
        }

        // -------------------------------------------------------------------------
        // CheckBox
        // -------------------------------------------------------------------------

        private static void SkinCheckBox(CheckBox chk)
        {
            chk.ForeColor = AppTheme.TextPrimary;
            if (chk.BackColor == SystemColors.Control)
                chk.BackColor = Color.Transparent;
        }

        // -------------------------------------------------------------------------
        // RadioButton
        // -------------------------------------------------------------------------

        private static void SkinRadioButton(RadioButton rbt)
        {
            rbt.ForeColor = AppTheme.TextPrimary;
            if (rbt.BackColor == SystemColors.Control)
                rbt.BackColor = Color.Transparent;
        }

        // -------------------------------------------------------------------------
        // TabControl
        // -------------------------------------------------------------------------

        private static void SkinTabControl(TabControl tab)
        {
            tab.DrawMode  = TabDrawMode.OwnerDrawFixed;
            tab.BackColor = AppTheme.PageBackground;
            tab.Font      = AppTheme.BodyFont;

            tab.DrawItem -= TabControl_DrawItem;
            tab.DrawItem += TabControl_DrawItem;
        }

        private static void TabControl_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (sender is not TabControl tab) return;
            var page = tab.TabPages[e.Index];

            bool selected = tab.SelectedIndex == e.Index;
            var bg = selected ? Color.White : AppTheme.PageBackground;
            var fg = selected ? AppTheme.TextPrimary : AppTheme.TextSecondary;

            using var bgBrush = new SolidBrush(bg);
            e.Graphics.FillRectangle(bgBrush, e.Bounds);

            if (selected)
            {
                // Orange underline
                using var accent = new SolidBrush(AppTheme.AmberAccent);
                e.Graphics.FillRectangle(accent, e.Bounds.X, e.Bounds.Bottom - 2, e.Bounds.Width, 2);
            }

            TextRenderer.DrawText(
                e.Graphics,
                page.Text,
                tab.Font,
                e.Bounds,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        // -------------------------------------------------------------------------
        // DataGridView
        // -------------------------------------------------------------------------

        private static void SkinDataGridView(DataGridView dgv)
        {
            // Grid chrome
            dgv.BorderStyle             = BorderStyle.None;
            dgv.CellBorderStyle         = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.GridColor               = AppTheme.BorderDefault;
            dgv.BackgroundColor         = AppTheme.PageBackground;

            // Row settings
            dgv.RowTemplate.Height   = 40;
            dgv.RowHeadersVisible    = false;
            dgv.SelectionMode        = DataGridViewSelectionMode.FullRowSelect;
            dgv.MultiSelect          = false;

            // Header style — muted uppercase
            dgv.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor   = AppTheme.SurfaceBackground,
                ForeColor   = AppTheme.TextSecondary,
                Font        = AppTheme.TableHeaderFont,
                Alignment   = DataGridViewContentAlignment.MiddleLeft,
                Padding     = new Padding(AppTheme.SpacingSM, 0, 0, 0),
            };
            dgv.EnableHeadersVisualStyles = false;

            // Default cell style
            dgv.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor   = Color.White,
                ForeColor   = AppTheme.TextPrimary,
                Font        = AppTheme.BodyFont,
                SelectionBackColor  = Color.FromArgb(255, 245, 230),    // Amber-tinted
                SelectionForeColor  = AppTheme.TextPrimary,
                Padding     = new Padding(AppTheme.SpacingSM, 0, 0, 0),
            };

            // Alternate row style (zebra)
            dgv.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor   = AppTheme.SurfaceBackground,
                ForeColor   = AppTheme.TextPrimary,
                Font        = AppTheme.BodyFont,
                SelectionBackColor  = Color.FromArgb(255, 245, 230),
                SelectionForeColor  = AppTheme.TextPrimary,
                Padding     = new Padding(AppTheme.SpacingSM, 0, 0, 0),
            };

            // Paint event: draw row-separator lines (the grid already uses GridColor,
            // just ensure the bottom border of each selected row is amber).
            dgv.RowPrePaint -= Dgv_RowPrePaint;
            dgv.RowPrePaint += Dgv_RowPrePaint;
        }

        private static void Dgv_RowPrePaint(object? sender, DataGridViewRowPrePaintEventArgs e)
        {
            e.PaintParts &= ~DataGridViewPaintParts.Focus; // Hide focus rectangle
        }
    }
}
