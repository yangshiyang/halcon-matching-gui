using System;
using System.Drawing;
using System.Windows.Forms;

namespace HalconMatchingApp
{
    /// <summary>设置窗口：目前用于切换界面主题。</summary>
    internal class SettingsForm : Form
    {
        private ComboBox cmbTheme;

        /// <summary>用户在窗口中选中的主题。</summary>
        public AppTheme SelectedTheme
        {
            get { return cmbTheme.SelectedIndex == 1 ? AppTheme.Light : AppTheme.Dark; }
        }

        /// <summary>按当前主题配色构建设置窗口。</summary>
        public SettingsForm()
        {
            ThemePalette theme = ThemeManager.Current;
            Text = "设置";
            ClientSize = new Size(380, 178);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = theme.WindowBackground;
            ForeColor = theme.TextPrimary;
            Font = new Font("Microsoft YaHei UI", 9F);
            DoubleBuffered = true;

            Label lblSection = new Label
            {
                Text = "外观",
                Location = new Point(20, 16),
                AutoSize = true,
                Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold),
                ForeColor = theme.TextPrimary,
                BackColor = Color.Transparent
            };
            Label lblTheme = new Label
            {
                Text = "主题",
                Location = new Point(20, 52),
                AutoSize = true,
                ForeColor = theme.TextSecondary,
                BackColor = Color.Transparent
            };
            cmbTheme = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(20, 74),
                Size = new Size(340, 26),
                BackColor = theme.InputBackground,
                ForeColor = theme.TextPrimary
            };
            cmbTheme.DrawMode = DrawMode.OwnerDrawFixed;
            cmbTheme.ItemHeight = 22;
            cmbTheme.DrawItem += CmbTheme_DrawItem;
            cmbTheme.Items.Add("深色（默认）");
            cmbTheme.Items.Add("浅色");
            cmbTheme.SelectedIndex = ThemeManager.CurrentTheme == AppTheme.Dark ? 0 : 1;

            Button btnOk = new Button
            {
                Text = "确定",
                DialogResult = DialogResult.OK,
                Location = new Point(ClientSize.Width - 192, 132),
                Size = new Size(84, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = theme.Accent,
                ForeColor = theme.AccentText,
                Cursor = Cursors.Hand
            };
            btnOk.FlatAppearance.BorderSize = 0;
            Button btnCancel = new Button
            {
                Text = "取消",
                DialogResult = DialogResult.Cancel,
                Location = new Point(ClientSize.Width - 100, 132),
                Size = new Size(84, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = theme.SurfaceAlt,
                ForeColor = theme.TextPrimary,
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderColor = theme.Border;

            Controls.Add(lblSection);
            Controls.Add(lblTheme);
            Controls.Add(cmbTheme);
            Controls.Add(btnOk);
            Controls.Add(btnCancel);
            AcceptButton = btnOk;
            CancelButton = btnCancel;
            HandleCreated += delegate { ThemeManager.ApplyTitleBarTheme(this); };
        }

        /// <summary>自绘主题下拉项以适配深色背景。</summary>
        private void CmbTheme_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            ThemePalette theme = ThemeManager.Current;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (SolidBrush bg = new SolidBrush(selected ? theme.SelectionBackground : theme.Surface))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
            }
            Color fg = selected ? theme.SelectionText : theme.TextPrimary;
            Rectangle textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, cmbTheme.Items[e.Index].ToString(), cmbTheme.Font, textRect, fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}
