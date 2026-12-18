// 主窗体（部分类）：测试页流程、批量匹配与结果展示。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using HalconDotNet;

namespace HalconMatchingApp
{
    public partial class MainForm
    {
        // 根据模型配置生成测试步骤计划
        private List<TestStepDef> GetTestStepPlan()
        {
            ModelProfile mp = currentProfile != null ? currentProfile : ModelProfiles[0];
            List<TestStepDef> plan = new List<TestStepDef>();
            if (mp.DirectMatchOriginal)
            {
                plan.Add(new TestStepDef { Kind = TestStepKind.ReadPreprocess, Name = "读取测试图 (read_image，直接匹配原图)" });
                if (mp.ScaleImageMult > 0)
                {
                    plan.Add(new TestStepDef { Kind = TestStepKind.ScaleImage, Name = "缩放图像 (scale_image)" });
                }
                plan.Add(new TestStepDef { Kind = TestStepKind.ReadModel, Name = "读取形状模板并提取轮廓 (read_shape_model + get_shape_model_contours)" });
                plan.Add(new TestStepDef { Kind = TestStepKind.FindModel, Name = "形状匹配定位 (find_scaled_shape_model)" });
                plan.Add(new TestStepDef { Kind = TestStepKind.Affine, Name = "仿射变换匹配轮廓 (hom_mat2d_* + affine_trans_contour_xld)" });
                plan.Add(new TestStepDef { Kind = TestStepKind.Summary, Name = "汇总显示与结果输出" });
                return plan;
            }
            plan.Add(new TestStepDef { Kind = TestStepKind.ReadPreprocess, Name = "读取测试图并预处理 (read_image + " + (mp.Preprocess == "gray" ? "rgb1_to_gray" : "decompose3") + ")" });
            plan.Add(new TestStepDef { Kind = TestStepKind.Threshold, Name = "阈值分割 (threshold)" });
            plan.Add(new TestStepDef { Kind = TestStepKind.SelectShape, Name = "区域筛选 (connection + select_shape)" });
            plan.Add(new TestStepDef { Kind = TestStepKind.RoiSelect, Name = "框选区域筛选 (gen_rectangle1 + intersection)" });
            plan.Add(new TestStepDef { Kind = TestStepKind.CloseRegion, Name = mp.CloseMode == "circle" ? "闭运算 (closing_circle)" : "闭运算 (closing_rectangle1)" });
            if (mp.HasOpening)
            {
                plan.Add(new TestStepDef { Kind = TestStepKind.OpenRegion, Name = mp.OpenMode == "circle" ? "开运算 (opening_circle)" : "开运算 (opening_rectangle1)" });
            }
            if (mp.FillUpTest)
            {
                plan.Add(new TestStepDef { Kind = TestStepKind.FillUp, Name = "区域填充 (fill_up)" });
            }
            plan.Add(new TestStepDef { Kind = TestStepKind.RegionToBin, Name = "生成二值图 (region_to_bin)" });
            plan.Add(new TestStepDef { Kind = TestStepKind.ReadModel, Name = "读取形状模板并提取轮廓 (read_shape_model + get_shape_model_contours)" });
            plan.Add(new TestStepDef { Kind = TestStepKind.FindModel, Name = "形状匹配定位 (find_scaled_shape_model)" });
            plan.Add(new TestStepDef { Kind = TestStepKind.Affine, Name = "仿射变换匹配轮廓 (hom_mat2d_* + affine_trans_contour_xld)" });
            plan.Add(new TestStepDef { Kind = TestStepKind.Summary, Name = "汇总显示与结果输出" });
            return plan;
        }

        // 提取测试步骤计划的名称数组
        private string[] GetTestStepNames()
        {
            List<TestStepDef> plan = GetTestStepPlan();
            string[] names = new string[plan.Count];
            for (int i = 0; i < plan.Count; i++) names[i] = plan[i].Name;
            return names;
        }

        // 查找 ROI 选择步骤在计划中的索引
        private int GetTestRoiStepIndex()
        {
            List<TestStepDef> plan = GetTestStepPlan();
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan[i].Kind == TestStepKind.RoiSelect) return i;
            }
            return -1;
        }

        // 清空结果表并显示匹配结果行
        private void UpdateResultsGrid(List<MatchItem> matches, long elapsedMs = -1)
        {
            if (dgvResults == null) return;
            dgvResults.Rows.Clear();
            if (matches == null) return;
            AppendResultRows(matches, currentTestImagePath, true, elapsedMs);
        }

        // 向结果表追加匹配或失败行
        private void AppendResultRows(List<MatchItem> matches, string imagePath, bool showFailureRow, long elapsedMs = -1)
        {
            if (dgvResults == null) return;
            string fileName = string.IsNullOrEmpty(imagePath) ? "" : Path.GetFileName(imagePath);
            string elapsedText = elapsedMs >= 0 ? elapsedMs.ToString() : "-";
            ResultRowInfo rowInfo = new ResultRowInfo();
            rowInfo.ImagePath = imagePath;
            rowInfo.ModelPath = txtTestModelPath != null ? txtTestModelPath.Text.Trim() : "";
            rowInfo.Matches = matches != null ? new List<MatchItem>(matches) : new List<MatchItem>();
            if (matches == null || matches.Count == 0)
            {
                if (showFailureRow)
                {
                    int failIndex = dgvResults.Rows.Add(fileName, "-", "匹配失败", "-", "-", elapsedText);
                    dgvResults.Rows[failIndex].Cells["Score"].Style.ForeColor = Color.FromArgb(220, 38, 38);
                    dgvResults.Rows[failIndex].Cells["Score"].Style.SelectionForeColor = Color.FromArgb(220, 38, 38);
                    dgvResults.Rows[failIndex].Tag = rowInfo;
                    if (!string.IsNullOrEmpty(imagePath)) dgvResults.Rows[failIndex].Cells[0].ToolTipText = imagePath;
                    dgvResults.FirstDisplayedScrollingRowIndex = failIndex;
                }
                return;
            }
            foreach (MatchItem m in matches)
            {
                int rowIndex = dgvResults.Rows.Add(
                    fileName,
                    m.Index,
                    m.Score.ToString("F4"),
                    m.Scale.ToString("F4"),
                    m.AngleDeg.ToString("F2"),
                    elapsedText);
                if (m.Score < 0.7)
                {
                    dgvResults.Rows[rowIndex].Cells["Score"].Style.ForeColor = Color.FromArgb(220, 38, 38);
                    dgvResults.Rows[rowIndex].Cells["Score"].Style.SelectionForeColor = Color.FromArgb(220, 38, 38);
                }
                dgvResults.Rows[rowIndex].Tag = rowInfo;
                if (!string.IsNullOrEmpty(imagePath)) dgvResults.Rows[rowIndex].Cells[0].ToolTipText = imagePath;
            }
            if (dgvResults.Rows.Count > 0)
            {
                dgvResults.FirstDisplayedScrollingRowIndex = dgvResults.Rows.Count - 1;
            }
        }

        // 渲染结果位图并提取像素数据
        private RenderedResult RenderResultBitmap(ResultRowInfo info)
        {
            HObject image = null, modelContours = null, r = null, g = null, b = null;
            try
            {
                HOperatorSet.ReadImage(out image, info.ImagePath);
                HTuple channels;
                HOperatorSet.CountChannels(image, out channels);
                int channelCount = (channels != null && channels.Length > 0) ? channels[0].I : 1;
                PixelData pixelData;
                if (channelCount >= 3)
                {
                    HOperatorSet.Decompose3(image, out r, out g, out b);
                    pixelData = ExtractPixelData(r, g, b, true);
                }
                else
                {
                    pixelData = ExtractPixelData(image, null, null, false);
                }

                List<List<PointF>> contours = new List<List<PointF>>();
                if (info.Matches != null && info.Matches.Count > 0 && !string.IsNullOrEmpty(info.ModelPath) && File.Exists(info.ModelPath))
                {
                    HTuple modelID;
                    HOperatorSet.ReadShapeModel(info.ModelPath, out modelID);
                    HOperatorSet.GetShapeModelContours(out modelContours, modelID, 1);
                    for (int i = 0; i < info.Matches.Count; i++)
                    {
                        MatchItem m = info.Matches[i];
                        HTuple hm;
                        HObject tc = null;
                        try
                        {
                            double scale = m.Scale > 0 ? m.Scale : 1.0;
                            HOperatorSet.HomMat2dIdentity(out hm);
                            HOperatorSet.HomMat2dRotate(hm, m.AngleRad, 0, 0, out hm);
                            HOperatorSet.HomMat2dScale(hm, scale, scale, 0, 0, out hm);
                            HOperatorSet.HomMat2dTranslate(hm, m.Row, m.Col, out hm);
                            HOperatorSet.AffineTransContourXld(modelContours, out tc, hm);
                            contours.AddRange(ExtractXldPolylines(tc));
                        }
                        finally
                        {
                            DisposeHObjects(tc);
                        }
                    }
                }

                Bitmap bmp = HObjectToBitmap(image);
                bmp = DrawOverlaysOnBitmap(bmp, contours, null, info.Matches, Color.Lime);
                RenderedResult result = new RenderedResult();
                result.Bitmap = bmp;
                result.PixelData = pixelData;
                return result;
            }
            finally
            {
                DisposeHObjects(image, modelContours, r, g, b);
            }
        }

        // 查找与指定图像路径对应的结果行
        private List<int> FindResultRowsForImage(string imagePath)
        {
            List<int> rows = new List<int>();
            if (dgvResults == null || string.IsNullOrEmpty(imagePath)) return rows;
            string normalized = imagePath.Replace('\\', '/');
            for (int i = 0; i < dgvResults.Rows.Count; i++)
            {
                ResultRowInfo info = dgvResults.Rows[i].Tag as ResultRowInfo;
                if (info == null || string.IsNullOrEmpty(info.ImagePath)) continue;
                string itemPath = info.ImagePath.Replace('\\', '/');
                if (string.Equals(itemPath, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    rows.Add(i);
                }
            }
            return rows;
        }

        // 在图像列表中选中指定图片
        private void SelectTestImageInList(string imagePath)
        {
            if (lstImages == null || string.IsNullOrEmpty(imagePath)) return;
            string normalized = imagePath.Replace('\\', '/');
            int index = lstImages.Items.IndexOf(normalized);
            if (index < 0)
            {
                for (int i = 0; i < lstImages.Items.Count; i++)
                {
                    string item = lstImages.Items[i] as string;
                    if (item != null && string.Equals(item.Replace('\\', '/'), normalized, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        break;
                    }
                }
            }
            if (index < 0) return;
            suppressListEvents = true;
            lstImages.SelectedIndex = index;
            if (lstImages.Items.Count > 0)
            {
                lstImages.TopIndex = Math.Max(0, Math.Min(index, lstImages.Items.Count - 1));
            }
            suppressListEvents = false;
            currentTestImagePath = lstImages.SelectedItem as string;
        }

        // 点击结果行时加载并渲染对应图像
        private async void DgvResults_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= dgvResults.Rows.Count || isBusy) return;
            ResultRowInfo info = dgvResults.Rows[e.RowIndex].Tag as ResultRowInfo;
            if (info == null || string.IsNullOrEmpty(info.ImagePath) || !File.Exists(info.ImagePath)) return;
            SelectTestImageInList(info.ImagePath);
            isBusy = true;
            UpdateButtonsEnabled();
            Cursor previousCursor = Cursor;
            Cursor = Cursors.WaitCursor;
            try
            {
                SetTestTitle("正在加载结果图: " + Path.GetFileName(info.ImagePath), false);
                lblStatus.Text = "状态: 正在加载结果图...";
                ResultRowInfo captured = info;
                RenderedResult rendered = await Task.Run(delegate { return RenderResultBitmap(captured); });
                if (rendered.PixelData != null) testPixelData = rendered.PixelData;
                SetPictureBoxImage(picTestCanvas, ref testBitmap, rendered.Bitmap);
                SetTestTitle(string.Format("结果图预览: {0}（匹配数: {1}）", Path.GetFileName(info.ImagePath), info.Matches != null ? info.Matches.Count : 0), false);
                lblStatus.Text = string.Format("状态: 已显示结果图 {0}", Path.GetFileName(info.ImagePath));
            }
            catch (Exception ex)
            {
                AppendLog(txtTestLog, "[错误] 加载结果图失败: " + ex.Message);
                lblStatus.Text = "状态: 加载结果图失败 - " + ex.Message;
            }
            finally
            {
                Cursor = previousCursor;
                isBusy = false;
                UpdateButtonsEnabled();
            }
        }

        // 异步选择单张测试图并重置会话
        private async Task SelectSingleTestImageAsync(string path)
        {
            string normalized = path.Replace('\\', '/');
            suppressListEvents = true;
            int idx = lstImages.Items.IndexOf(normalized);
            if (idx < 0)
            {
                lstImages.Items.Insert(0, normalized);
                idx = 0;
            }
            lstImages.SelectedIndex = idx;
            suppressListEvents = false;
            currentTestImagePath = normalized;
            SaveSettings();
            ResetTestSessionInternal(false, "已选择单图测试: " + normalized + "，正在加载图像...");
            lblStatus.Text = "状态: 当前测试图 " + normalized;
            if (!isBusy) await RunTestStepsAsync(1);
        }

        // 递归收集目录下的所有文件
        private static void CollectFilesRecursive(string dir, List<string> result)
        {
            try
            {
                foreach (string f in Directory.GetFiles(dir)) result.Add(f);
            }
            catch { }
            try
            {
                foreach (string sub in Directory.GetDirectories(dir)) CollectFilesRecursive(sub, result);
            }
            catch { }
        }

        // 按目录和关键字刷新图像文件列表
        private void RefreshFileList()
        {
            string dir = txtImageDir.Text.Trim();
            string keyword = cmbBatchKeyword != null && cmbBatchKeyword.SelectedItem != null ? cmbBatchKeyword.SelectedItem.ToString() : "全部";
            if (keyword == "全部") keyword = "";
            suppressListEvents = true;
            lstImages.BeginUpdate();
            lstImages.Items.Clear();
            int count = 0;
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                List<string> allFiles = new List<string>();
                CollectFilesRecursive(dir, allFiles);
                List<string> matched = new List<string>();
                Regex filter = new Regex(@"\.(jpg|png|bmp)$", RegexOptions.IgnoreCase);
                foreach (string f in allFiles)
                {
                    if (!filter.IsMatch(f)) continue;
                    if (!string.IsNullOrEmpty(keyword) && Path.GetFileName(f).IndexOf(keyword, StringComparison.Ordinal) < 0) continue;
                    matched.Add(f.Replace('\\', '/'));
                }
                matched.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (string f in matched) lstImages.Items.Add(f);
                count = matched.Count;
                if (count > 0)
                {
                    int selectedIndex = 0;
                    if (!string.IsNullOrEmpty(pendingSelectedTestImage))
                    {
                        string wanted = pendingSelectedTestImage.Replace('\\', '/');
                        int found = lstImages.Items.IndexOf(wanted);
                        if (found >= 0) selectedIndex = found;
                        pendingSelectedTestImage = null;
                    }
                    lstImages.SelectedIndex = selectedIndex;
                }
            }
            lstImages.EndUpdate();
            suppressListEvents = false;
            currentTestImagePath = lstImages.SelectedItem as string;
            ResetTestSessionInternal(false, null);
            if (count > 0)
            {
                SetTestTitle("已选择测试图: " + Path.GetFileName(currentTestImagePath) + "，正在加载图像...", false);
                AppendLog(txtTestLog, string.Format("已扫描测试目录: {0}，找到 {1} 张图片。", dir, count));
            }
            else
            {
                SetTestTitle("目录中没有找到 .jpg/.png/.bmp 图片，请选择图片目录或选择单图", true);
                AppendLog(txtTestLog, "测试目录不存在或没有图片: " + dir);
            }
        }

        // 重置测试会话并清空结果与画布
        private void ResetTestSessionInternal(bool clearResults, string logMessage)
        {
            if (testSession != null)
            {
                testSession.Dispose();
                testSession = null;
            }
            string[] stepNames = GetTestStepNames();
            FillStepList(lstTestSteps, stepNames);
            testRoiSelecting = false;
            UpdateResultsGrid(null);
            ClearPictureBox(picTestCanvas, ref testBitmap);
            testPixelData = null;
            if (lblTestPixelInfo != null) lblTestPixelInfo.Text = "像素值: -- | Row: -- Col: --";
            lblTestStepInfo.Text = "步骤进度: 0/" + stepNames.Length;
            if (!string.IsNullOrEmpty(logMessage)) AppendLog(txtTestLog, logMessage);
        }

        // 从界面控件读取测试参数
        private TestParams ReadTestParams()
        {
            TestParams p = new TestParams();
            string img = null;
            if (lstImages.SelectedItem != null) img = lstImages.SelectedItem.ToString();
            else img = currentTestImagePath;
            p.ImagePath = string.IsNullOrEmpty(img) ? "" : img.Replace('\\', '/');
            p.ModelPath = txtTestModelPath.Text.Trim().Replace('\\', '/');
            p.ThreshMin = (double)numTThreshMin.Value;
            p.ThreshMax = (double)numTThreshMax.Value;
            p.OpenRadius = (double)numTOpenRadius.Value;
            p.CloseRadius = (double)numTCloseRadius.Value;
            p.ScaleImageMult = (double)numTScaleImageMult.Value;
            p.ScaleImageAdd = (double)numTScaleImageAdd.Value;
            p.Row1 = (double)numTRoiRow1.Value;
            p.Col1 = (double)numTRoiCol1.Value;
            p.Row2 = (double)numTRoiRow2.Value;
            p.Col2 = (double)numTRoiCol2.Value;
            p.AngleStartDeg = (double)numTAngleStart.Value;
            p.AngleExtentDeg = (double)numTAngleExtent.Value;
            p.ScaleMin = (double)numTScaleMin.Value;
            p.ScaleMax = (double)numTScaleMax.Value;
            p.MinScore = (double)numTMinScore.Value;
            p.NumMatches = (int)numTNumMatches.Value;
            p.MaxOverlap = (double)numTMaxOverlap.Value;
            p.NumLevels = BuildNumLevelsParameter(currentProfile != null ? currentProfile.FindNumLevels : "7", (int)numTNumLevels.Value);
            p.Greediness = (double)numTGreediness.Value;
            p.ProfileId = currentProfile != null ? currentProfile.Id : "1";
            return p;
        }

        // 异步执行测试步骤并限制步数
        private async Task RunTestStepsAsync(int maxSteps)
        {
            if (isBusy) return;
            TestParams p = ReadTestParams();
            if (string.IsNullOrEmpty(p.ImagePath))
            {
                MessageBox.Show("请先选择测试图片。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string[] stepNames = GetTestStepNames();
            int roiIndex = GetTestRoiStepIndex();
            string sig = p.Signature();
            if (testSession != null && testSession.Signature != sig)
            {
                if (testSession.CompletedSteps <= roiIndex && testSession.BaseSignature == p.SignatureWithoutRoi())
                {
                    testSession.Signature = sig;
                }
                else
                {
                    ResetTestSessionInternal(true, "测试图片、模板、型号或参数已变化，自动重置步骤。");
                }
            }
            if (testSession == null)
            {
                testSession = new TestSession(sig, p.SignatureWithoutRoi());
                FillStepList(lstTestSteps, stepNames);
            }
            if (testSession.CompletedSteps >= stepNames.Length)
            {
                ResetTestSessionInternal(true, null);
                testSession = new TestSession(sig, p.SignatureWithoutRoi());
                FillStepList(lstTestSteps, stepNames);
            }
            if (roiIndex >= 0 && maxSteps == 1 && testSession.CompletedSteps == roiIndex && !testRoiSelecting)
            {
                testRoiSelecting = true;
                SetStepTag(lstTestSteps, stepNames, roiIndex, "[>]");
                SetTestTitle(string.Format("步骤 {0}/{1} 框选区域：请在图像上拖动青色框选区域，完成后再次点击 [单步执行]。", roiIndex + 1, stepNames.Length), false);
                lblStatus.Text = "状态: 等待手动框选区域";
                if (picTestCanvas != null) picTestCanvas.Invalidate();
                return;
            }

            isBusy = true;
            UpdateButtonsEnabled();
            int ran = 0;
            bool matchFailed = false;
            Stopwatch totalSw = Stopwatch.StartNew();
            try
            {
                while (ran < maxSteps && testSession.CompletedSteps < stepNames.Length)
                {
                    int step = testSession.CompletedSteps;
                    SetStepTag(lstTestSteps, stepNames, step, "[>]");
                    string runningTitle = string.Format("正在执行步骤 {0}/{1}: {2}", step + 1, stepNames.Length, stepNames[step]);
                    SetTestTitle(runningTitle, false);
                    lblStatus.Text = "状态: 测试 - " + runningTitle;
                    TestSession session = testSession;
                    bool buildPreview = maxSteps == 1 || step == stepNames.Length - 1;
                    Stopwatch stepSw = Stopwatch.StartNew();
                    StepResult r = await Task.Run(delegate { return ExecuteTestStepCore(session, step, p, CancellationToken.None, buildPreview); });
                    stepSw.Stop();
                    testSession.TotalElapsedMs += stepSw.ElapsedMilliseconds;
                    testSession.CompletedSteps = step + 1;
                    SetStepTag(lstTestSteps, stepNames, step, "[OK]", stepSw.ElapsedMilliseconds);
                    if (roiIndex >= 0 && step == roiIndex) testRoiSelecting = false;
                    if (r.PixelData != null)
                    {
                        testPixelData = r.PixelData;
                    }
                    bool isFinalStep = step == stepNames.Length - 1;
                    if (maxSteps == 1 || isFinalStep)
                    {
                        SetPictureBoxImage(picTestCanvas, ref testBitmap, r.Bitmap);
                    }
                    else if (r.Bitmap != null)
                    {
                        r.Bitmap.Dispose();
                    }
                    SetTestTitle(r.Title, false);
                    AppendLog(txtTestLog, string.Format("{0}  (本步耗时: {1} ms)", r.Log, stepSw.ElapsedMilliseconds));
                    lblTestStepInfo.Text = string.Format("步骤进度: {0}/{1}", testSession.CompletedSteps, stepNames.Length);
                    if (step == stepNames.Length - 1)
                    {
                        UpdateResultsGrid(r.Matches, testSession.TotalElapsedMs);
                        if (r.Matches == null || r.Matches.Count == 0)
                        {
                            matchFailed = true;
                            SetTestTitle(string.Format("步骤 {0}: 匹配失败 - 未找到满足条件的匹配目标。", stepNames.Length), true);
                            AppendLog(txtTestLog, "[匹配失败] 未找到满足条件的匹配目标。");
                        }
                    }
                    lblStatus.Text = string.Format("状态: 测试已完成步骤 {0}/{1}，本步耗时: {2} ms", testSession.CompletedSteps, stepNames.Length, stepSw.ElapsedMilliseconds);
                    if (roiIndex >= 0 && testSession.CompletedSteps == roiIndex)
                    {
                        SetTestTitle(string.Format("步骤 {0}/{1} 完成。点击 [单步执行] 进入 [步骤 {2}/{1} 框选区域]。", roiIndex, stepNames.Length, roiIndex + 1), false);
                    }
                    ran++;
                }
                totalSw.Stop();
                AppendLog(txtTestLog, string.Format("当前测试图执行结束，总耗时: {0} ms", totalSw.ElapsedMilliseconds));
                if (matchFailed)
                {
                    SetTestTitle(string.Format("匹配失败：未找到满足条件的匹配目标。（总耗时: {0} ms）", totalSw.ElapsedMilliseconds), true);
                    lblStatus.Text = string.Format("状态: 匹配失败 - 未找到满足条件的匹配目标。总耗时: {0} ms", totalSw.ElapsedMilliseconds);
                    MessageBox.Show("匹配失败：未找到满足条件的匹配目标。\r\n请检查型号参数、阈值、模板、MinScore、角度范围或框选区域参数。",
                        "匹配失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                else if (testSession != null && testSession.CompletedSteps >= stepNames.Length)
                {
                    lblStatus.Text = string.Format("状态: 当前测试图全部步骤完成，总耗时: {0} ms", totalSw.ElapsedMilliseconds);
                }
            }
            catch (Exception ex)
            {
                int failedStep = testSession != null ? testSession.CompletedSteps : 0;
                if (failedStep < stepNames.Length) SetStepTag(lstTestSteps, stepNames, failedStep, "[!]");
                string msg = string.Format("步骤 {0} 执行失败: {1}", failedStep + 1, ex.Message);
                SetTestTitle(msg, true);
                AppendLog(txtTestLog, "[错误] " + msg);
                lblStatus.Text = "状态: 测试失败 - " + ex.Message;
            }
            finally
            {
                isBusy = false;
                UpdateButtonsEnabled();
            }
        }

        // 异步批量匹配测试图片
        private async Task RunBatchMatchAsync()
        {
            if (isBusy) return;
            if (lstImages.Items.Count == 0)
            {
                MessageBox.Show("测试图片目录中没有找到图片文件 (.jpg/.png/.bmp)。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string modelPath = txtTestModelPath.Text.Trim();
            if (!File.Exists(modelPath))
            {
                MessageBox.Show("找不到模板文件 (.shm):\n" + modelPath + "\n请切换到 [2. 创建模板] 界面生成模板。", "缺少模板文件", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            ResetTestSessionInternal(true, null);
            if (dgvResults != null) dgvResults.Rows.Clear();
            isBusy = true;
            batchRunning = true;
            batchCts = new CancellationTokenSource();
            UpdateButtonsEnabled();
            AppendLog(txtTestLog, string.Format("开始批量匹配，共 {0} 张图片，模板: {1}", lstImages.Items.Count, modelPath));
            int okCount = 0;
            int failCount = 0;
            try
            {
                for (int i = 0; i < lstImages.Items.Count; i++)
                {
                    if (batchCts.Token.IsCancellationRequested) break;
                    string file = lstImages.Items[i].ToString();
                    suppressListEvents = true;
                    lstImages.SelectedIndex = i;
                    suppressListEvents = false;
                    currentTestImagePath = file;
                    SetTestTitle(string.Format("批量匹配 ({0}/{1}): {2}", i + 1, lstImages.Items.Count, Path.GetFileName(file)), false);
                    TestParams p = ReadTestParams();
                    p.ImagePath = file;
                    try
                    {
                        CancellationToken token = batchCts.Token;
                        BatchResult res = await Task.Run(delegate { return RunFullTestPipeline(p, token); });
                        string[] batchStepNames = GetTestStepNames();
                        for (int s = 0; s < batchStepNames.Length; s++) SetStepTag(lstTestSteps, batchStepNames, s, "[OK]");
                        lblTestStepInfo.Text = string.Format("步骤进度: {0}/{1}", batchStepNames.Length, batchStepNames.Length);
                        if (res.PixelData != null)
                        {
                            testPixelData = res.PixelData;
                        }
                        SetPictureBoxImage(picTestCanvas, ref testBitmap, res.Bitmap);
                        AppendResultRows(res.Matches, file, true, res.ElapsedMs);
                        if (res.Matches.Count == 0)
                        {
                            failCount++;
                            AppendLog(txtTestLog, string.Format("[{0}/{1}] {2} -> [匹配失败] 未找到满足条件的匹配目标，耗时: {3} ms",
                                i + 1, lstImages.Items.Count, Path.GetFileName(file), res.ElapsedMs));
                        }
                        else
                        {
                            string summary = string.Format("[{0}/{1}] {2} -> 匹配数: {3}，耗时: {4} ms", i + 1, lstImages.Items.Count, Path.GetFileName(file), res.Matches.Count, res.ElapsedMs);
                            summary += string.Format("，最高分: {0:F4}", res.Matches[0].Score);
                            AppendLog(txtTestLog, summary);
                            okCount++;
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        failCount++;
                        string err = "异常: " + ex.Message;
                        int errIdx = dgvResults.Rows.Add(Path.GetFileName(file), "-", err, "-", "-", "-");
                        dgvResults.Rows[errIdx].Cells[0].ToolTipText = file;
                        dgvResults.FirstDisplayedScrollingRowIndex = errIdx;
                        AppendLog(txtTestLog, string.Format("[错误] {0} 匹配失败: {1}", Path.GetFileName(file), ex.Message));
                    }
                    if (i < lstImages.Items.Count - 1) await Task.Delay(50);
                }
                if (batchCts.Token.IsCancellationRequested) AppendLog(txtTestLog, "批量匹配已手动停止。");
                AppendLog(txtTestLog, string.Format("批量匹配结束: 成功 {0} 张，失败 {1} 张。", okCount, failCount));
                lblStatus.Text = string.Format("状态: 批量匹配结束 (成功 {0}, 失败 {1})", okCount, failCount);
            }
            catch (OperationCanceledException)
            {
                AppendLog(txtTestLog, "批量匹配已取消。");
                lblStatus.Text = "状态: 批量匹配已取消";
            }
            finally
            {
                batchRunning = false;
                if (batchCts != null)
                {
                    batchCts.Dispose();
                    batchCts = null;
                }
                isBusy = false;
                UpdateButtonsEnabled();
            }
        }

        // 运行完整测试流程并返回结果
        private BatchResult RunFullTestPipeline(TestParams p, CancellationToken token)
        {
            Stopwatch sw = Stopwatch.StartNew();
            TestSession s = new TestSession(p.Signature(), p.SignatureWithoutRoi());
            Bitmap lastBitmap = null;
            PixelData pixelData = null;
            try
            {
                int totalSteps = GetTestStepPlan().Count;
                for (int i = 0; i < totalSteps; i++)
                {
                    token.ThrowIfCancellationRequested();
                    StepResult r = ExecuteTestStepCore(s, i, p, token, i == totalSteps - 1);
                    if (i == 0 && r.PixelData != null)
                    {
                        pixelData = r.PixelData;
                    }
                    if (lastBitmap != null) lastBitmap.Dispose();
                    lastBitmap = r.Bitmap;
                    if (i == totalSteps - 1)
                    {
                        sw.Stop();
                        return new BatchResult
                        {
                            Bitmap = lastBitmap,
                            Matches = new List<MatchItem>(r.Matches),
                            ElapsedMs = sw.ElapsedMilliseconds,
                            PixelData = pixelData
                        };
                    }
                }
                throw new Exception("测试流程未完整执行。");
            }
            catch
            {
                if (lastBitmap != null) lastBitmap.Dispose();
                throw;
            }
            finally
            {
                s.Dispose();
            }
        }

        // 执行单个测试步骤的核心逻辑
        private StepResult ExecuteTestStepCore(TestSession s, int step, TestParams p, CancellationToken token, bool buildPreview = true)
        {
            token.ThrowIfCancellationRequested();
            ModelProfile profile = currentProfile != null ? currentProfile : ModelProfiles[0];
            List<TestStepDef> plan = GetTestStepPlan();
            if (step < 0 || step >= plan.Count) throw new Exception("未知的测试步骤: " + step);
            TestStepDef def = plan[step];
            StepResult result = new StepResult();
            result.Title = string.Format("步骤 {0}/{1}：{2}", step + 1, plan.Count, def.Name);

            if (def.Kind == TestStepKind.ReadPreprocess)
            {
                HOperatorSet.ReadImage(out s.Image, p.ImagePath);
                HOperatorSet.CountChannels(s.Image, out s.Channels);
                int channelCount = (s.Channels != null && s.Channels.Length > 0) ? s.Channels[0].I : 0;
                DisposeHObjects(s.Image1, s.Image2, s.Image3, s.ScaledImage);
                s.Image1 = null; s.Image2 = null; s.Image3 = null; s.ScaledImage = null;
                if (profile.DirectMatchOriginal)
                {
                    HOperatorSet.GetImageSize(s.Image, out s.Width, out s.Height);
                    if (channelCount >= 3)
                    {
                        HObject pr, pg, pb;
                        HOperatorSet.Decompose3(s.Image, out pr, out pg, out pb);
                        result.PixelData = ExtractPixelData(pr, pg, pb, true);
                        DisposeHObjects(pr, pg, pb);
                    }
                    else
                    {
                        HOperatorSet.CopyObj(s.Image, out s.Image1, 1, 1);
                        result.PixelData = ExtractPixelData(s.Image1, null, null, false);
                    }
                    if (buildPreview) result.Bitmap = HObjectToBitmap(s.Image);
                    s.OriginalPixelData = result.PixelData;
                    result.Log = string.Format("读取测试图成功: {0}；型号: {1}；无预处理，直接匹配原图；类型: {2}；尺寸: {3}x{4}。",
                        p.ImagePath, profile.Id, channelCount >= 3 ? "彩图(3通道)" : "灰度图(1通道)", s.Width[0].I, s.Height[0].I);
                    return result;
                }
                if (channelCount >= 3 && profile.Preprocess == "gray")
                {
                    HOperatorSet.Rgb1ToGray(s.Image, out s.Image1);
                }
                else if (channelCount >= 3)
                {
                    HOperatorSet.Decompose3(s.Image, out s.Image1, out s.Image2, out s.Image3);
                }
                else
                {
                    HOperatorSet.CopyObj(s.Image, out s.Image1, 1, 1);
                }
                HOperatorSet.GetImageSize(s.Image1, out s.Width, out s.Height);
                if (channelCount >= 3)
                {
                    if (profile.Preprocess == "split")
                    {
                        result.PixelData = ExtractPixelData(s.Image1, s.Image2, s.Image3, true);
                    }
                    else
                    {
                        HObject pr, pg, pb;
                        HOperatorSet.Decompose3(s.Image, out pr, out pg, out pb);
                        result.PixelData = ExtractPixelData(pr, pg, pb, true);
                        DisposeHObjects(pr, pg, pb);
                    }
                }
                else
                {
                    result.PixelData = ExtractPixelData(s.Image1, null, null, false);
                }
                if (buildPreview) result.Bitmap = HObjectToBitmap(s.Image);
                s.OriginalPixelData = result.PixelData;
                result.Log = string.Format("读取测试图成功: {0}；型号: {1}；预处理: {2}；类型: {3}；尺寸: {4}x{5}；当前显示原图。",
                    p.ImagePath, profile.Id, profile.Preprocess == "gray" ? "灰度化(rgb1_to_gray)" : "通道拆分(decompose3)",
                    channelCount >= 3 ? "彩图(3通道)" : "灰度图(1通道)", s.Width[0].I, s.Height[0].I);
                return result;
            }
            if (def.Kind == TestStepKind.ScaleImage)
            {
                HObject scaled = null;
                try
                {
                    HOperatorSet.ScaleImage(s.Image, out scaled, p.ScaleImageMult, p.ScaleImageAdd);
                    DisposeHObjects(s.ScaledImage);
                    s.ScaledImage = scaled;
                    scaled = null;
                }
                finally
                {
                    DisposeHObjects(scaled);
                }
                if (buildPreview)
                {
                    HTuple chs;
                    HOperatorSet.CountChannels(s.ScaledImage, out chs);
                    int cc = (chs != null && chs.Length > 0) ? chs[0].I : 1;
                    if (cc >= 3)
                    {
                        HObject r, g, b;
                        HOperatorSet.Decompose3(s.ScaledImage, out r, out g, out b);
                        result.PixelData = ExtractPixelData(r, g, b, true);
                        DisposeHObjects(r, g, b);
                    }
                    else
                    {
                        result.PixelData = ExtractPixelData(s.ScaledImage, null, null, false);
                    }
                    result.Bitmap = HObjectToBitmap(s.ScaledImage);
                }
                result.Log = string.Format("scale_image(Mult={0}, Add={1}) 完成，生成缩放图像 ImageScaled。", p.ScaleImageMult, p.ScaleImageAdd);
                return result;
            }
            if (def.Kind == TestStepKind.Threshold)
            {
                HOperatorSet.Threshold(s.Image1, out s.Region, p.ThreshMin, p.ThreshMax);
                result.Bitmap = RegionMaskBitmap(s.Region, s.Width, s.Height);

                result.PixelData = ExtractSingleChannelPixelData(result.Bitmap);
                result.Log = string.Format("threshold({0}..{1}) 完成，白色区域为阈值分割结果。", p.ThreshMin, p.ThreshMax);
                return result;
            }
            if (def.Kind == TestStepKind.SelectShape)
            {
                HOperatorSet.Connection(s.Region, out s.Connected);
                HOperatorSet.SelectShape(s.Connected, out s.Selected, BuildTuple(profile.SelectFeatures), "and", BuildTuple(profile.SelectMin), BuildTuple(profile.SelectMax));
                result.Bitmap = RegionMaskBitmap(s.Selected, s.Width, s.Height);

                result.PixelData = ExtractSingleChannelPixelData(result.Bitmap);
                result.Log = string.Format("connection + select_shape([{0}]) 完成，筛选后区域数量: {1}。",
                    string.Join(",", profile.SelectFeatures), CountObjects(s.Selected));
                return result;
            }
            if (def.Kind == TestStepKind.RoiSelect)
            {
                if (p.Row2 <= p.Row1 || p.Col2 <= p.Col1)
                {
                    throw new Exception("框选区域无效：必须满足 Row2 > Row1 且 Col2 > Col1。");
                }
                HOperatorSet.GenRectangle1(out s.RoiRegion, p.Row1, p.Col1, p.Row2, p.Col2);
                HObject intersected;
                HOperatorSet.Intersection(s.Selected, s.RoiRegion, out intersected);
                DisposeHObjects(s.Selected);
                s.Selected = intersected;
                int count = CountObjects(s.Selected);
                result.Bitmap = RegionMaskBitmap(s.Selected, s.Width, s.Height);

                result.PixelData = ExtractSingleChannelPixelData(result.Bitmap);
                result.Log = string.Format("gen_rectangle1(Row {0:F1}..{1:F1}, Col {2:F1}..{3:F1}) + intersection 完成，框选内区域数量: {4}{5}",
                    p.Row1, p.Row2, p.Col1, p.Col2, count, count == 0 ? "（警告：框选区域内没有满足条件的区域）" : "");
                return result;
            }
            if (def.Kind == TestStepKind.CloseRegion)
            {
                HObject closed;
                if (profile.CloseMode == "circle")
                {
                    HOperatorSet.ClosingCircle(s.Selected, out closed, p.CloseRadius);
                }
                else
                {
                    int size = Math.Max(1, (int)Math.Round(p.CloseRadius));
                    HOperatorSet.ClosingRectangle1(s.Selected, out closed, size, size);
                }
                DisposeHObjects(s.Selected);
                s.Selected = closed;
                result.Bitmap = RegionMaskBitmap(s.Selected, s.Width, s.Height);

                result.PixelData = ExtractSingleChannelPixelData(result.Bitmap);
                result.Log = string.Format("{0} 完成，区域数量: {1}。",
                    profile.CloseMode == "circle" ? string.Format("closing_circle(半径={0})", p.CloseRadius) : string.Format("closing_rectangle1({0}x{0})", Math.Max(1, (int)Math.Round(p.CloseRadius))),
                    CountObjects(s.Selected));
                return result;
            }
            if (def.Kind == TestStepKind.OpenRegion)
            {
                HObject opened;
                if (profile.OpenMode == "circle")
                {
                    HOperatorSet.OpeningCircle(s.Selected, out opened, p.OpenRadius);
                }
                else
                {
                    int size = Math.Max(1, (int)Math.Round(p.OpenRadius));
                    HOperatorSet.OpeningRectangle1(s.Selected, out opened, size, size);
                }
                DisposeHObjects(s.Opening);
                s.Opening = opened;
                result.Bitmap = RegionMaskBitmap(s.Opening, s.Width, s.Height);

                result.PixelData = ExtractSingleChannelPixelData(result.Bitmap);
                result.Log = string.Format("{0} 完成，区域数量: {1}。",
                    profile.OpenMode == "circle" ? string.Format("opening_circle(半径={0})", p.OpenRadius) : string.Format("opening_rectangle1({0}x{0})", Math.Max(1, (int)Math.Round(p.OpenRadius))),
                    CountObjects(s.Opening));
                DisposeHObjects(s.Selected);
                s.Selected = s.Opening;
                s.Opening = null;
                return result;
            }
            if (def.Kind == TestStepKind.FillUp)
            {
                HObject filled;
                HOperatorSet.FillUp(s.Selected, out filled);
                DisposeHObjects(s.Selected);
                s.Selected = filled;
                result.Bitmap = RegionMaskBitmap(s.Selected, s.Width, s.Height);

                result.PixelData = ExtractSingleChannelPixelData(result.Bitmap);
                result.Log = string.Format("fill_up 完成，区域数量: {0}。", CountObjects(s.Selected));
                return result;
            }
            if (def.Kind == TestStepKind.RegionToBin)
            {
                int regionCount = CountObjects(s.Selected);
                s.BinImage = BinImageFromRegion(s.Selected, s.Image1, s.Width, s.Height);
                result.Bitmap = HObjectToBitmap(s.BinImage);

                result.PixelData = ExtractSingleChannelPixelData(result.Bitmap);
                result.Log = string.Format("region_to_bin 完成，生成 BinImage (图像 {0}x{1})。{2}",
                    s.Width[0].I, s.Height[0].I, regionCount == 0 ? "（警告：当前区域为空，BinImage 为全黑图）" : "");
                return result;
            }
            if (def.Kind == TestStepKind.ReadModel)
            {
                if (!File.Exists(p.ModelPath))
                {
                    throw new FileNotFoundException("模板文件不存在: " + p.ModelPath + "，请先到 [2. 创建模板] 界面生成模板。");
                }
                HOperatorSet.ReadShapeModel(p.ModelPath, out s.ModelID);
                HOperatorSet.GetShapeModelContours(out s.ModelContours, s.ModelID, 1);
                if (buildPreview)
                {
                    HTuple hm;
                    HObject refContours = null;
                    try
                    {
                        HOperatorSet.HomMat2dIdentity(out hm);
                        HOperatorSet.HomMat2dTranslate(hm, s.Height[0].I / 2.0, s.Width[0].I / 2.0, out hm);
                        HOperatorSet.AffineTransContourXld(s.ModelContours, out refContours, hm);
                        List<List<PointF>> refPts = ExtractXldPolylines(refContours);
                        result.Bitmap = HObjectToBitmap(s.Image);
                        result.PixelData = s.OriginalPixelData;
                        result.Bitmap = DrawOverlaysOnBitmap(result.Bitmap, refPts, null, null, Color.Lime, true, 0.4f);
                        result.Log = string.Format("已读取模板文件: {0}，提取模型轮廓并平移到图像中心展示（绿色细虚线），共 {1} 条轮廓。", p.ModelPath, refPts.Count);
                    }
                    finally
                    {
                        DisposeHObjects(refContours);
                    }
                }
                else
                {
                    result.Log = string.Format("已读取模板文件: {0}，共 {1} 条模型轮廓。", p.ModelPath, CountObjects(s.ModelContours));
                }
                return result;
            }
            if (def.Kind == TestStepKind.FindModel)
            {
                if (s.ModelContours == null)
                {
                    throw new Exception("模型尚未读取，请先执行读取形状模板步骤。");
                }
                HObject src;
                if (profile.FindSource == "bin")
                {
                    src = s.BinImage;
                }
                else if (profile.FindSource == "image_scaled")
                {
                    if (s.ScaledImage == null)
                    {
                        throw new Exception("缩放图像尚未生成，请先执行缩放图像步骤。");
                    }
                    src = s.ScaledImage;
                }
                else
                {
                    src = s.Image;
                }
                if (p.ScaleMin <= 0 || p.ScaleMax < p.ScaleMin)
                {
                    throw new Exception(string.Format("匹配尺度范围无效：ScaleMin={0}，ScaleMax={1}，必须满足 0 < ScaleMin <= ScaleMax。", p.ScaleMin, p.ScaleMax));
                }
                HOperatorSet.FindScaledShapeModel(
                    src,
                    s.ModelID,
                    new HTuple(p.AngleStartDeg).TupleRad(),
                    new HTuple(p.AngleExtentDeg).TupleRad(),
                    new HTuple(p.ScaleMin),
                    new HTuple(p.ScaleMax),
                    p.MinScore,
                    p.NumMatches,
                    p.MaxOverlap,
                    profile.FindSubPixel,
                    ParseNumLevelsTuple(p.NumLevels),
                    p.Greediness,
                    out s.Rows,
                    out s.Columns,
                    out s.Angles,
                    out s.Scales,
                    out s.Scores);
                s.Matches.Clear();
                int matchCount = (s.Scores != null) ? s.Scores.Length : 0;
                for (int i = 0; i < matchCount; i++)
                {
                    MatchItem item = new MatchItem();
                    item.Index = i + 1;
                    item.Row = s.Rows[i].D;
                    item.Col = s.Columns[i].D;
                    item.AngleRad = s.Angles[i].D;
                    item.AngleDeg = s.Angles[i].D * 180.0 / Math.PI;
                    item.Score = s.Scores[i].D;
                    item.Scale = (s.Scales != null && i < s.Scales.Length) ? s.Scales[i].D : 1.0;
                    s.Matches.Add(item);
                }
                if (buildPreview)
                {
                    bool useBinBase = profile.FindSource == "bin" && s.BinImage != null;
                    HObject displayBase = useBinBase ? (HObject)s.BinImage : s.Image;
                    result.Bitmap = HObjectToBitmap(displayBase);
                    result.PixelData = useBinBase ? ExtractSingleChannelPixelData(result.Bitmap) : s.OriginalPixelData;
                    result.Bitmap = DrawOverlaysOnBitmap(result.Bitmap, null, null, s.Matches, Color.Lime);
                }
                result.Log = string.Format("find_scaled_shape_model 完成（型号 {0}，搜索源: {1}），匹配数量: {2}{3}",
                    profile.Id, profile.FindSource, s.Matches.Count, s.Matches.Count == 0 ? "（警告：未找到满足 MinScore 的目标）" : "");
                return result;
            }
            if (def.Kind == TestStepKind.Affine)
            {
                s.AllContours.Clear();
                for (int i = 0; i < s.Matches.Count; i++)
                {
                    HTuple hm;
                    HObject tc = null;
                    try
                    {
                        double scale = (s.Scales != null && i < s.Scales.Length) ? s.Scales[i].D : 1.0;
                        HOperatorSet.HomMat2dIdentity(out hm);
                        HOperatorSet.HomMat2dRotate(hm, s.Angles[i], 0, 0, out hm);
                        HOperatorSet.HomMat2dScale(hm, scale, scale, 0, 0, out hm);
                        HOperatorSet.HomMat2dTranslate(hm, s.Rows[i], s.Columns[i], out hm);
                        HOperatorSet.AffineTransContourXld(s.ModelContours, out tc, hm);
                        s.AllContours.AddRange(ExtractXldPolylines(tc));
                    }
                    finally
                    {
                        DisposeHObjects(tc);
                    }
                }
                if (buildPreview)
                {
                    result.Bitmap = HObjectToBitmap(s.Image);
                    result.PixelData = s.OriginalPixelData;
                    result.Bitmap = DrawOverlaysOnBitmap(result.Bitmap, s.AllContours, null, null, Color.Lime);
                }
                result.Log = string.Format("hom_mat2d_identity/rotate/scale/translate + affine_trans_contour_xld 完成，转换后轮廓折线数: {0}", s.AllContours.Count);
                return result;
            }
            if (def.Kind == TestStepKind.Summary)
            {
                result.Bitmap = HObjectToBitmap(s.Image);
                result.PixelData = s.OriginalPixelData;
                result.Bitmap = DrawOverlaysOnBitmap(result.Bitmap, s.AllContours, null, s.Matches, Color.Lime);
                result.Log = s.Matches.Count == 0
                    ? "匹配失败：未找到满足条件的匹配目标。"
                    : string.Format("测试流程完成：匹配目标 {0} 个，绿色轮廓 {1} 条。", s.Matches.Count, s.AllContours.Count);
                result.Matches = new List<MatchItem>(s.Matches);
                result.Completed = true;
                return result;
            }
            throw new Exception("未知的测试步骤: " + step);
        }
    }
}
