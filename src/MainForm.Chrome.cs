// 主窗体（部分类）：VS Code 风格自定义标题栏、工具栏与无边框窗口处理。
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HalconMatchingApp
{
    public partial class MainForm
    {
        private const int WmNcHitTest = 0x0084;
        private const int WmNcLButtonDown = 0x00A1;
        private const int WmGetMinMaxInfo = 0x0024;
        private const int HtCaption = 0x0002;
        private const int ResizeBorder = 5;

        private Panel titleBar;
        private Panel toolBar;
        private Panel titleIcon;
        private Panel titleCenter;
        private Panel tabIndicator;
        private Label lblTitleText;
        private Label lblModelSwitch;
        private Button btnRenameModel;
        private Button btnMinimize;
        private Button btnMaximize;
        private Button btnClose;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MinMaxInfo
        {
            public NativePoint Reserved;
            public NativePoint MaxSize;
            public NativePoint MaxPosition;
            public NativePoint MinTrackSize;
            public NativePoint MaxTrackSize;
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        // 构建 VS Code 风格标题栏：应用图标与名称、居中型号选择、设置与窗口按钮
        private Panel BuildTitleBar()
        {
            titleBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 38,
                BackColor = Color.FromArgb(45, 45, 48)
            };
            titleBar.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(ThemeManager.Current.BorderSubtle))
                {
                    e.Graphics.DrawLine(pen, 0, titleBar.Height - 1, titleBar.Width, titleBar.Height - 1);
                }
            };

            Font iconFont = new Font("Segoe UI", 8F, FontStyle.Bold);
            titleIcon = new Panel
            {
                Location = new Point(13, 10),
                Size = new Size(18, 18),
                BackColor = Color.FromArgb(77, 139, 245)
            };
            titleIcon.Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = new GraphicsPath())
                {
                    Rectangle r = new Rectangle(0, 0, titleIcon.Width - 1, titleIcon.Height - 1);
                    int d = 8;
                    path.AddArc(r.X, r.Y, d, d, 180, 90);
                    path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                    path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                    path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                    path.CloseFigure();
                    using (SolidBrush brush = new SolidBrush(titleIcon.BackColor))
                    {
                        e.Graphics.FillPath(brush, path);
                    }
                }
                TextRenderer.DrawText(e.Graphics, "H", iconFont,
                    new Rectangle(0, 0, titleIcon.Width, titleIcon.Height), Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };

            lblTitleText = new Label
            {
                AutoSize = false,
                Location = new Point(38, 0),
                Size = new Size(320, titleBar.Height),
                Text = "HALCON 模板匹配",
                Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(229, 231, 235),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent
            };

            titleCenter = new Panel
            {
                Size = new Size(340, titleBar.Height),
                Location = new Point(0, 0),
                BackColor = Color.Transparent
            };
            lblModelSwitch = new Label
            {
                AutoSize = false,
                Location = new Point(0, 0),
                Size = new Size(40, titleBar.Height),
                Text = "型号",
                ForeColor = Color.FromArgb(156, 163, 175),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.Transparent
            };
            cmbCreateModel = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(46, 8),
                Size = new Size(238, 22)
            };
            btnRenameModel = new Button
            {
                Text = "改名",
                Location = new Point(288, 8),
                Size = new Size(52, 23),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(243, 247, 253),
                ForeColor = Color.FromArgb(75, 85, 99),
                Cursor = Cursors.Hand,
                TabStop = false,
                Tag = "chrome"
            };
            btnRenameModel.FlatAppearance.BorderSize = 1;
            btnRenameModel.FlatAppearance.BorderColor = Color.FromArgb(229, 231, 235);
            btnRenameModel.Click += delegate { RenameCurrentModel(); };
            cmbCreateModel.SelectedIndexChanged += delegate
            {
                if (syncingModelCombo) return;
                string modelId = GetModelIdFromComboItem(cmbCreateModel.SelectedItem as string);
                if (!string.IsNullOrEmpty(modelId)) SelectModelProfile(modelId, true, true);
            };
            titleCenter.Controls.Add(lblModelSwitch);
            titleCenter.Controls.Add(cmbCreateModel);
            titleCenter.Controls.Add(btnRenameModel);

            btnSettings = CreateChromeButton("⚙", 40);
            btnSettings.Font = new Font("Segoe UI Symbol", 11F);
            btnSettings.Click += delegate { OpenSettingsDialog(); };

            btnMinimize = CreateChromeButton("─", 46);
            btnMinimize.Font = new Font("Segoe UI Symbol", 9F);
            btnMinimize.Click += delegate { WindowState = FormWindowState.Minimized; };

            btnMaximize = CreateChromeButton("□", 46);
            btnMaximize.Font = new Font("Segoe UI Symbol", 9F);
            btnMaximize.Click += delegate { ToggleMaximize(); };

            btnClose = CreateChromeButton("✕", 46);
            btnClose.Font = new Font("Segoe UI Symbol", 9F);
            btnClose.Click += delegate { Close(); };
            btnClose.MouseEnter += delegate { btnClose.ForeColor = Color.White; };
            btnClose.MouseLeave += delegate { btnClose.ForeColor = ThemeManager.Current.TextSecondary; };

            titleBar.Controls.Add(titleIcon);
            titleBar.Controls.Add(lblTitleText);
            titleBar.Controls.Add(titleCenter);
            titleBar.Controls.Add(btnSettings);
            titleBar.Controls.Add(btnMinimize);
            titleBar.Controls.Add(btnMaximize);
            titleBar.Controls.Add(btnClose);

            EnableTitleBarDrag(titleBar);
            EnableTitleBarDrag(titleIcon);
            EnableTitleBarDrag(lblTitleText);
            EnableTitleBarDrag(titleCenter);
            EnableTitleBarDrag(lblModelSwitch);

            titleBar.Resize += delegate { LayoutTitleBar(); };
            Resize += delegate { UpdateMaximizeGlyph(); };
            return titleBar;
        }

        // 创建标题栏上的扁平图标按钮
        private Button CreateChromeButton(string glyph, int width)
        {
            Button btn = new Button
            {
                Text = glyph,
                Location = new Point(0, 0),
                Size = new Size(width, titleBar.Height),
                FlatStyle = FlatStyle.Flat,
                BackColor = titleBar.BackColor,
                ForeColor = Color.FromArgb(156, 163, 175),
                Font = new Font("Segoe UI Symbol", 10F),
                Cursor = Cursors.Hand,
                TabStop = false,
                Tag = "chrome"
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(63, 63, 70);
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(63, 63, 70);
            return btn;
        }

        // 让标题栏及其文字区域支持拖动窗口与双击最大化
        private void EnableTitleBarDrag(Control ctrl)
        {
            ctrl.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                if (e.Clicks >= 2)
                {
                    ToggleMaximize();
                    return;
                }
                ReleaseCapture();
                SendMessage(Handle, WmNcLButtonDown, (IntPtr)HtCaption, IntPtr.Zero);
            };
        }

        // 重新排列标题栏控件：窗口按钮靠右，型号选择居中
        private void LayoutTitleBar()
        {
            if (titleBar == null || btnClose == null) return;
            int h = titleBar.Height;
            int right = titleBar.ClientSize.Width - 2;
            btnClose.Height = h;
            btnClose.Left = right - btnClose.Width;
            right -= btnClose.Width;
            btnMaximize.Height = h;
            btnMaximize.Left = right - btnMaximize.Width;
            right -= btnMaximize.Width;
            btnMinimize.Height = h;
            btnMinimize.Left = right - btnMinimize.Width;
            right -= btnMinimize.Width;
            btnSettings.Height = h;
            btnSettings.Left = right - btnSettings.Width - 4;
            right -= btnSettings.Width + 4;

            if (titleCenter == null) return;
            int leftEnd = lblTitleText.Right + 16;
            int width = titleCenter.Width;
            int cx = (titleBar.ClientSize.Width - width) / 2;
            if (cx < leftEnd) cx = leftEnd;
            int maxLeft = right - 12 - width;
            if (cx > maxLeft) cx = Math.Max(leftEnd, maxLeft);
            titleCenter.Location = new Point(cx, 0);
        }

        // 构建 VS Code 风格工具栏：页面标签与当前页指示条
        private Panel BuildToolBar()
        {
            toolBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.FromArgb(37, 37, 38)
            };
            toolBar.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(ThemeManager.Current.BorderSubtle))
                {
                    e.Graphics.DrawLine(pen, 0, toolBar.Height - 1, toolBar.Width, toolBar.Height - 1);
                }
            };

            btnNavTest = CreateTabButton("测试", 8, 76);
            btnNavCreate = CreateTabButton("创建模板", 88, 100);
            btnNavTest.Click += delegate { ShowPage(0); };
            btnNavCreate.Click += delegate { ShowPage(1); };
            toolBar.Controls.Add(btnNavTest);
            toolBar.Controls.Add(btnNavCreate);

            tabIndicator = new Panel
            {
                Size = new Size(76, 2),
                Location = new Point(8, toolBar.Height - 2),
                BackColor = Color.FromArgb(77, 139, 245)
            };
            toolBar.Controls.Add(tabIndicator);
            tabIndicator.BringToFront();
            return toolBar;
        }

        // 创建工具栏上的页面标签按钮
        private Button CreateTabButton(string text, int left, int width)
        {
            Button btn = new Button
            {
                Text = text,
                Location = new Point(left, 0),
                Size = new Size(width, 42),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(37, 37, 38),
                ForeColor = Color.FromArgb(156, 163, 175),
                Font = new Font(Font, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(16, 0, 0, 0),
                Cursor = Cursors.Hand,
                TabStop = false,
                Tag = "chrome"
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(45, 45, 48);
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(45, 45, 48);
            return btn;
        }

        // 按当前主题刷新标题栏、工具栏、标签与窗口按钮的配色
        private void ApplyChromeTheme()
        {
            if (titleBar == null || toolBar == null) return;
            ThemePalette theme = ThemeManager.Current;

            titleBar.BackColor = theme.SurfaceAlt;
            titleCenter.BackColor = theme.SurfaceAlt;
            lblTitleText.ForeColor = theme.TextPrimary;
            lblModelSwitch.ForeColor = theme.TextSecondary;
            titleIcon.BackColor = theme.Accent;
            titleIcon.Invalidate();

            Button[] windowButtons = new Button[] { btnSettings, btnMinimize, btnMaximize, btnClose };
            for (int i = 0; i < windowButtons.Length; i++)
            {
                Button btn = windowButtons[i];
                if (btn == null) continue;
                btn.BackColor = theme.SurfaceAlt;
                btn.ForeColor = theme.TextSecondary;
                btn.FlatAppearance.BorderSize = 0;
                btn.FlatAppearance.MouseOverBackColor = theme.Surface;
                btn.FlatAppearance.MouseDownBackColor = theme.Surface;
            }
            btnClose.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 17, 35);
            btnClose.FlatAppearance.MouseDownBackColor = Color.FromArgb(196, 12, 28);

            toolBar.BackColor = theme.Surface;
            bool testActive = currentPage == 0;
            btnNavTest.BackColor = testActive ? theme.WindowBackground : theme.Surface;
            btnNavCreate.BackColor = testActive ? theme.Surface : theme.WindowBackground;
            btnNavTest.ForeColor = testActive ? theme.TextPrimary : theme.TextSecondary;
            btnNavCreate.ForeColor = testActive ? theme.TextSecondary : theme.TextPrimary;
            btnNavTest.FlatAppearance.MouseOverBackColor = testActive ? theme.WindowBackground : theme.SurfaceAlt;
            btnNavCreate.FlatAppearance.MouseOverBackColor = testActive ? theme.SurfaceAlt : theme.WindowBackground;
            btnNavTest.FlatAppearance.MouseDownBackColor = btnNavTest.FlatAppearance.MouseOverBackColor;
            btnNavCreate.FlatAppearance.MouseDownBackColor = btnNavCreate.FlatAppearance.MouseOverBackColor;

            tabIndicator.BackColor = theme.Accent;
            Button activeTab = testActive ? btnNavTest : btnNavCreate;
            tabIndicator.Location = new Point(activeTab.Left, toolBar.Height - 2);
            tabIndicator.Width = activeTab.Width;
            tabIndicator.BringToFront();

            if (cmbCreateModel != null)
            {
                cmbCreateModel.BackColor = theme.InputBackground;
                cmbCreateModel.ForeColor = theme.TextPrimary;
            }
            if (btnRenameModel != null)
            {
                btnRenameModel.BackColor = theme.Surface;
                btnRenameModel.ForeColor = theme.TextSecondary;
                btnRenameModel.FlatAppearance.BorderColor = theme.Border;
                btnRenameModel.FlatAppearance.MouseOverBackColor = theme.SurfaceAlt;
                btnRenameModel.FlatAppearance.MouseDownBackColor = theme.SurfaceAlt;
            }
        }

        // 在最大化与还原之间切换窗口状态
        private void ToggleMaximize()
        {
            if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
            else WindowState = FormWindowState.Maximized;
            UpdateMaximizeGlyph();
        }

        // 同步最大化/还原按钮的图标
        private void UpdateMaximizeGlyph()
        {
            if (btnMaximize == null) return;
            btnMaximize.Text = WindowState == FormWindowState.Maximized ? "❐" : "□";
        }

        // 处理无边框窗口的缩放命中测试与最大化边界
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmGetMinMaxInfo)
            {
                base.WndProc(ref m);
                ApplyWorkingArea(ref m);
                return;
            }
            base.WndProc(ref m);
            if (m.Msg == WmNcHitTest && FormBorderStyle == FormBorderStyle.None && WindowState == FormWindowState.Normal)
            {
                ApplyResizeHitTest(ref m);
            }
        }

        // 把最大化尺寸限制在屏幕工作区内，避免遮住任务栏
        private void ApplyWorkingArea(ref Message m)
        {
            if (m.LParam == IntPtr.Zero) return;
            MinMaxInfo info = (MinMaxInfo)Marshal.PtrToStructure(m.LParam, typeof(MinMaxInfo));
            Rectangle work = Screen.FromHandle(Handle).WorkingArea;
            info.MaxPosition.X = work.Left;
            info.MaxPosition.Y = work.Top;
            info.MaxSize.X = work.Width;
            info.MaxSize.Y = work.Height;
            Marshal.StructureToPtr(info, m.LParam, false);
        }

        // 根据鼠标位置返回窗口四边的缩放命中代码
        private void ApplyResizeHitTest(ref Message m)
        {
            long value = m.LParam.ToInt64();
            Point screenPoint = new Point((short)(value & 0xFFFF), (short)((value >> 16) & 0xFFFF));
            Point p = PointToClient(screenPoint);
            bool left = p.X <= ResizeBorder;
            bool right = p.X >= ClientSize.Width - ResizeBorder;
            bool top = p.Y <= ResizeBorder;
            bool bottom = p.Y >= ClientSize.Height - ResizeBorder;
            int hit = 0;
            if (top && left) hit = 13;
            else if (top && right) hit = 14;
            else if (bottom && left) hit = 16;
            else if (bottom && right) hit = 17;
            else if (left) hit = 10;
            else if (right) hit = 11;
            else if (top) hit = 12;
            else if (bottom) hit = 15;
            if (hit != 0) m.Result = (IntPtr)hit;
        }
    }
}
