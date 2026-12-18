// 带渐变与光晕效果的玻璃风格面板。
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace HalconMatchingApp
{
    /// <summary>
    /// 带渐变与光晕效果的玻璃风格面板。
    /// </summary>
    internal class GlassPanel : Panel
    {
        // 初始化面板双缓冲与深色背景
        public GlassPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(10, 17, 30);
        }

        // 绘制渐变背景和两处光晕
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;
            using (LinearGradientBrush bg = new LinearGradientBrush(r, Color.FromArgb(9, 15, 27), Color.FromArgb(17, 27, 46), 135f))
            {
                g.FillRectangle(bg, r);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawGlow(g, new RectangleF(r.Width * 0.15f - 260f, -260f, 620f, 520f), Color.FromArgb(48, 56, 189, 248));
            DrawGlow(g, new RectangleF(r.Width - 380f, r.Height - 360f, 560f, 520f), Color.FromArgb(38, 59, 130, 246));
        }

        // 绘制椭圆径向光晕
        private static void DrawGlow(Graphics g, RectangleF bounds, Color centerColor)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(bounds);
                using (PathGradientBrush pgb = new PathGradientBrush(path))
                {
                    pgb.CenterColor = centerColor;
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, centerColor.R, centerColor.G, centerColor.B) };
                    g.FillPath(pgb, path);
                }
            }
        }
    }
}
