// 显示完整路径的透明悬浮提示窗口（不抢焦点）。
using System;
using System.Windows.Forms;

namespace HalconMatchingApp
{
    /// <summary>
    /// 显示完整路径的透明悬浮提示窗口（不抢焦点）。
    /// </summary>
    internal class PathHintForm : Form
    {
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                cp.ExStyle |= 0x00000020; // WS_EX_TRANSPARENT
                return cp;
            }
        }

        // 处理窗口消息，使命中测试透明
        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x0084;
            if (m.Msg == WM_NCHITTEST)
            {
                m.Result = (IntPtr)(-1); // HTTRANSPARENT
                return;
            }
            base.WndProc(ref m);
        }
    }
}
