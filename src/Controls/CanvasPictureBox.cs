// 支持双缓冲绘制的图像画布。
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace HalconMatchingApp
{
    /// <summary>
    /// 支持双缓冲绘制的图像画布。
    /// </summary>
    internal class CanvasPictureBox : PictureBox
    {
        public float Zoom = 1f;
        public PointF Pan = PointF.Empty;
        public bool IsPanning;
        public bool IsZooming;
        public event PaintEventHandler CanvasPaint;
        private Bitmap cacheBitmap;
        private Bitmap cacheSource;
        private float cacheZoom;
        private Size cacheClientSize;
        private System.Windows.Forms.Timer zoomIdleTimer;

        // 初始化控件样式并禁用Tab焦点
        public CanvasPictureBox()
        {
            SetStyle(ControlStyles.Selectable, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            UpdateStyles();
            TabStop = false;
        }

        // 重置缩放平移状态并刷新视图
        public void ResetView()
        {
            Zoom = 1f;
            Pan = PointF.Empty;
            IsPanning = false;
            IsZooming = false;
            if (zoomIdleTimer != null) zoomIdleTimer.Stop();
            Invalidate();
        }

        // 开始缩放交互并启动空闲计时器
        public void BeginZoomInteraction()
        {
            IsZooming = true;
            if (zoomIdleTimer == null)
            {
                zoomIdleTimer = new System.Windows.Forms.Timer();
                zoomIdleTimer.Interval = 160;
                zoomIdleTimer.Tick += delegate
                {
                    zoomIdleTimer.Stop();
                    IsZooming = false;
                    Invalidate();
                };
            }
            zoomIdleTimer.Stop();
            zoomIdleTimer.Start();
        }

        // 释放渲染缓存位图并清空缓存源
        private void DisposeRenderCache()
        {
            if (cacheBitmap != null)
            {
                cacheBitmap.Dispose();
                cacheBitmap = null;
            }
            cacheSource = null;
        }

        // 释放计时器与渲染缓存等资源
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (zoomIdleTimer != null)
                {
                    zoomIdleTimer.Stop();
                    zoomIdleTimer.Dispose();
                    zoomIdleTimer = null;
                }
                DisposeRenderCache();
            }
            base.Dispose(disposing);
        }

        // 计算图像适应客户区的最佳缩放比例
        public float GetFitScale(Size imageSize)
        {
            Rectangle client = ClientRectangle;
            if (imageSize.Width <= 0 || imageSize.Height <= 0 || client.Width <= 0 || client.Height <= 0)
            {
                return 0f;
            }
            return Math.Min((float)client.Width / imageSize.Width, (float)client.Height / imageSize.Height);
        }

        // 计算图像在客户区中的显示矩形
        public RectangleF GetDisplayRect(Size imageSize)
        {
            Rectangle client = ClientRectangle;
            float fit = GetFitScale(imageSize);
            if (fit <= 0f) return RectangleF.Empty;
            float scale = fit * Zoom;
            float w = imageSize.Width * scale;
            float h = imageSize.Height * scale;
            return new RectangleF((client.Width - w) / 2f + Pan.X, (client.Height - h) / 2f + Pan.Y, w, h);
        }

        // 限制平移范围避免图像移出可视区
        public void ClampPan()
        {
            Bitmap bmp = Image as Bitmap;
            if (bmp == null)
            {
                Pan = PointF.Empty;
                return;
            }
            float fit = GetFitScale(bmp.Size);
            float w = bmp.Width * fit * Zoom;
            float h = bmp.Height * fit * Zoom;
            float maxX = Math.Max(0f, (w - ClientSize.Width) / 2f);
            float maxY = Math.Max(0f, (h - ClientSize.Height) / 2f);
            Pan = new PointF(
                Math.Max(-maxX, Math.Min(maxX, Pan.X)),
                Math.Max(-maxY, Math.Min(maxY, Pan.Y)));
        }

        // 尺寸变化时丢弃缩放缓存并重绘，避免留下旧的图像片段
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            DisposeRenderCache();
            IsZooming = false;
            if (zoomIdleTimer != null) zoomIdleTimer.Stop();
            Invalidate();
        }

        // 鼠标进入控件时获取输入焦点
        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            Focus();
        }

        // 绘制背景并按缩放平移渲染图像
        protected override void OnPaint(PaintEventArgs pe)
        {
            pe.Graphics.Clear(BackColor);
            Bitmap bmp = Image as Bitmap;
            if (bmp != null)
            {
                RectangleF rect = GetDisplayRect(bmp.Size);
                if (rect.Width > 0f && rect.Height > 0f)
                {
                    RectangleF visible = RectangleF.Intersect(rect, new RectangleF(0f, 0f, ClientSize.Width, ClientSize.Height));
                    int cw = (int)Math.Ceiling(rect.Width);
                    int ch = (int)Math.Ceiling(rect.Height);
                    bool canCache = (long)cw * ch <= 4000000L && cw <= 8192 && ch <= 8192;
                    bool cacheValid = canCache && cacheBitmap != null && object.ReferenceEquals(cacheSource, bmp) &&
                        cacheZoom == Zoom && cacheClientSize == ClientSize;
                    if (!cacheValid && canCache && !IsZooming)
                    {
                        DisposeRenderCache();
                        cacheBitmap = new Bitmap(Math.Max(1, cw), Math.Max(1, ch), PixelFormat.Format32bppPArgb);
                        using (Graphics cg = Graphics.FromImage(cacheBitmap))
                        {
                            cg.InterpolationMode = InterpolationMode.Bilinear;
                            cg.PixelOffsetMode = PixelOffsetMode.Half;
                            cg.CompositingQuality = CompositingQuality.HighSpeed;
                            cg.DrawImage(bmp, new Rectangle(0, 0, cacheBitmap.Width, cacheBitmap.Height));
                        }
                        cacheSource = bmp;
                        cacheZoom = Zoom;
                        cacheClientSize = ClientSize;
                        cacheValid = true;
                    }
                    if (cacheValid)
                    {
                        pe.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                        pe.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                        pe.Graphics.DrawImage(cacheBitmap, new RectangleF((float)Math.Round(rect.X), (float)Math.Round(rect.Y), cacheBitmap.Width, cacheBitmap.Height));
                    }
                    else if (visible.Width > 0f && visible.Height > 0f)
                    {
                        float sx = Math.Max(0f, Math.Min(bmp.Width, (visible.Left - rect.Left) / rect.Width * bmp.Width));
                        float sy = Math.Max(0f, Math.Min(bmp.Height, (visible.Top - rect.Top) / rect.Height * bmp.Height));
                        float ex = Math.Max(0f, Math.Min(bmp.Width, (visible.Right - rect.Left) / rect.Width * bmp.Width));
                        float ey = Math.Max(0f, Math.Min(bmp.Height, (visible.Bottom - rect.Top) / rect.Height * bmp.Height));
                        if (ex > sx && ey > sy)
                        {
                            pe.Graphics.InterpolationMode = Zoom >= 4f
                                ? InterpolationMode.NearestNeighbor
                                : ((IsPanning || IsZooming) ? InterpolationMode.Low : InterpolationMode.Bilinear);
                            pe.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                            pe.Graphics.DrawImage(bmp,
                                new RectangleF(visible.X, visible.Y, visible.Width, visible.Height),
                                new RectangleF(sx, sy, ex - sx, ey - sy),
                                GraphicsUnit.Pixel);
                        }
                    }
                }
            }
            if (CanvasPaint != null) CanvasPaint(this, pe);
        }
    }
}
