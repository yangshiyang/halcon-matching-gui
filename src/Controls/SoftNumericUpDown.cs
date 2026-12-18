// 自绘按钮、支持滚轮微调数值的 NumericUpDown。
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace HalconMatchingApp
{
    /// <summary>
    /// 自绘按钮、支持滚轮微调数值的 NumericUpDown。
    /// </summary>
    internal class SoftNumericUpDown : NumericUpDown
    {
        private Control buttonsControl;
        private Control editControl;

        // 构造函数，初始化无边框、双缓冲及配色
        public SoftNumericUpDown()
        {
            BorderStyle = BorderStyle.None;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(243, 247, 253);
            ForeColor = Color.FromArgb(31, 41, 55);
        }

        // 句柄创建后调用子控件挂接逻辑
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            HookChildren();
        }

        // 遍历子控件，隐藏按钮并设置编辑框样式
        private void HookChildren()
        {
            foreach (Control c in Controls)
            {
                string typeName = c.GetType().Name;
                if (typeName == "UpDownButtons")
                {
                    buttonsControl = c;
                    buttonsControl.Visible = false;
                }
                else if (typeName == "UpDownEdit")
                {
                    editControl = c;
                    editControl.BackColor = BackColor;
                    editControl.ForeColor = ForeColor;
                    TextBox editBox = editControl as TextBox;
                    if (editBox != null) editBox.BorderStyle = BorderStyle.None;
                }
            }
            LayoutEdit();
        }

        // 布局时隐藏按钮并重新排列编辑框
        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (buttonsControl != null) buttonsControl.Visible = false;
            LayoutEdit();
        }

        // 计算并设置编辑框的位置与大小
        private void LayoutEdit()
        {
            if (editControl == null) return;
            int editHeight = Math.Max(14, Math.Min(20, Height - 6));
            int top = Math.Max(1, (Height - editHeight) / 2);
            editControl.Bounds = new Rectangle(6, top, Math.Max(10, Width - 28), editHeight);
        }

        // 背景色变化时同步编辑框背景
        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            if (editControl != null) editControl.BackColor = BackColor;
        }

        // 前景色变化时同步编辑框文字颜色
        protected override void OnForeColorChanged(EventArgs e)
        {
            base.OnForeColorChanged(e);
            if (editControl != null) editControl.ForeColor = ForeColor;
        }

        // 抗锯齿绘制右侧上下箭头
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = Width - 11f;
            float cy = Height / 2f;
            using (Pen pen = new Pen(ThemeManager.Current.TextSecondary, 1.6f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLines(pen, new PointF[] { new PointF(cx - 3f, cy - 4f), new PointF(cx, cy - 7f), new PointF(cx + 3f, cy - 4f) });
                g.DrawLines(pen, new PointF[] { new PointF(cx - 3f, cy + 4f), new PointF(cx, cy + 7f), new PointF(cx + 3f, cy + 4f) });
            }
        }

        // 点击右侧箭头区域时增减数值
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.X >= Width - 22)
            {
                if (e.Y < Height / 2)
                {
                    if (Value + Increment <= Maximum) Value += Increment;
                    else Value = Maximum;
                }
                else
                {
                    if (Value - Increment >= Minimum) Value -= Increment;
                    else Value = Minimum;
                }
                Focus();
                return;
            }
            base.OnMouseDown(e);
        }
    }
}
