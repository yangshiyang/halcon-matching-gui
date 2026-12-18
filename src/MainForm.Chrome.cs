// 主窗体（部分类）：VS Code 风格自定义标题栏与无边框窗口处理。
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
        private const int WmNcCalcSize = 0x0083;
        private const int WmGetMinMaxInfo = 0x0024;
        private const int WmSysCommand = 0x0112;
        private const int ScMaximize = 0xF030;
        private const int ScRestore = 0xF120;
        private const int HtCaption = 0x0002;
        private const int ResizeBorder = 5;

        private Panel titleBar;
        private Panel titleIcon;
        private Panel tabIndicator;
        private Label lblModelSwitch;
        private Button btnRenameModel;
        private Button btnMinimize;
        private Button btnMaximize;
        private Button btnClose;
        private bool isMaximized;
        private System.Windows.Forms.Timer maximizeFixTimer;
        private Rectangle preMaxBounds = Rectangle.Empty;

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

        // 构建统一的顶部标题栏：应用图标、页面标签、型号选择与窗口按钮
        private Panel BuildTitleBar()
        {
            titleBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = Color.FromArgb(37, 37, 38)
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
                Location = new Point(12, 11),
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

            btnNavTest = CreateTabButton("测试", 76);
            btnNavCreate = CreateTabButton("创建模板", 100);
            btnNavTest.Click += delegate { ShowPage(0); };
            btnNavCreate.Click += delegate { ShowPage(1); };

            tabIndicator = new Panel
            {
                Size = new Size(76, 2),
                BackColor = Color.FromArgb(77, 139, 245)
            };

            lblModelSwitch = new Label
            {
                AutoSize = false,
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
                Size = new Size(210, 22)
            };
            btnRenameModel = new Button
            {
                Text = "改名",
                Size = new Size(52, 23),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(45, 45, 48),
                ForeColor = Color.FromArgb(156, 163, 175),
                Cursor = Cursors.Hand,
                TabStop = false,
                Tag = "chrome"
            };
            btnRenameModel.FlatAppearance.BorderSize = 1;
            btnRenameModel.FlatAppearance.BorderColor = Color.FromArgb(63, 63, 70);
            btnRenameModel.Click += delegate { RenameCurrentModel(); };
            cmbCreateModel.SelectedIndexChanged += delegate
            {
                if (syncingModelCombo) return;
                string modelId = GetModelIdFromComboItem(cmbCreateModel.SelectedItem as string);
                if (!string.IsNullOrEmpty(modelId)) SelectModelProfile(modelId, true, true);
            };

            btnSettings = CreateChromeButton("⚙", 40);
            btnSettings.Font = new Font("Segoe UI Symbol", 11F);
            btnSettings.Click += delegate { OpenSettingsDialog(); };

            btnMinimize = CreateChromeButton("─", 46);
            btnMinimize.Click += delegate { WindowState = FormWindowState.Minimized; };

            btnMaximize = CreateChromeButton("□", 46);
            btnMaximize.Click += delegate { ToggleMaximize(); };

            btnClose = CreateChromeButton("✕", 46);
            btnClose.Click += delegate { Close(); };
            btnClose.MouseEnter += delegate { btnClose.ForeColor = Color.White; btnClose.Invalidate(); };
            btnClose.MouseLeave += delegate { btnClose.ForeColor = ThemeManager.Current.TextSecondary; btnClose.Invalidate(); };

            // 窗口按钮图标改为自绘，避免字体缺字或状态不同步
            AttachWindowGlyph(btnMinimize, 0);
            AttachWindowGlyph(btnMaximize, 1);
            AttachWindowGlyph(btnClose, 2);

            titleBar.Controls.Add(titleIcon);
            titleBar.Controls.Add(btnNavTest);
            titleBar.Controls.Add(btnNavCreate);
            titleBar.Controls.Add(tabIndicator);
            titleBar.Controls.Add(lblModelSwitch);
            titleBar.Controls.Add(cmbCreateModel);
            titleBar.Controls.Add(btnRenameModel);
            titleBar.Controls.Add(btnSettings);
            titleBar.Controls.Add(btnMinimize);
            titleBar.Controls.Add(btnMaximize);
            titleBar.Controls.Add(btnClose);

            EnableTitleBarDrag(titleBar);
            EnableTitleBarDrag(titleIcon);
            EnableTitleBarDrag(lblModelSwitch);

            // 标签、型号下拉框与改名按钮使用圆角外观
            ApplyRoundedRegion(btnNavTest, 6);
            ApplyRoundedRegion(btnNavCreate, 6);
            ApplyRoundedRegion(cmbCreateModel, 6);
            ApplyRoundedRegion(btnRenameModel, 6);

            titleBar.Resize += delegate { LayoutTitleBar(); };
            Resize += delegate { UpdateMaximizeGlyph(); };
            LayoutTitleBar();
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
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(45, 45, 48);
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(45, 45, 48);
            return btn;
        }

        // 创建标题栏上的页面标签按钮
        private Button CreateTabButton(string text, int width)
        {
            Button btn = new Button
            {
                Text = text,
                Location = new Point(0, 0),
                Size = new Size(width, titleBar.Height),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(37, 37, 38),
                ForeColor = Color.FromArgb(156, 163, 175),
                Font = new Font(Font, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Padding = new Padding(0),
                Cursor = Cursors.Hand,
                TabStop = false,
                Tag = "chrome"
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(45, 45, 48);
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(45, 45, 48);
            return btn;
        }

        // 让标题栏的空白区域支持拖动窗口与双击最大化
        private void EnableTitleBarDrag(Control ctrl)
        {
            int lastClickTick = 0;
            Point lastClickPoint = Point.Empty;
            bool skipNextDoubleClick = false;
            ctrl.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                // 系统拖动会吞掉双击状态，这里自己判断双击
                bool isDoubleClick = e.Clicks >= 2
                    || (lastClickTick != 0
                        && Environment.TickCount - lastClickTick < SystemInformation.DoubleClickTime
                        && Math.Abs(e.X - lastClickPoint.X) <= SystemInformation.DoubleClickSize.Width
                        && Math.Abs(e.Y - lastClickPoint.Y) <= SystemInformation.DoubleClickSize.Height);
                lastClickTick = Environment.TickCount;
                lastClickPoint = e.Location;
                if (isDoubleClick && !skipNextDoubleClick)
                {
                    lastClickTick = 0;
                    ToggleMaximize();
                    return;
                }
                skipNextDoubleClick = false;
                if (isMaximized)
                {
                    // 最大化时单击标题栏先还原到原来的位置，不进入拖动
                    isMaximized = false;
                    if (!preMaxBounds.IsEmpty) Bounds = preMaxBounds;
                    UpdateMaximizeGlyph();
                    skipNextDoubleClick = true;
                    return;
                }
                ReleaseCapture();
                SendMessage(Handle, WmNcLButtonDown, (IntPtr)HtCaption, IntPtr.Zero);
            };
        }

        // 重新排列标题栏控件：图标与标签靠左，型号选择与窗口按钮靠右
        private void LayoutTitleBar()
        {
            if (titleBar == null || btnClose == null) return;
            int h = titleBar.Height;

            titleIcon.Location = new Point(12, (h - titleIcon.Height) / 2);
            if (btnNavTest != null && btnNavCreate != null)
            {
                int tabTop = (h - 28) / 2;
                btnNavTest.Size = new Size(btnNavTest.Width, 28);
                btnNavTest.Location = new Point(titleIcon.Right + 12, tabTop);
                btnNavCreate.Size = new Size(btnNavCreate.Width, 28);
                btnNavCreate.Location = new Point(btnNavTest.Right + 2, tabTop);
            }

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

            if (btnRenameModel != null)
            {
                btnRenameModel.Top = (h - btnRenameModel.Height) / 2;
                btnRenameModel.Left = right - 12 - btnRenameModel.Width;
                int comboRight = btnRenameModel.Left - 6;
                if (cmbCreateModel != null)
                {
                    cmbCreateModel.Top = (h - cmbCreateModel.Height) / 2;
                    cmbCreateModel.Left = comboRight - cmbCreateModel.Width;
                    comboRight = cmbCreateModel.Left;
                }
                if (lblModelSwitch != null)
                {
                    lblModelSwitch.Location = new Point(comboRight - 6 - lblModelSwitch.Width, 0);
                    lblModelSwitch.Height = h;
                }
            }

            UpdateTabIndicator();
        }

        // 把当前页标签的底部指示条移动到对应标签下方
        private void UpdateTabIndicator()
        {
            if (tabIndicator == null || btnNavTest == null || btnNavCreate == null || titleBar == null) return;
            Button activeTab = currentPage == 0 ? btnNavTest : btnNavCreate;
            tabIndicator.Location = new Point(activeTab.Left, activeTab.Bottom - 1);
            tabIndicator.Width = activeTab.Width;
            tabIndicator.BringToFront();
        }

        // 按当前主题刷新标题栏、标签与窗口按钮的配色
        private void ApplyChromeTheme()
        {
            if (titleBar == null) return;
            ThemePalette theme = ThemeManager.Current;

            titleBar.BackColor = theme.Surface;
            lblModelSwitch.ForeColor = theme.TextSecondary;
            titleIcon.BackColor = theme.Accent;
            titleIcon.Invalidate();

            Button[] windowButtons = new Button[] { btnSettings, btnMinimize, btnMaximize, btnClose };
            for (int i = 0; i < windowButtons.Length; i++)
            {
                Button btn = windowButtons[i];
                if (btn == null) continue;
                btn.BackColor = theme.Surface;
                btn.ForeColor = theme.TextSecondary;
                btn.FlatAppearance.BorderSize = 0;
                btn.FlatAppearance.MouseOverBackColor = theme.SurfaceAlt;
                btn.FlatAppearance.MouseDownBackColor = theme.SurfaceAlt;
            }
            btnClose.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 17, 35);
            btnClose.FlatAppearance.MouseDownBackColor = Color.FromArgb(196, 12, 28);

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
            UpdateTabIndicator();

            if (cmbCreateModel != null)
            {
                cmbCreateModel.BackColor = theme.InputBackground;
                cmbCreateModel.ForeColor = theme.TextPrimary;
            }
            if (btnRenameModel != null)
            {
                btnRenameModel.BackColor = theme.SurfaceAlt;
                btnRenameModel.ForeColor = theme.TextSecondary;
                btnRenameModel.FlatAppearance.BorderColor = theme.Border;
                btnRenameModel.FlatAppearance.MouseOverBackColor = theme.WindowBackground;
                btnRenameModel.FlatAppearance.MouseDownBackColor = theme.WindowBackground;
            }
        }

        // 在最大化与还原之间切换窗口（自己控制尺寸，避免系统还原时的尺寸抖动）
        private void ToggleMaximize()
        {
            if (!isMaximized)
            {
                preMaxBounds = Bounds;
                isMaximized = true;
                Bounds = Screen.FromHandle(Handle).WorkingArea;
            }
            else
            {
                isMaximized = false;
                if (!preMaxBounds.IsEmpty) Bounds = preMaxBounds;
            }
            UpdateMaximizeGlyph();
        }

        // 同步最大化/还原按钮的图标
        private void UpdateMaximizeGlyph()
        {
            if (btnMaximize == null) return;
            btnMaximize.Invalidate();
        }

        // 为窗口按钮绑定自绘图标：0 最小化、1 最大化/还原、2 关闭
        private void AttachWindowGlyph(Button btn, int kind)
        {
            btn.Text = "";
            btn.Paint += delegate(object sender, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.None;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                int cx = btn.Width / 2;
                int cy = btn.Height / 2;
                using (Pen pen = new Pen(btn.ForeColor))
                {
                    if (kind == 0)
                    {
                        g.DrawLine(pen, cx - 5, cy, cx + 5, cy);
                    }
                    else if (kind == 1)
                    {
                        if (isMaximized)
                        {
                            g.DrawRectangle(pen, cx - 5, cy - 3, 8, 8);
                            g.DrawLine(pen, cx - 3, cy - 5, cx + 3, cy - 5);
                            g.DrawLine(pen, cx + 3, cy - 5, cx + 3, cy + 1);
                        }
                        else
                        {
                            g.DrawRectangle(pen, cx - 5, cy - 5, 10, 10);
                        }
                    }
                    else
                    {
                        g.DrawLine(pen, cx - 4, cy - 4, cx + 4, cy + 4);
                        g.DrawLine(pen, cx - 4, cy + 4, cx + 4, cy - 4);
                    }
                }
            };
        }

        // 判断两个矩形是否只相差几个像素
        private static bool IsNear(Rectangle a, Rectangle b, int tolerance)
        {
            return Math.Abs(a.Left - b.Left) <= tolerance && Math.Abs(a.Top - b.Top) <= tolerance
                && Math.Abs(a.Width - b.Width) <= tolerance && Math.Abs(a.Height - b.Height) <= tolerance;
        }

        // 窗口位置被外部改变（贴边、拖动、系统调整）时同步最大化状态
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (isMaximized && WindowState == FormWindowState.Normal)
            {
                Rectangle work = Screen.FromHandle(Handle).WorkingArea;
                if (Bounds != work)
                {
                    bool sameCorner = Bounds.Left == work.Left && Bounds.Top == work.Top;
                    bool nearSize = Math.Abs(Bounds.Width - work.Width) <= 20 && Math.Abs(Bounds.Height - work.Height) <= 20;
                    if (sameCorner && nearSize) ScheduleMaximizeFix(work);
                    else isMaximized = false;
                }
            }
            UpdateMaximizeGlyph();
        }

        // 延时把最大化窗口校正回工作区（系统在还原时会追加边框尺寸）
        private void ScheduleMaximizeFix(Rectangle work)
        {
            if (maximizeFixTimer != null && maximizeFixTimer.Enabled) return;
            maximizeFixTimer = new System.Windows.Forms.Timer();
            maximizeFixTimer.Interval = 60;
            maximizeFixTimer.Tick += delegate
            {
                maximizeFixTimer.Stop();
                maximizeFixTimer.Dispose();
                maximizeFixTimer = null;
                if (isMaximized && WindowState == FormWindowState.Normal && Bounds != work) Bounds = work;
            };
            maximizeFixTimer.Start();
        }

        // 处理无边框窗口的缩放命中测试、客户区计算与最大化边界
        protected override void WndProc(ref Message m)
        {
            // 去掉系统非客户区边框（窗口大小由自己控制）
            if (m.Msg == WmNcCalcSize && m.WParam != IntPtr.Zero)
            {
                m.Result = IntPtr.Zero;
                return;
            }
            // 拦截系统最大化/还原命令，统一走自己的实现，避免系统还原时的尺寸抖动
            if (m.Msg == WmSysCommand)
            {
                int cmd = m.WParam.ToInt32() & 0xFFF0;
                if (cmd == ScMaximize)
                {
                    if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                    if (!isMaximized) ToggleMaximize();
                    return;
                }
                if (cmd == ScRestore && isMaximized && WindowState == FormWindowState.Normal)
                {
                    ToggleMaximize();
                    return;
                }
            }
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
            Screen screen = Screen.FromHandle(Handle);
            Rectangle work = screen.WorkingArea;
            Rectangle monitor = screen.Bounds;
            // ptMaxPosition 是相对显示器左上角的偏移，不能直接填绝对坐标
            info.MaxPosition.X = work.Left - monitor.Left;
            info.MaxPosition.Y = work.Top - monitor.Top;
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
