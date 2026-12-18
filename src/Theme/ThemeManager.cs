using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HalconMatchingApp
{
    /// <summary>主题配色与运行时换肤。</summary>
    internal static class ThemeManager
    {
        /// <summary>深浅两套主题。</summary>
        public static readonly ThemePalette Dark = new ThemePalette
        {
            Theme = AppTheme.Dark,
            DisplayName = "深色",
            WindowBackground = Color.FromArgb(30, 30, 30),
            Surface = Color.FromArgb(37, 37, 38),
            SurfaceAlt = Color.FromArgb(45, 45, 48),
            SurfaceElevated = Color.FromArgb(42, 42, 44),
            NavBackground = Color.FromArgb(24, 24, 24),
            Border = Color.FromArgb(63, 63, 70),
            BorderSubtle = Color.FromArgb(51, 51, 55),
            TextPrimary = Color.FromArgb(229, 231, 235),
            TextSecondary = Color.FromArgb(156, 163, 175),
            TextMuted = Color.FromArgb(138, 138, 142),
            Accent = Color.FromArgb(77, 139, 245),
            AccentHover = Color.FromArgb(106, 160, 255),
            AccentText = Color.White,
            SelectionBackground = Color.FromArgb(47, 59, 77),
            SelectionText = Color.FromArgb(147, 197, 253),
            InputBackground = Color.FromArgb(45, 45, 48),
            InputFocused = Color.FromArgb(51, 51, 56),
            GridLine = Color.FromArgb(56, 56, 59),
            GridHeader = Color.FromArgb(42, 42, 44),
            AltRow = Color.FromArgb(35, 35, 36),
            LogBackground = Color.FromArgb(30, 30, 30),
            ErrorBackground = Color.FromArgb(59, 31, 34),
            Danger = Color.FromArgb(248, 113, 113)
        };

        public static readonly ThemePalette Light = new ThemePalette
        {
            Theme = AppTheme.Light,
            DisplayName = "浅色",
            WindowBackground = Color.FromArgb(244, 248, 254),
            Surface = Color.White,
            SurfaceAlt = Color.FromArgb(243, 247, 253),
            SurfaceElevated = Color.FromArgb(247, 250, 255),
            NavBackground = Color.FromArgb(15, 31, 53),
            Border = Color.FromArgb(227, 236, 248),
            BorderSubtle = Color.FromArgb(232, 240, 250),
            TextPrimary = Color.FromArgb(31, 41, 55),
            TextSecondary = Color.FromArgb(107, 114, 128),
            TextMuted = Color.FromArgb(100, 116, 139),
            Accent = Color.FromArgb(47, 128, 237),
            AccentHover = Color.FromArgb(234, 244, 255),
            AccentText = Color.White,
            SelectionBackground = Color.FromArgb(234, 244, 255),
            SelectionText = Color.FromArgb(30, 64, 175),
            InputBackground = Color.FromArgb(243, 247, 253),
            InputFocused = Color.White,
            GridLine = Color.FromArgb(232, 240, 250),
            GridHeader = Color.FromArgb(247, 250, 255),
            AltRow = Color.FromArgb(249, 251, 255),
            LogBackground = Color.FromArgb(247, 250, 255),
            ErrorBackground = Color.FromArgb(254, 226, 226),
            Danger = Color.FromArgb(220, 38, 38)
        };

        /// <summary>当前选择的主题。</summary>
        public static AppTheme CurrentTheme = AppTheme.Dark;

        /// <summary>当前界面实际使用的主题。</summary>
        private static AppTheme appliedTheme = AppTheme.Light;

        /// <summary>当前主题的配色。</summary>
        public static ThemePalette Current
        {
            get { return CurrentTheme == AppTheme.Dark ? Dark : Light; }
        }

        /// <summary>判断当前是否为深色主题。</summary>
        public static bool IsDark
        {
            get { return CurrentTheme == AppTheme.Dark; }
        }

        /// <summary>把界面从已应用的主题切换到当前主题。</summary>
        public static void ApplyTheme(Control root)
        {
            if (root == null || appliedTheme == CurrentTheme) return;
            bool toDark = CurrentTheme == AppTheme.Dark;
            ApplyToControl(root, toDark);
            appliedTheme = CurrentTheme;
            root.Invalidate(true);
            ApplyTitleBarTheme(root.FindForm());
        }

        /// <summary>递归转换单个控件及其子控件的配色。</summary>
        private static void ApplyToControl(Control control, bool toDark)
        {
            control.BackColor = MapColor(control.BackColor, BackgroundPairs, toDark);
            control.ForeColor = MapColor(control.ForeColor, ForegroundPairs, toDark);

            Button button = control as Button;
            if (button != null && button.FlatStyle == FlatStyle.Flat)
            {
                ApplyButtonTheme(button, toDark);
            }
            DataGridView grid = control as DataGridView;
            if (grid != null)
            {
                ApplyGridTheme(grid, toDark);
            }

            foreach (Control child in control.Controls)
            {
                ApplyToControl(child, toDark);
            }
        }

        /// <summary>转换按钮的边框与悬停颜色。</summary>
        private static void ApplyButtonTheme(Button button, bool toDark)
        {
            FlatButtonAppearance flat = button.FlatAppearance;
            flat.BorderColor = MapColor(flat.BorderColor, BackgroundPairs, toDark);

            Color hover = MapColor(flat.MouseOverBackColor, BackgroundPairs, toDark);
            if (hover.ToArgb() == flat.MouseOverBackColor.ToArgb())
            {
                hover = ControlPaint.Light(button.BackColor, 0.12f);
            }
            flat.MouseOverBackColor = hover;

            Color down = MapColor(flat.MouseDownBackColor, BackgroundPairs, toDark);
            if (down.ToArgb() == flat.MouseDownBackColor.ToArgb())
            {
                down = ControlPaint.Dark(button.BackColor, 0.08f);
            }
            flat.MouseDownBackColor = down;
        }

        /// <summary>转换表格的背景、网格线和各类单元格样式。</summary>
        private static void ApplyGridTheme(DataGridView grid, bool toDark)
        {
            grid.BackgroundColor = MapColor(grid.BackgroundColor, BackgroundPairs, toDark);
            grid.GridColor = MapColor(grid.GridColor, BackgroundPairs, toDark);
            ApplyCellStyle(grid.ColumnHeadersDefaultCellStyle, toDark);
            ApplyCellStyle(grid.DefaultCellStyle, toDark);
            ApplyCellStyle(grid.AlternatingRowsDefaultCellStyle, toDark);
            ApplyCellStyle(grid.RowHeadersDefaultCellStyle, toDark);
        }

        /// <summary>转换单个表格单元格样式。</summary>
        private static void ApplyCellStyle(DataGridViewCellStyle style, bool toDark)
        {
            style.BackColor = MapColor(style.BackColor, BackgroundPairs, toDark);
            style.ForeColor = MapColor(style.ForeColor, ForegroundPairs, toDark);
            style.SelectionBackColor = MapColor(style.SelectionBackColor, BackgroundPairs, toDark);
            style.SelectionForeColor = MapColor(style.SelectionForeColor, ForegroundPairs, toDark);
        }

        /// <summary>在配色对照表中查找并转换颜色。</summary>
        private static Color MapColor(Color color, ThemeColorPair[] pairs, bool toDark)
        {
            for (int i = 0; i < pairs.Length; i++)
            {
                Color from = toDark ? pairs[i].Light : pairs[i].Dark;
                Color to = toDark ? pairs[i].Dark : pairs[i].Light;
                if (color.ToArgb() == from.ToArgb()) return to;
            }
            return color;
        }

        /// <summary>尽量启用或关闭系统深色标题栏（不支持的 Windows 版本会静默忽略）。</summary>
        public static void ApplyTitleBarTheme(Form form)
        {
            if (form == null || form.Handle == IntPtr.Zero) return;
            try
            {
                int enabled = IsDark ? 1 : 0;
                DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int));
            }
            catch (Exception)
            {
                // 非 Windows 10/11 或 dwmapi 不可用时忽略。
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        /// <summary>主题对照表：浅色与深色的对应关系。</summary>
        private sealed class ThemeColorPair
        {
            public Color Light;
            public Color Dark;

            public ThemeColorPair(int lr, int lg, int lb, int dr, int dg, int db)
            {
                Light = Color.FromArgb(lr, lg, lb);
                Dark = Color.FromArgb(dr, dg, db);
            }
        }

        private static readonly ThemeColorPair[] BackgroundPairs = new ThemeColorPair[]
        {
            new ThemeColorPair(244, 248, 254, 30, 30, 30),
            new ThemeColorPair(255, 255, 255, 37, 37, 38),
            new ThemeColorPair(243, 247, 253, 45, 45, 48),
            new ThemeColorPair(247, 250, 255, 42, 42, 44),
            new ThemeColorPair(249, 251, 255, 35, 35, 36),
            new ThemeColorPair(234, 244, 255, 47, 59, 77),
            new ThemeColorPair(239, 247, 255, 43, 51, 64),
            new ThemeColorPair(15, 31, 53, 24, 24, 24),
            new ThemeColorPair(229, 231, 235, 63, 63, 70),
            new ThemeColorPair(227, 236, 248, 58, 58, 62),
            new ThemeColorPair(232, 240, 250, 56, 56, 59),
            new ThemeColorPair(254, 226, 226, 59, 31, 34),
            new ThemeColorPair(47, 128, 237, 77, 139, 245),
            new ThemeColorPair(37, 99, 235, 63, 123, 240),
            new ThemeColorPair(220, 38, 38, 248, 113, 113),
            new ThemeColorPair(71, 85, 105, 203, 213, 225),
            new ThemeColorPair(75, 85, 99, 209, 213, 219),
            new ThemeColorPair(55, 65, 81, 201, 206, 214),
            new ThemeColorPair(100, 116, 139, 161, 161, 170),
            new ThemeColorPair(107, 114, 128, 156, 163, 175),
            new ThemeColorPair(31, 41, 55, 229, 231, 235),
            new ThemeColorPair(30, 64, 175, 147, 197, 253),
            new ThemeColorPair(29, 78, 216, 127, 178, 240)
        };

        private static readonly ThemeColorPair[] ForegroundPairs = new ThemeColorPair[]
        {
            new ThemeColorPair(31, 41, 55, 229, 231, 235),
            new ThemeColorPair(17, 24, 39, 243, 244, 246),
            new ThemeColorPair(55, 65, 81, 201, 206, 214),
            new ThemeColorPair(75, 85, 99, 209, 213, 219),
            new ThemeColorPair(71, 85, 105, 203, 213, 225),
            new ThemeColorPair(100, 116, 139, 161, 161, 170),
            new ThemeColorPair(107, 114, 128, 156, 163, 175),
            new ThemeColorPair(47, 128, 237, 77, 139, 245),
            new ThemeColorPair(37, 99, 235, 96, 165, 250),
            new ThemeColorPair(30, 64, 175, 147, 197, 253),
            new ThemeColorPair(29, 78, 216, 127, 178, 240),
            new ThemeColorPair(220, 38, 38, 248, 113, 113),
            new ThemeColorPair(0, 0, 0, 229, 231, 235)
        };
    }
}
