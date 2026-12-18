// 主窗体（部分类）：创建模板页流程。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using HalconDotNet;

namespace HalconMatchingApp
{
    public partial class MainForm
    {
        // 根据当前型号配置生成创建步骤计划
        private List<CreateStepDef> GetCreateStepPlan()
        {
            ModelProfile mp = currentProfile != null ? currentProfile : ModelProfiles[0];
            List<CreateStepDef> plan = new List<CreateStepDef>();
            plan.Add(new CreateStepDef { Kind = CreateStepKind.ReadPreprocess, Name = "读取建模图像并预处理 (read_image + " + (mp.Preprocess == "gray" ? "rgb1_to_gray" : "decompose3") + ")" });
            plan.Add(new CreateStepDef { Kind = CreateStepKind.Threshold, Name = "阈值分割 (threshold)" });
            plan.Add(new CreateStepDef { Kind = CreateStepKind.SelectShape, Name = "区域筛选 (connection + select_shape)" });
            plan.Add(new CreateStepDef { Kind = CreateStepKind.RoiSelect, Name = "框选区域筛选 (gen_rectangle1 + intersection)" });
            plan.Add(new CreateStepDef { Kind = CreateStepKind.CloseRegion, Name = mp.CloseMode == "circle" ? "闭运算 (closing_circle)" : "闭运算 (closing_rectangle1)" });
            if (mp.HasOpening)
            {
                plan.Add(new CreateStepDef { Kind = CreateStepKind.OpenRegion, Name = mp.OpenMode == "circle" ? "开运算 (opening_circle)" : "开运算 (opening_rectangle1)" });
            }
            if (mp.FillUpCreate)
            {
                plan.Add(new CreateStepDef { Kind = CreateStepKind.FillUp, Name = "区域填充 (fill_up)" });
            }
            plan.Add(new CreateStepDef { Kind = CreateStepKind.RegionToBin, Name = "生成二值图 (region_to_bin)" });
            plan.Add(new CreateStepDef { Kind = CreateStepKind.ReduceDomain, Name = "裁剪模板域 (gen_rectangle1 + reduce_domain)" });
            plan.Add(new CreateStepDef { Kind = CreateStepKind.CreateModel, Name = "创建可缩放形状模板并保存 (create_scaled_shape_model + write_shape_model)" });
            return plan;
        }

        // 将创建步骤计划转换为名称数组
        private string[] GetCreateStepNames()
        {
            List<CreateStepDef> plan = GetCreateStepPlan();
            string[] names = new string[plan.Count];
            for (int i = 0; i < plan.Count; i++) names[i] = plan[i].Name;
            return names;
        }

        // 查找框选步骤在创建计划中的索引
        private int GetCreateRoiStepIndex()
        {
            List<CreateStepDef> plan = GetCreateStepPlan();
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan[i].Kind == CreateStepKind.RoiSelect) return i;
            }
            return 2;
        }

        // 重置创建会话并刷新步骤、画布与日志
        private void ResetCreateSessionInternal(bool clearLog, string logMessage)
        {
            if (createSession != null)
            {
                createSession.Dispose();
                createSession = null;
            }
            string[] stepNames = GetCreateStepNames();
            FillStepList(lstCreateSteps, stepNames);
            createRoiSelecting = false;
            ClearPictureBox(picCreateCanvas, ref createBitmap);
            createPixelData = null;
            if (lblCreatePixelInfo != null) lblCreatePixelInfo.Text = "像素值: -- | Row: -- Col: --";
            lblCreateStepInfo.Text = "步骤进度: 0/" + stepNames.Length;
            if (!string.IsNullOrEmpty(logMessage)) AppendLog(txtCreateLog, logMessage);
        }

        // 从界面控件读取并封装创建参数
        private CreateStepParams ReadCreateParams()
        {
            CreateStepParams p = new CreateStepParams();
            p.TrainImagePath = txtTrainImage.Text.Trim().Replace('\\', '/');
            p.ModelPath = txtCreateModelPath.Text.Trim().Replace('\\', '/');
            p.ThreshMin = (double)numCThreshMin.Value;
            p.ThreshMax = (double)numCThreshMax.Value;
            p.OpenRadius = (double)numCOpenRadius.Value;
            p.CloseRadius = (double)numCCloseRadius.Value;
            p.Row1 = (double)numCRoiRow1.Value;
            p.Col1 = (double)numCRoiCol1.Value;
            p.Row2 = (double)numCRoiRow2.Value;
            p.Col2 = (double)numCRoiCol2.Value;
            p.ProfileId = currentProfile != null ? currentProfile.Id : "1";
            p.ModelNumLevels = (int)numCModelLevels.Value;
            p.ModelAngleStartDeg = (double)numCModelAngleStart.Value;
            p.ModelAngleExtentDeg = (double)numCModelAngleExtent.Value;
            p.ModelScaleMin = (double)numCModelScaleMin.Value;
            p.ModelScaleMax = (double)numCModelScaleMax.Value;
            p.ModelMetric = cmbCModelMetric.SelectedItem != null ? cmbCModelMetric.SelectedItem.ToString() : "use_polarity";
            return p;
        }

        // 异步执行创建步骤，必要时重置会话
        private async Task RunCreateStepsAsync(int maxSteps)
        {
            if (isBusy) return;
            CreateStepParams p = ReadCreateParams();
            string[] stepNames = GetCreateStepNames();
            int roiIndex = GetCreateRoiStepIndex();
            string sig = p.Signature();
            if (createSession != null && createSession.Signature != sig)
            {
                if (createSession.CompletedSteps <= roiIndex && createSession.BaseSignature == p.SignatureWithoutRoi())
                {
                    createSession.Signature = sig;
                }
                else
                {
                    ResetCreateSessionInternal(false, "创建参数、型号或路径已变化，自动重置步骤。");
                }
            }
            if (createSession == null)
            {
                createSession = new CreateSession(sig, p.SignatureWithoutRoi());
                FillStepList(lstCreateSteps, stepNames);
            }
            if (createSession.CompletedSteps >= stepNames.Length)
            {
                ResetCreateSessionInternal(false, null);
                createSession = new CreateSession(sig, p.SignatureWithoutRoi());
                FillStepList(lstCreateSteps, stepNames);
            }
            if (maxSteps == 1 && createSession.CompletedSteps == roiIndex && !createRoiSelecting)
            {
                createRoiSelecting = true;
                SetStepTag(lstCreateSteps, stepNames, roiIndex, "[>]");
                SetCreateTitle(string.Format("步骤 {0}/{1} 框选区域：请在图像上拖动青色框选区域，完成后再次点击 [单步执行]。", roiIndex + 1, stepNames.Length), false);
                lblStatus.Text = "状态: 等待手动框选区域";
                if (picCreateCanvas != null) picCreateCanvas.Invalidate();
                return;
            }

            isBusy = true;
            UpdateButtonsEnabled();
            int ran = 0;
            Stopwatch totalSw = Stopwatch.StartNew();
            try
            {
                while (ran < maxSteps && createSession.CompletedSteps < stepNames.Length)
                {
                    int step = createSession.CompletedSteps;
                    SetStepTag(lstCreateSteps, stepNames, step, "[>]");
                    string runningTitle = string.Format("正在执行步骤 {0}/{1}: {2}", step + 1, stepNames.Length, stepNames[step]);
                    SetCreateTitle(runningTitle, false);
                    lblStatus.Text = "状态: 创建模板 - " + runningTitle;
                    CreateSession session = createSession;
                    Stopwatch stepSw = Stopwatch.StartNew();
                    StepResult r = await Task.Run(delegate { return ExecuteCreateStepCore(session, step, p, CancellationToken.None); });
                    stepSw.Stop();
                    createSession.CompletedSteps = step + 1;
                    SetStepTag(lstCreateSteps, stepNames, step, "[OK]", stepSw.ElapsedMilliseconds);
                    if (step == roiIndex) createRoiSelecting = false;
                    if (r.PixelData != null)
                    {
                        createPixelData = r.PixelData;
                    }
                    SetPictureBoxImage(picCreateCanvas, ref createBitmap, r.Bitmap);
                    SetCreateTitle(r.Title, false);
                    AppendLog(txtCreateLog, string.Format("{0}  (本步耗时: {1} ms)", r.Log, stepSw.ElapsedMilliseconds));
                    lblCreateStepInfo.Text = string.Format("步骤进度: {0}/{1}", createSession.CompletedSteps, stepNames.Length);
                    lblStatus.Text = string.Format("状态: 创建模板已完成步骤 {0}/{1}，本步耗时: {2} ms", createSession.CompletedSteps, stepNames.Length, stepSw.ElapsedMilliseconds);
                    if (createSession.CompletedSteps == roiIndex)
                    {
                        SetCreateTitle(string.Format("步骤 {0}/{1} 完成。点击 [单步执行] 进入 [步骤 {2}/{1} 框选区域]。", roiIndex, stepNames.Length, roiIndex + 1), false);
                    }
                    ran++;
                }
                totalSw.Stop();
                AppendLog(txtCreateLog, string.Format("创建模板执行结束，总耗时: {0} ms", totalSw.ElapsedMilliseconds));
                if (createSession != null && createSession.CompletedSteps >= stepNames.Length)
                {
                    lblStatus.Text = string.Format("状态: 创建模板流程全部完成，模板文件已保存。总耗时: {0} ms", totalSw.ElapsedMilliseconds);
                    AppendLog(txtCreateLog, string.Format("创建模板全部步骤完成，总耗时: {0} ms", totalSw.ElapsedMilliseconds));
                }
            }
            catch (Exception ex)
            {
                int failedStep = createSession != null ? createSession.CompletedSteps : 0;
                if (failedStep < stepNames.Length) SetStepTag(lstCreateSteps, stepNames, failedStep, "[!]");
                string msg = string.Format("步骤 {0} 执行失败: {1}", failedStep + 1, ex.Message);
                SetCreateTitle(msg, true);
                AppendLog(txtCreateLog, "[错误] " + msg);
                lblStatus.Text = "状态: 创建模板失败 - " + ex.Message;
            }
            finally
            {
                isBusy = false;
                UpdateButtonsEnabled();
            }
        }

        // 执行单个创建步骤的核心逻辑并返回结果
        private StepResult ExecuteCreateStepCore(CreateSession s, int step, CreateStepParams p, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ModelProfile profile = currentProfile != null ? currentProfile : ModelProfiles[0];
            List<CreateStepDef> plan = GetCreateStepPlan();
            if (step < 0 || step >= plan.Count) throw new Exception("未知的创建步骤: " + step);
            CreateStepDef def = plan[step];
            StepResult result = new StepResult();
            result.Title = string.Format("步骤 {0}/{1}：{2}", step + 1, plan.Count, def.Name);

            if (def.Kind == CreateStepKind.ReadPreprocess)
            {
                HOperatorSet.ReadImage(out s.Image, p.TrainImagePath);
                HTuple chs;
                HOperatorSet.CountChannels(s.Image, out chs);
                int channelCount = (chs != null && chs.Length > 0) ? chs[0].I : 0;
                DisposeHObjects(s.Image1, s.Image2, s.Image3);
                s.Image1 = null; s.Image2 = null; s.Image3 = null;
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
                result.Bitmap = HObjectToBitmap(s.Image);
                result.Log = string.Format("读取建模图像成功: {0}；型号: {1}；预处理: {2}；类型: {3}；尺寸: {4}x{5}；当前显示原图。",
                    p.TrainImagePath, profile.Id, profile.Preprocess == "gray" ? "灰度化(rgb1_to_gray)" : "通道拆分(decompose3)",
                    channelCount >= 3 ? "彩图(3通道)" : "灰度图(1通道)", s.Width[0].I, s.Height[0].I);
                return result;
            }
            if (def.Kind == CreateStepKind.Threshold)
            {
                HOperatorSet.Threshold(s.Image1, out s.Region, p.ThreshMin, p.ThreshMax);
                result.Bitmap = RegionMaskBitmap(s.Region, s.Width, s.Height);

                result.PixelData = ExtractSingleChannelPixelData(result.Bitmap);
                result.Log = string.Format("threshold({0}..{1}) 完成，白色区域为阈值分割结果。", p.ThreshMin, p.ThreshMax);
                return result;
            }
            if (def.Kind == CreateStepKind.SelectShape)
            {
                HOperatorSet.Connection(s.Region, out s.Connected);
                HOperatorSet.SelectShape(s.Connected, out s.Selected, BuildTuple(profile.SelectFeatures), "and", BuildTuple(profile.SelectMin), BuildTuple(profile.SelectMax));
                result.Bitmap = RegionMaskBitmap(s.Selected, s.Width, s.Height);

                result.PixelData = ExtractSingleChannelPixelData(result.Bitmap);
                List<string> rangeDesc = new List<string>();
                for (int i = 0; i < profile.SelectFeatures.Length; i++)
                {
                    rangeDesc.Add(profile.SelectFeatures[i] + "=" + profile.SelectMin[i].ToString("G", CultureInfo.InvariantCulture) + ".." + profile.SelectMax[i].ToString("G", CultureInfo.InvariantCulture));
                }
                result.Log = string.Format("connection + select_shape([{0}]) 完成，筛选后区域数量: {1}。",
                    string.Join(", ", rangeDesc.ToArray()), CountObjects(s.Selected));
                return result;
            }
            if (def.Kind == CreateStepKind.RoiSelect)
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
            if (def.Kind == CreateStepKind.CloseRegion)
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
                DisposeHObjects(s.Closing);
                s.Closing = closed;
                result.Bitmap = RegionMaskBitmap(s.Closing, s.Width, s.Height);

                result.PixelData = ExtractSingleChannelPixelData(result.Bitmap);
                result.Log = string.Format("{0} 完成，区域数量: {1}。",
                    profile.CloseMode == "circle" ? string.Format("closing_circle(半径={0})", p.CloseRadius) : string.Format("closing_rectangle1({0}x{0})", Math.Max(1, (int)Math.Round(p.CloseRadius))),
                    CountObjects(s.Closing));
                // 后续步骤统一使用 Selected 作为链路输入
                DisposeHObjects(s.Selected);
                s.Selected = s.Closing;
                s.Closing = null;
                return result;
            }
            if (def.Kind == CreateStepKind.OpenRegion)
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
            if (def.Kind == CreateStepKind.FillUp)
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
            if (def.Kind == CreateStepKind.RegionToBin)
            {
                int regionCount = CountObjects(s.Selected);
                s.BinImage = BinImageFromRegion(s.Selected, s.Image1, s.Width, s.Height);
                result.Bitmap = HObjectToBitmap(s.BinImage);

                result.PixelData = ExtractSingleChannelPixelData(result.Bitmap);
                result.Log = string.Format("region_to_bin 完成，生成 BinImage (图像 {0}x{1})。{2}",
                    s.Width[0].I, s.Height[0].I, regionCount == 0 ? "（警告：当前区域为空，BinImage 为全黑图）" : "");
                return result;
            }
            if (def.Kind == CreateStepKind.ReduceDomain)
            {
                HObject fullRect;
                HOperatorSet.GenRectangle1(out fullRect, 0, 0, 2.0 * s.Height[0].I, 2.0 * s.Width[0].I);
                DisposeHObjects(s.ModelRegion);
                s.ModelRegion = fullRect;
                HOperatorSet.ReduceDomain(s.BinImage, s.ModelRegion, out s.TemplateImage);
                result.Bitmap = HObjectToBitmap(s.BinImage);

                result.PixelData = ExtractSingleChannelPixelData(result.Bitmap);
                result.Log = "gen_rectangle1(全幅) + reduce_domain 完成，生成模板域 TemplateImage。";
                return result;
            }
            if (def.Kind == CreateStepKind.CreateModel)
            {
                HOperatorSet.SetSystem("border_shape_models", "false");
                HTuple angleStep = profile.ModelAngleStepAuto ? new HTuple("auto") : new HTuple(profile.ModelAngleStepRad);
                HTuple scaleStep = profile.ModelScaleStepAuto ? new HTuple("auto") : new HTuple(profile.ModelScaleStep);
                HTuple optimization;
                if (profile.ModelOptimizationAuto) optimization = new HTuple("auto");
                else optimization = BuildTuple(profile.ModelOptimization);
                if (p.ModelScaleMin <= 0 || p.ModelScaleMax < p.ModelScaleMin)
                {
                    throw new Exception(string.Format("模板尺度范围无效：ScaleMin={0}，ScaleMax={1}，必须满足 0 < ScaleMin <= ScaleMax。", p.ModelScaleMin, p.ModelScaleMax));
                }
                HOperatorSet.CreateScaledShapeModel(
                    s.TemplateImage,
                    new HTuple(p.ModelNumLevels),
                    new HTuple(p.ModelAngleStartDeg).TupleRad(),
                    new HTuple(p.ModelAngleExtentDeg).TupleRad(),
                    angleStep,
                    new HTuple(p.ModelScaleMin),
                    new HTuple(p.ModelScaleMax),
                    scaleStep,
                    optimization,
                    p.ModelMetric,
                    BuildTuple(profile.ModelContrast),
                    new HTuple(profile.ModelMinContrast),
                    out s.ModelID);
                string modelDir = Path.GetDirectoryName(p.ModelPath);
                if (!string.IsNullOrEmpty(modelDir) && !Directory.Exists(modelDir))
                {
                    Directory.CreateDirectory(modelDir);
                }
                HOperatorSet.WriteShapeModel(s.ModelID, p.ModelPath);
                HOperatorSet.GetShapeModelContours(out s.ModelContours, s.ModelID, 1);
                HOperatorSet.AreaCenter(s.ModelRegion, out s.AreaCenterVal, out s.RefRow, out s.RefCol);
                HOperatorSet.HomMat2dIdentity(out s.HomMat2D);
                HOperatorSet.HomMat2dTranslate(s.HomMat2D, s.RefRow, s.RefCol, out s.HomMat2D);
                HOperatorSet.AffineTransContourXld(s.ModelContours, out s.TransContours, s.HomMat2D);
                List<List<PointF>> points = ExtractXldPolylines(s.TransContours);
                result.Bitmap = HObjectToBitmap(s.BinImage);

                result.PixelData = ExtractSingleChannelPixelData(result.Bitmap);
                result.Bitmap = DrawOverlaysOnBitmap(result.Bitmap, points, null, null, Color.Lime);
                result.Log = string.Format("create_scaled_shape_model + write_shape_model 完成（型号 {0}）；模板已保存: {1}；绿色为模板模型轮廓。",
                    profile.Id, p.ModelPath);
                result.Completed = true;
                return result;
            }
            throw new Exception("未知的创建步骤: " + step);
        }
    }
}
