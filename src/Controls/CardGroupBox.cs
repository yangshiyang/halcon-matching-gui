// 圆角卡片风格的分组框。
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace HalconMatchingApp
{
    /// <summary>
    /// 圆角卡片风格的分组框。
    /// </summary>
    internal class CardGroupBox : GroupBox
    {
        private readonly Padding cardPadding = new Padding(8, 27, 8, 7);

        // 初始化卡片分组框的样式、颜色、字体与内边距
        public CardGroupBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            ForeColor = Color.FromArgb(100, 116, 139);
            Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            Padding = cardPadding;
        }

        public override Rectangle DisplayRectangle
        {
            get
            {
                return new Rectangle(
                    cardPadding.Left,
                    cardPadding.Top,
                    Math.Max(0, ClientSize.Width - cardPadding.Horizontal),
                    Math.Max(0, ClientSize.Height - cardPadding.Vertical));
            }
        }

        // 绘制圆角卡片背景与阴影（配色随当前主题）
        protected override void OnPaint(PaintEventArgs e)
        {
            ThemePalette theme = ThemeManager.Current;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : theme.WindowBackground);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
            int shadowAlpha = ThemeManager.IsDark ? 46 : 18;
            using (GraphicsPath shadowPath = RoundedRect(new RectangleF(rect.X + 1f, rect.Y + 2f, rect.Width, rect.Height), 12f))
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(shadowAlpha, 0, 0, 0)))
            {
                g.FillPath(shadow, shadowPath);
            }
            using (GraphicsPath path = RoundedRect(rect, 12f))
            {
                using (SolidBrush bg = new SolidBrush(theme.Surface))
                {
                    g.FillPath(bg, path);
                }
                using (Pen border = new Pen(theme.Border, 1f))
                {
                    g.DrawPath(border, path);
                }
            }
            using (SolidBrush accent = new SolidBrush(theme.Accent))
            {
                g.FillRectangle(accent, 12f, 10f, 3f, 14f);
            }
            TextRenderer.DrawText(g, Text, Font, new Point(22, 8), theme.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        // 生成指定圆角半径的圆角矩形路径
        private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
