// 主窗体（部分类）：画布交互（ROI、缩放平移、绘制与像素信息）。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using HalconDotNet;

namespace HalconMatchingApp
{
    public partial class MainForm
    {
        // 生成默认的框选区域矩形
        private static RectangleF MakeDefaultRoi()
        {
            return new RectangleF(DefaultRoiCol1, DefaultRoiRow1, DefaultRoiCol2 - DefaultRoiCol1, DefaultRoiRow2 - DefaultRoiRow1);
        }

        // 判断创建流程的框选步骤是否激活
        private bool IsCreateRoiStepActive()
        {
            return createSession != null && (createRoiSelecting || createSession.CompletedSteps == GetCreateRoiStepIndex() + 1);
        }

        // 判断测试流程的框选步骤是否激活
        private bool IsTestRoiStepActive()
        {
            int roiIndex = GetTestRoiStepIndex();
            return testSession != null && roiIndex >= 0 && (testRoiSelecting || testSession.CompletedSteps == roiIndex + 1);
        }

        // 必要时同步框选区域的签名值
        private void SyncRoiSignatureIfNeeded(bool isCreate)
        {
            if (isCreate)
            {
                if (createSession != null && createSession.CompletedSteps <= GetCreateRoiStepIndex())
                {
                    CreateStepParams cur = ReadCreateParams();
                    if (createSession.BaseSignature == cur.SignatureWithoutRoi())
                    {
                        createSession.Signature = cur.Signature();
                    }
                }
            }
            else
            {
                int testRoiIndex = GetTestRoiStepIndex();
                if (testSession != null && testRoiIndex >= 0 && testSession.CompletedSteps <= testRoiIndex)
                {
                    TestParams cur = ReadTestParams();
                    if (testSession.BaseSignature == cur.SignatureWithoutRoi())
                    {
                        testSession.Signature = cur.Signature();
                    }
                }
            }
        }

        // 从数值控件读取框选区域矩形
        private RectangleF ReadRoiControls(NumericUpDown row1, NumericUpDown col1, NumericUpDown row2, NumericUpDown col2)
        {
            float r1 = (float)row1.Value;
            float c1 = (float)col1.Value;
            float r2 = (float)row2.Value;
            float c2 = (float)col2.Value;
            return new RectangleF(c1, r1, c2 - c1, r2 - r1);
        }

        // 把数值限制在控件允许的范围内
        private decimal ClampDecimal(decimal value, NumericUpDown ctrl)
        {
            if (value < ctrl.Minimum) return ctrl.Minimum;
            if (value > ctrl.Maximum) return ctrl.Maximum;
            return value;
        }

        // 将框选区域写回各数值控件
        private void SetRoiControls(RectangleF roi, NumericUpDown row1, NumericUpDown col1, NumericUpDown row2, NumericUpDown col2)
        {
            row1.Value = ClampDecimal(Math.Round((decimal)roi.Top, 3), row1);
            col1.Value = ClampDecimal(Math.Round((decimal)roi.Left, 3), col1);
            row2.Value = ClampDecimal(Math.Round((decimal)roi.Bottom, 3), row2);
            col2.Value = ClampDecimal(Math.Round((decimal)roi.Right, 3), col2);
        }

        // 创建框选变化时更新区域并刷新画布
        private void OnCreateRoiControlsChanged()
        {
            if (syncingCreateRoi) return;
            createRoi = ReadRoiControls(numCRoiRow1, numCRoiCol1, numCRoiRow2, numCRoiCol2);
            SyncRoiSignatureIfNeeded(true);
            if (picCreateCanvas != null) picCreateCanvas.Invalidate();
        }

        // 测试框选变化时更新区域并刷新画布
        private void OnTestRoiControlsChanged()
        {
            if (syncingTestRoi) return;
            testRoi = ReadRoiControls(numTRoiRow1, numTRoiCol1, numTRoiRow2, numTRoiCol2);
            SyncRoiSignatureIfNeeded(false);
            if (picTestCanvas != null) picTestCanvas.Invalidate();
        }

        // 重置创建框选区域为默认值并保存
        private void ResetCreateRoiToDefault()
        {
            RectangleF roi = MakeDefaultRoi();
            createRoi = roi;
            syncingCreateRoi = true;
            SetRoiControls(roi, numCRoiRow1, numCRoiCol1, numCRoiRow2, numCRoiCol2);
            syncingCreateRoi = false;
            SyncRoiSignatureIfNeeded(true);
            SaveSettings();
            if (picCreateCanvas != null) picCreateCanvas.Invalidate();
            AppendLog(txtCreateLog, string.Format("已重置框选区域: Row {0:F1}..{1:F1}, Col {2:F1}..{3:F1}。", roi.Top, roi.Bottom, roi.Left, roi.Right));
        }

        // 重置测试框选区域为默认值并保存
        private void ResetTestRoiToDefault()
        {
            RectangleF roi = MakeDefaultRoi();
            testRoi = roi;
            syncingTestRoi = true;
            SetRoiControls(roi, numTRoiRow1, numTRoiCol1, numTRoiRow2, numTRoiCol2);
            syncingTestRoi = false;
            SyncRoiSignatureIfNeeded(false);
            SaveSettings();
            if (picTestCanvas != null) picTestCanvas.Invalidate();
            AppendLog(txtTestLog, string.Format("已重置框选区域: Row {0:F1}..{1:F1}, Col {2:F1}..{3:F1}。", roi.Top, roi.Bottom, roi.Left, roi.Right));
        }

        // 计算图像在控件中的实际显示矩形
        private RectangleF GetImageDisplayRect(PictureBox box, Size imageSize)
        {
            CanvasPictureBox canvas = box as CanvasPictureBox;
            if (canvas != null) return canvas.GetDisplayRect(imageSize);
            Rectangle client = box.ClientRectangle;
            if (imageSize.Width <= 0 || imageSize.Height <= 0 || client.Width <= 0 || client.Height <= 0)
            {
                return RectangleF.Empty;
            }
            float scale = Math.Min((float)client.Width / imageSize.Width, (float)client.Height / imageSize.Height);
            float w = imageSize.Width * scale;
            float h = imageSize.Height * scale;
            return new RectangleF((client.Width - w) / 2f, (client.Height - h) / 2f, w, h);
        }

        // 将控件坐标转换为图像坐标，可选裁剪
        private bool ClientToImage(PictureBox box, int clientX, int clientY, bool clamp, out PointF point)
        {
            point = PointF.Empty;
            if (box.Image == null) return false;
            Size imgSize = box.Image.Size;
            RectangleF rect = GetImageDisplayRect(box, imgSize);
            if (rect.Width <= 0f || rect.Height <= 0f || imgSize.Width <= 0 || imgSize.Height <= 0)
            {
                return false;
            }
            float x = clientX;
            float y = clientY;
            if (!clamp)
            {
                if (x < rect.Left || x > rect.Right || y < rect.Top || y > rect.Bottom) return false;
            }
            else
            {
                x = Math.Max(rect.Left, Math.Min(rect.Right, x));
                y = Math.Max(rect.Top, Math.Min(rect.Bottom, y));
            }
            float ix = (x - rect.Left) / rect.Width * (imgSize.Width - 1);
            float iy = (y - rect.Top) / rect.Height * (imgSize.Height - 1);
            point = new PointF(
                Math.Max(0f, Math.Min(imgSize.Width - 1f, ix)),
                Math.Max(0f, Math.Min(imgSize.Height - 1f, iy)));
            return true;
        }

        // 由两点构造规范化的矩形区域
        private RectangleF NormalizeDragRect(PointF a, PointF b)
        {
            float x1 = Math.Min(a.X, b.X);
            float x2 = Math.Max(a.X, b.X);
            float y1 = Math.Min(a.Y, b.Y);
            float y2 = Math.Max(a.Y, b.Y);
            return new RectangleF(x1, y1, x2 - x1, y2 - y1);
        }

        // 在画布上绘制 ROI 叠加层
        private void PaintRoiOverlay(PictureBox box, Graphics g, RectangleF roi, bool dragging, PointF dragStart, PointF dragCurrent)
        {
            if (box.Image == null) return;
            Size imgSize = box.Image.Size;
            RectangleF active = dragging ? NormalizeDragRect(dragStart, dragCurrent) : roi;
            if (active.Width <= 0f || active.Height <= 0f) return;
            RectangleF display = GetImageDisplayRect(box, imgSize);
            if (display.Width <= 0f || display.Height <= 0f) return;

            float left = Math.Max(0f, Math.Min(imgSize.Width, active.Left));
            float right = Math.Max(0f, Math.Min(imgSize.Width, active.Right));
            float top = Math.Max(0f, Math.Min(imgSize.Height, active.Top));
            float bottom = Math.Max(0f, Math.Min(imgSize.Height, active.Bottom));
            if (right <= left || bottom <= top) return;

            float x1 = display.Left + left / imgSize.Width * display.Width;
            float x2 = display.Left + right / imgSize.Width * display.Width;
            float y1 = display.Top + top / imgSize.Height * display.Height;
            float y2 = display.Top + bottom / imgSize.Height * display.Height;
            RectangleF rect = new RectangleF(x1, y1, x2 - x1, y2 - y1);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (dragging)
            {
                using (Brush fill = new SolidBrush(Color.FromArgb(28, 0, 188, 255)))
                {
                    g.FillRectangle(fill, rect);
                }
            }
            using (Pen pen = new Pen(Color.FromArgb(0, 188, 255), 2.2f))
            {
                pen.DashStyle = DashStyle.Dash;
                g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
            }
        }

        // 更新像素信息标签的显示文本
        private void UpdatePixelInfo(PictureBox box, Label label, PointF imagePoint, PixelData data)
        {
            if (label == null || box == null || box.Image == null) return;
            int col = (int)Math.Round(imagePoint.X);
            int row = (int)Math.Round(imagePoint.Y);
            if (data != null && data.Width > 0 && data.Height > 0 && col >= 0 && row >= 0 && col < data.Width && row < data.Height)
            {
                int idx = row * data.Width + col;
                if (data.IsColor)
                {
                    label.Text = string.Format("像素值: R={0} G={1} B={2} | Row: {3} Col: {4}",
                        data.Channel1[idx], data.Channel2[idx], data.Channel3[idx], row, col);
                }
                else
                {
                    label.Text = string.Format("像素值: {0} | Row: {1} Col: {2}", data.Channel1[idx], row, col);
                }
            }
            else
            {
                label.Text = string.Format("像素值: -- | Row: {0} Col: {1}", row, col);
            }
        }

        // 应用手动框选的创建 ROI 区域
        private void ApplyCreateRoiFromDrag(RectangleF roi)
        {
            createRoi = roi;
            syncingCreateRoi = true;
            SetRoiControls(roi, numCRoiRow1, numCRoiCol1, numCRoiRow2, numCRoiCol2);
            syncingCreateRoi = false;
            SyncRoiSignatureIfNeeded(true);
            SaveSettings();
            AppendLog(txtCreateLog, string.Format("已手动框选区域: Row1={0:F1}, Col1={1:F1}, Row2={2:F1}, Col2={3:F1}。",
                roi.Top, roi.Left, roi.Bottom, roi.Right));
            lblStatus.Text = string.Format("状态: 框选区域 Row {0:F1}..{1:F1}, Col {2:F1}..{3:F1}", roi.Top, roi.Bottom, roi.Left, roi.Right);
        }

        // 应用手动框选的测试 ROI 区域
        private void ApplyTestRoiFromDrag(RectangleF roi)
        {
            testRoi = roi;
            syncingTestRoi = true;
            SetRoiControls(roi, numTRoiRow1, numTRoiCol1, numTRoiRow2, numTRoiCol2);
            syncingTestRoi = false;
            SyncRoiSignatureIfNeeded(false);
            SaveSettings();
            AppendLog(txtTestLog, string.Format("已手动框选区域: Row1={0:F1}, Col1={1:F1}, Row2={2:F1}, Col2={3:F1}。",
                roi.Top, roi.Left, roi.Bottom, roi.Right));
            lblStatus.Text = string.Format("状态: 框选区域 Row {0:F1}..{1:F1}, Col {2:F1}..{3:F1}", roi.Top, roi.Bottom, roi.Left, roi.Right);
        }

        // 开始画布拖拽，区分框选与平移
        private void StartCanvasDrag(PictureBox box, MouseEventArgs e, bool isCreate)
        {
            if (box.Image == null) return;
            CanvasPictureBox canvas = box as CanvasPictureBox;
            bool roiActive = isCreate ? IsCreateRoiStepActive() : IsTestRoiStepActive();
            if (e.Button == MouseButtons.Left && !isBusy && roiActive)
            {
                PointF pt;
                if (!ClientToImage(box, e.X, e.Y, false, out pt)) return;
                if (isCreate)
                {
                    createDragging = true;
                    createDragStart = pt;
                    createDragCurrent = pt;
                }
                else
                {
                    testDragging = true;
                    testDragStart = pt;
                    testDragCurrent = pt;
                }
                box.Capture = true;
                box.Invalidate();
                return;
            }

            bool panButton = e.Button == MouseButtons.Left || e.Button == MouseButtons.Middle || e.Button == MouseButtons.Right;
            if (!panButton || canvas == null) return;
            if (isCreate)
            {
                createPanning = true;
                createPanStart = e.Location;
                createPanOrigin = canvas.Pan;
            }
            else
            {
                testPanning = true;
                testPanStart = e.Location;
                testPanOrigin = canvas.Pan;
            }
            canvas.IsPanning = true;
            canvas.Cursor = Cursors.SizeAll;
            box.Focus();
            box.Capture = true;
        }

        // 处理画布拖拽移动，更新平移或框选
        private void MoveCanvasDrag(PictureBox box, MouseEventArgs e, bool isCreate)
        {
            CanvasPictureBox canvas = box as CanvasPictureBox;
            bool panning = isCreate ? createPanning : testPanning;
            if (panning && canvas != null)
            {
                Point start = isCreate ? createPanStart : testPanStart;
                PointF origin = isCreate ? createPanOrigin : testPanOrigin;
                canvas.Pan = new PointF(origin.X + (e.X - start.X), origin.Y + (e.Y - start.Y));
                canvas.ClampPan();
                canvas.Invalidate();
            }
            bool dragging = isCreate ? createDragging : testDragging;
            PointF pt;
            if (ClientToImage(box, e.X, e.Y, dragging, out pt))
            {
                if (isCreate)
                {
                    UpdatePixelInfo(picCreateCanvas, lblCreatePixelInfo, pt, createPixelData);
                    if (dragging)
                    {
                        createDragCurrent = pt;
                        picCreateCanvas.Invalidate();
                    }
                }
                else
                {
                    UpdatePixelInfo(picTestCanvas, lblTestPixelInfo, pt, testPixelData);
                    if (dragging)
                    {
                        testDragCurrent = pt;
                        picTestCanvas.Invalidate();
                    }
                }
            }
            else if (!dragging && !panning)
            {
                if (isCreate) lblCreatePixelInfo.Text = "像素值: -- | Row: -- Col: --";
                else lblTestPixelInfo.Text = "像素值: -- | Row: -- Col: --";
            }
        }

        // 结束画布拖拽并重置相关状态
        private void EndCanvasDrag(PictureBox box, MouseEventArgs e, bool isCreate)
        {
            bool panning = isCreate ? createPanning : testPanning;
            if (panning && (e.Button == MouseButtons.Left || e.Button == MouseButtons.Middle || e.Button == MouseButtons.Right))
            {
                if (isCreate) createPanning = false;
                else testPanning = false;
                CanvasPictureBox canvas = box as CanvasPictureBox;
                if (canvas != null)
                {
                    canvas.IsPanning = false;
                    canvas.Cursor = Cursors.Default;
                }
                box.Capture = false;
                return;
            }
            bool dragging = isCreate ? createDragging : testDragging;
            if (e.Button != MouseButtons.Left || !dragging) return;
            PointF pt;
            if (ClientToImage(box, e.X, e.Y, true, out pt))
            {
                if (isCreate) createDragCurrent = pt;
                else testDragCurrent = pt;
            }
            if (isCreate) createDragging = false;
            else testDragging = false;
            box.Capture = false;

            RectangleF roi = NormalizeDragRect(isCreate ? createDragStart : testDragStart, isCreate ? createDragCurrent : testDragCurrent);
            if (roi.Width >= 2f && roi.Height >= 2f)
            {
                if (isCreate) ApplyCreateRoiFromDrag(roi);
                else ApplyTestRoiFromDrag(roi);
            }
            box.Invalidate();
        }

        // 处理鼠标滚轮以缩放画布
        private void Canvas_MouseWheel(object sender, MouseEventArgs e)
        {
            CanvasPictureBox canvas = sender as CanvasPictureBox;
            if (canvas == null || canvas.Image == null) return;
            Size imgSize = canvas.Image.Size;
            RectangleF oldRect = canvas.GetDisplayRect(imgSize);
            if (oldRect.Width <= 0f || oldRect.Height <= 0f) return;
            float u = (e.X - oldRect.Left) / oldRect.Width;
            float v = (e.Y - oldRect.Top) / oldRect.Height;
            float factor = e.Delta > 0 ? 1.2f : (1f / 1.2f);
            float newZoom = canvas.Zoom * factor;
            if (newZoom < 0.1f) newZoom = 0.1f;
            if (newZoom > 40f) newZoom = 40f;
            if (Math.Abs(newZoom - canvas.Zoom) < 0.0001f) return;
            canvas.Zoom = newZoom;
            Rectangle client = canvas.ClientRectangle;
            float fit = canvas.GetFitScale(imgSize);
            float w = imgSize.Width * fit * newZoom;
            float h = imgSize.Height * fit * newZoom;
            float panX = e.X - u * w - (client.Width - w) / 2f;
            float panY = e.Y - v * h - (client.Height - h) / 2f;
            canvas.Pan = new PointF(panX, panY);
            canvas.ClampPan();
            canvas.BeginZoomInteraction();
            canvas.Invalidate();
            MoveCanvasDrag(canvas, new MouseEventArgs(MouseButtons.None, 0, e.X, e.Y, 0), canvas == picCreateCanvas);
        }

        // 处理双击以取消平移和框选状态
        private void Canvas_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            CanvasPictureBox canvas = sender as CanvasPictureBox;
            if (canvas == null) return;
            if (canvas == picCreateCanvas)
            {
                createPanning = false;
                createDragging = false;
            }
            else
            {
                testPanning = false;
                testDragging = false;
            }
            canvas.IsPanning = false;
            canvas.Capture = false;
            canvas.Cursor = Cursors.Default;
            canvas.ResetView();
        }

        // 测试画布鼠标按下时开始拖拽
        private void TestCanvas_MouseDown(object sender, MouseEventArgs e) { StartCanvasDrag(picTestCanvas, e, false); }

        // 测试画布鼠标移动时拖动更新
        private void TestCanvas_MouseMove(object sender, MouseEventArgs e) { MoveCanvasDrag(picTestCanvas, e, false); }

        // 测试画布鼠标释放结束拖动
        private void TestCanvas_MouseUp(object sender, MouseEventArgs e) { EndCanvasDrag(picTestCanvas, e, false); }

        // 离开测试画布时重置像素信息
        private void TestCanvas_MouseLeave(object sender, EventArgs e)
        {
            if (!testDragging) lblTestPixelInfo.Text = "像素值: -- | Row: -- Col: --";
        }

        // 绘制测试画布ROI叠加层
        private void TestCanvas_Paint(object sender, PaintEventArgs e)
        {
            if (testDragging || IsTestRoiStepActive())
            {
                PaintRoiOverlay(picTestCanvas, e.Graphics, testRoi, testDragging, testDragStart, testDragCurrent);
            }
        }

        // 创建画布按下开始拖动
        private void CreateCanvas_MouseDown(object sender, MouseEventArgs e) { StartCanvasDrag(picCreateCanvas, e, true); }

        // 创建画布移动时拖动更新
        private void CreateCanvas_MouseMove(object sender, MouseEventArgs e) { MoveCanvasDrag(picCreateCanvas, e, true); }

        // 创建画布释放结束拖动
        private void CreateCanvas_MouseUp(object sender, MouseEventArgs e) { EndCanvasDrag(picCreateCanvas, e, true); }

        // 离开创建画布时重置像素信息
        private void CreateCanvas_MouseLeave(object sender, EventArgs e)
        {
            if (!createDragging) lblCreatePixelInfo.Text = "像素值: -- | Row: -- Col: --";
        }

        // 绘制创建画布ROI叠加层
        private void CreateCanvas_Paint(object sender, PaintEventArgs e)
        {
            if (createDragging || IsCreateRoiStepActive())
            {
                PaintRoiOverlay(picCreateCanvas, e.Graphics, createRoi, createDragging, createDragStart, createDragCurrent);
            }
        }

        // 将区域转换为位图掩码
        private Bitmap RegionMaskBitmap(HObject region, HTuple width, HTuple height)
        {
            int w = (width != null && width.Length > 0) ? width[0].I : 0;
            int h = (height != null && height.Length > 0) ? height[0].I : 0;
            if (w <= 0 || h <= 0) throw new Exception("图像尺寸无效，无法生成区域掩码图。");
            if (region == null || !region.IsInitialized() || CountObjects(region) == 0)
            {
                return new Bitmap(w, h, PixelFormat.Format24bppRgb);
            }
            HObject bin = null;
            try
            {
                HOperatorSet.RegionToBin(region, out bin, 255, 0, width, height);
                return HObjectToBitmap(bin);
            }
            finally
            {
                DisposeHObjects(bin);
            }
        }

        // 由区域生成二值图像
        private HObject BinImageFromRegion(HObject region, HObject referenceImage, HTuple width, HTuple height)
        {
            HObject bin = null;
            if (region == null || !region.IsInitialized() || CountObjects(region) == 0)
            {
                HOperatorSet.GenImageProto(referenceImage, out bin, 0);
                return bin;
            }
            HOperatorSet.RegionToBin(region, out bin, 255, 0, width, height);
            return bin;
        }

        // 提取XLD轮廓为折线点列表
        private List<List<PointF>> ExtractXldPolylines(HObject contours)
        {
            List<List<PointF>> result = new List<List<PointF>>();
            if (contours == null || !contours.IsInitialized()) return result;
            HTuple count;
            HOperatorSet.CountObj(contours, out count);
            for (int i = 1; i <= count.I; i++)
            {
                HObject single = null;
                try
                {
                    HOperatorSet.SelectObj(contours, out single, i);
                    HTuple rows, cols;
                    HOperatorSet.GetContourXld(single, out rows, out cols);
                    if (rows.Length >= 2)
                    {
                        List<PointF> pts = new List<PointF>(rows.Length);
                        for (int k = 0; k < rows.Length; k++)
                        {
                            pts.Add(new PointF((float)cols[k].D, (float)rows[k].D));
                        }
                        result.Add(pts);
                    }
                }
                finally
                {
                    DisposeHObjects(single);
                }
            }
            return result;
        }

        // 将HALCON图像对象转换为Bitmap
        private Bitmap HObjectToBitmap(HObject image)
        {
            HTuple channels;
            HOperatorSet.CountChannels(image, out channels);
            int channelCount = (channels != null && channels.Length > 0) ? channels[0].I : 0;
            if (channelCount <= 0) throw new Exception("HALCON 图像对象为空或通道数为 0。");
            if (channelCount == 1)
            {
                HTuple ptr, type, width, height;
                HOperatorSet.GetImagePointer1(image, out ptr, out type, out width, out height);
                int w = width[0].I;
                int h = height[0].I;
                Bitmap bmp = new Bitmap(w, h, PixelFormat.Format8bppIndexed);
                ColorPalette palette = bmp.Palette;
                for (int i = 0; i < 256; i++) palette.Entries[i] = Color.FromArgb(i, i, i);
                bmp.Palette = palette;
                byte[] gray = new byte[w * h];
                Marshal.Copy(ptr.IP, gray, 0, gray.Length);
                BitmapData bmpData = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
                try
                {
                    int stride = bmpData.Stride;
                    if (stride == w)
                    {
                        Marshal.Copy(gray, 0, bmpData.Scan0, gray.Length);
                    }
                    else
                    {
                        for (int y = 0; y < h; y++)
                        {
                            Marshal.Copy(gray, y * w, IntPtr.Add(bmpData.Scan0, y * stride), w);
                        }
                    }
                }
                finally
                {
                    bmp.UnlockBits(bmpData);
                }
                return bmp;
            }
            else
            {
                HTuple ptrR, ptrG, ptrB, type, width, height;
                HOperatorSet.GetImagePointer3(image, out ptrR, out ptrG, out ptrB, out type, out width, out height);
                int w = width[0].I;
                int h = height[0].I;
                Bitmap bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
                BitmapData bmpData = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
                try
                {
                    int len = w * h;
                    byte[] r = new byte[len];
                    byte[] g = new byte[len];
                    byte[] b = new byte[len];
                    Marshal.Copy(ptrR.IP, r, 0, len);
                    Marshal.Copy(ptrG.IP, g, 0, len);
                    Marshal.Copy(ptrB.IP, b, 0, len);
                    int stride = bmpData.Stride;
                    byte[] rgb = new byte[stride * h];
                    for (int y = 0; y < h; y++)
                    {
                        int srcRow = y * w;
                        int dstRow = y * stride;
                        for (int x = 0; x < w; x++)
                        {
                            int srcIdx = srcRow + x;
                            int dstIdx = dstRow + x * 3;
                            rgb[dstIdx] = b[srcIdx];
                            rgb[dstIdx + 1] = g[srcIdx];
                            rgb[dstIdx + 2] = r[srcIdx];
                        }
                    }
                    Marshal.Copy(rgb, 0, bmpData.Scan0, rgb.Length);
                }
                finally
                {
                    bmp.UnlockBits(bmpData);
                }
                return bmp;
            }
        }

        // 在Bitmap上绘制轮廓、ROI和匹配结果
        private Bitmap DrawOverlaysOnBitmap(Bitmap bmp, List<List<PointF>> contours, RectangleF? roiRect, List<MatchItem> matches, Color contourColor, bool dashedContour = false, float contourWidthFactor = 1f)
        {
            if (bmp.PixelFormat == PixelFormat.Format8bppIndexed)
            {
                Bitmap rgb = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format24bppRgb);
                using (Graphics cg = Graphics.FromImage(rgb))
                {
                    cg.InterpolationMode = InterpolationMode.NearestNeighbor;
                    cg.PixelOffsetMode = PixelOffsetMode.Half;
                    cg.DrawImage(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                }
                bmp.Dispose();
                bmp = rgb;
            }
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float penWidth = Math.Max(3f, Math.Min(bmp.Width, bmp.Height) / 380f);

                if (roiRect.HasValue)
                {
                    using (Pen roiPen = new Pen(Color.FromArgb(56, 189, 248), penWidth * 1.2f))
                    {
                        roiPen.DashStyle = DashStyle.Dash;
                        RectangleF r = roiRect.Value;
                        g.DrawRectangle(roiPen, r.X, r.Y, r.Width, r.Height);
                    }
                }

                if (contours != null && contours.Count > 0)
                {
                    using (Pen contourPen = new Pen(contourColor, Math.Max(1.2f, penWidth * contourWidthFactor)))
                    {
                        if (dashedContour) contourPen.DashStyle = DashStyle.Dash;
                        foreach (List<PointF> poly in contours)
                        {
                            if (poly.Count >= 2) g.DrawLines(contourPen, poly.ToArray());
                        }
                    }
                }

                if (matches != null && matches.Count > 0)
                {
                    float crossSize = Math.Max(24f, Math.Min(bmp.Width, bmp.Height) / 55f);
                    float fontSize = Math.Max(18f, Math.Min(bmp.Width, bmp.Height) / 50f);
                    using (Pen crossPen = new Pen(contourColor, penWidth * 1.3f))
                    using (Font font = new Font("Microsoft YaHei UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (Brush textBrush = new SolidBrush(contourColor))
                    using (Brush bgBrush = new SolidBrush(Color.FromArgb(190, 0, 0, 0)))
                    {
                        foreach (MatchItem m in matches)
                        {
                            float cx = (float)m.Col;
                            float cy = (float)m.Row;
                            g.DrawLine(crossPen, cx - crossSize, cy, cx + crossSize, cy);
                            g.DrawLine(crossPen, cx, cy - crossSize, cx, cy + crossSize);
                            string label = string.Format("Score: {0:F4} | ({1:F1}, {2:F1}) | {3:F2}°", m.Score, m.Row, m.Col, m.AngleDeg);
                            SizeF sz = g.MeasureString(label, font);
                            float lx = Math.Min(cx + 14f, Math.Max(2f, bmp.Width - sz.Width - 20f));
                            float ly = cy + 14f;
                            if (ly + sz.Height + 10f > bmp.Height) ly = Math.Max(2f, cy - sz.Height - 20f);
                            g.FillRectangle(bgBrush, lx, ly, sz.Width + 10f, sz.Height + 6f);
                            g.DrawString(label, font, textBrush, lx + 5f, ly + 3f);
                        }
                    }
                }
            }
            return bmp;
        }
    }
}
