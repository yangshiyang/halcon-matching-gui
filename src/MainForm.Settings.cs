// 主窗体（部分类）：参数持久化与型号配置。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace HalconMatchingApp
{
    public partial class MainForm
    {
        // 双向同步两个模型路径文本框的内容
        private void BindModelPathSync()
        {
            txtCreateModelPath.TextChanged += delegate
            {
                if (syncingModelPaths) return;
                syncingModelPaths = true;
                txtTestModelPath.Text = txtCreateModelPath.Text;
                syncingModelPaths = false;
            };
            txtTestModelPath.TextChanged += delegate
            {
                if (syncingModelPaths) return;
                syncingModelPaths = true;
                txtCreateModelPath.Text = txtTestModelPath.Text;
                syncingModelPaths = false;
            };
            txtTestModelPath.Text = txtCreateModelPath.Text;
        }

        // 为各设置控件绑定自动保存事件处理
        private void AttachSettingsAutoSave()
        {
            EventHandler saveHandler = delegate { SaveSettings(); };
            txtTrainImage.TextChanged += saveHandler;
            txtImageDir.TextChanged += delegate
            {
                if (loadingSettings) return;
                if (currentProfile != null) currentProfile.TestImageDir = txtImageDir.Text.Trim().Replace('\\', '/');
                SaveSettings();
            };
            txtCreateModelPath.TextChanged += saveHandler;
            txtTestModelPath.TextChanged += saveHandler;

            EventHandler profileParamHandler = delegate
            {
                if (loadingSettings) return;
                UpdateCurrentProfileAllParams();
                SaveSettings();
            };
            if (cmbCModelMetric != null)
            {
                cmbCModelMetric.SelectedIndexChanged += profileParamHandler;
            }
            NumericUpDown[] numericControls = new NumericUpDown[]
            {
                numCThreshMin, numCThreshMax, numCOpenRadius, numCCloseRadius,
                numCModelLevels, numCModelAngleStart, numCModelAngleExtent, numCModelScaleMin, numCModelScaleMax,
                numCRoiRow1, numCRoiCol1, numCRoiRow2, numCRoiCol2,
                numTThreshMin, numTThreshMax, numTOpenRadius, numTCloseRadius,
                numTScaleImageMult, numTScaleImageAdd,
                numTRoiRow1, numTRoiCol1, numTRoiRow2, numTRoiCol2,
                numTAngleStart, numTAngleExtent, numTScaleMin, numTScaleMax,
                numTMinScore, numTNumMatches, numTMaxOverlap, numTNumLevels, numTGreediness
            };
            foreach (NumericUpDown ctrl in numericControls)
            {
                if (ctrl != null) ctrl.ValueChanged += profileParamHandler;
            }
        }

        // 将当前测试界面形状匹配参数同步回当前型号配置
        private void UpdateCurrentProfileTestShapeParams()
        {
            if (currentProfile == null || numTAngleStart == null) return;
            currentProfile.FindAngleStartDeg = (double)numTAngleStart.Value;
            currentProfile.FindAngleExtentDeg = (double)numTAngleExtent.Value;
            currentProfile.FindScaleMin = (double)numTScaleMin.Value;
            currentProfile.FindScaleMax = (double)numTScaleMax.Value;
            currentProfile.FindMinScore = (double)numTMinScore.Value;
            currentProfile.FindNumMatches = (int)numTNumMatches.Value;
            currentProfile.FindMaxOverlap = (double)numTMaxOverlap.Value;
            currentProfile.FindNumLevels = BuildNumLevelsParameter(currentProfile.FindNumLevels, (int)numTNumLevels.Value);
            currentProfile.FindGreediness = (double)numTGreediness.Value;
        }

        // 将测试和创建模块左侧所有参数同步回当前型号配置
        private void UpdateCurrentProfileAllParams()
        {
            if (currentProfile == null || numCThreshMin == null) return;
            ModelProfile mp = currentProfile;
            mp.CreateThreshMin = (double)numCThreshMin.Value;
            mp.CreateThreshMax = (double)numCThreshMax.Value;
            mp.CreateOpenRadius = (double)numCOpenRadius.Value;
            mp.CreateCloseRadius = (double)numCCloseRadius.Value;
            mp.ModelNumLevels = (int)numCModelLevels.Value;
            mp.ModelAngleStartDeg = (double)numCModelAngleStart.Value;
            mp.ModelAngleExtentDeg = (double)numCModelAngleExtent.Value;
            mp.ModelScaleMin = (double)numCModelScaleMin.Value;
            mp.ModelScaleMax = (double)numCModelScaleMax.Value;
            mp.ModelMetric = cmbCModelMetric.SelectedItem != null ? cmbCModelMetric.SelectedItem.ToString() : "use_polarity";
            mp.TestThreshMin = (double)numTThreshMin.Value;
            mp.TestThreshMax = (double)numTThreshMax.Value;
            mp.TestOpenRadius = (double)numTOpenRadius.Value;
            mp.TestCloseRadius = (double)numTCloseRadius.Value;
            mp.ScaleImageAdd = (double)numTScaleImageAdd.Value;
            if (mp.ScaleImageMult > 0) mp.ScaleImageMult = (double)numTScaleImageMult.Value;
            UpdateCurrentProfileTestShapeParams();
        }

        // 解析配置文件中的浮点数设置
        private static double? ParseDoubleSetting(Dictionary<string, string> map, string key)
        {
            string value;
            if (!map.TryGetValue(key, out value) || string.IsNullOrEmpty(value)) return null;
            double result;
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result)) return result;
            return null;
        }

        // 清理设置值中的换行符并处理空值
        private static string CleanSettingValue(string value)
        {
            if (value == null) return "";
            return value.Replace("\r", " ").Replace("\n", " ");
        }

        // 打开设置窗口并在主题变化后立即刷新界面
        private void OpenSettingsDialog()
        {
            using (SettingsForm dlg = new SettingsForm())
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (dlg.SelectedTheme == ThemeManager.CurrentTheme) return;
                ThemeManager.CurrentTheme = dlg.SelectedTheme;
                ThemeManager.ApplyTheme(this);
                ShowPage(currentPage);
                SaveSettings();
            }
        }

        // 将当前界面设置写入配置文件
        private void SaveSettings()
        {
            if (loadingSettings || string.IsNullOrEmpty(settingsPath) || txtTrainImage == null) return;
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Version=1");
                sb.AppendLine("Theme=" + (ThemeManager.CurrentTheme == AppTheme.Dark ? "Dark" : "Light"));
                sb.AppendLine("ModelId=" + (currentProfile != null ? currentProfile.Id : "1"));
                for (int i = 0; i < ModelProfiles.Length; i++)
                {
                    string id = ModelProfiles[i].Id;
                    sb.AppendLine("ModelName" + id + "=" + CleanSettingValue(ModelProfiles[i].DisplayName));
                    sb.AppendLine("TestImageDir" + id + "=" + CleanSettingValue(ModelProfiles[i].TestImageDir));
                    sb.AppendLine("ModelFindAngleStart" + id + "=" + ValueFormatter.Format(ModelProfiles[i].FindAngleStartDeg));
                    sb.AppendLine("ModelFindAngleExtent" + id + "=" + ValueFormatter.Format(ModelProfiles[i].FindAngleExtentDeg));
                    sb.AppendLine("ModelFindScaleMin" + id + "=" + ValueFormatter.Format(ModelProfiles[i].FindScaleMin));
                    sb.AppendLine("ModelFindScaleMax" + id + "=" + ValueFormatter.Format(ModelProfiles[i].FindScaleMax));
                    sb.AppendLine("ModelFindMinScore" + id + "=" + ValueFormatter.Format(ModelProfiles[i].FindMinScore));
                    sb.AppendLine("ModelFindNumMatches" + id + "=" + ModelProfiles[i].FindNumMatches.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("ModelFindMaxOverlap" + id + "=" + ValueFormatter.Format(ModelProfiles[i].FindMaxOverlap));
                    sb.AppendLine("ModelFindNumLevels" + id + "=" + CleanSettingValue(ModelProfiles[i].FindNumLevels));
                    sb.AppendLine("ModelFindGreediness" + id + "=" + ValueFormatter.Format(ModelProfiles[i].FindGreediness));
                    sb.AppendLine("ModelCreateThreshMin" + id + "=" + ValueFormatter.Format(ModelProfiles[i].CreateThreshMin));
                    sb.AppendLine("ModelCreateThreshMax" + id + "=" + ValueFormatter.Format(ModelProfiles[i].CreateThreshMax));
                    sb.AppendLine("ModelCreateOpenRadius" + id + "=" + ValueFormatter.Format(ModelProfiles[i].CreateOpenRadius));
                    sb.AppendLine("ModelCreateCloseRadius" + id + "=" + ValueFormatter.Format(ModelProfiles[i].CreateCloseRadius));
                    sb.AppendLine("ModelCreateNumLevels" + id + "=" + ModelProfiles[i].ModelNumLevels.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("ModelCreateAngleStart" + id + "=" + ValueFormatter.Format(ModelProfiles[i].ModelAngleStartDeg));
                    sb.AppendLine("ModelCreateAngleExtent" + id + "=" + ValueFormatter.Format(ModelProfiles[i].ModelAngleExtentDeg));
                    sb.AppendLine("ModelCreateScaleMin" + id + "=" + ValueFormatter.Format(ModelProfiles[i].ModelScaleMin));
                    sb.AppendLine("ModelCreateScaleMax" + id + "=" + ValueFormatter.Format(ModelProfiles[i].ModelScaleMax));
                    sb.AppendLine("ModelCreateMetric" + id + "=" + CleanSettingValue(ModelProfiles[i].ModelMetric));
                    sb.AppendLine("ModelTestThreshMin" + id + "=" + ValueFormatter.Format(ModelProfiles[i].TestThreshMin));
                    sb.AppendLine("ModelTestThreshMax" + id + "=" + ValueFormatter.Format(ModelProfiles[i].TestThreshMax));
                    sb.AppendLine("ModelTestOpenRadius" + id + "=" + ValueFormatter.Format(ModelProfiles[i].TestOpenRadius));
                    sb.AppendLine("ModelTestCloseRadius" + id + "=" + ValueFormatter.Format(ModelProfiles[i].TestCloseRadius));
                    sb.AppendLine("ModelTestScaleImageMult" + id + "=" + ValueFormatter.Format(ModelProfiles[i].ScaleImageMult));
                    sb.AppendLine("ModelTestScaleImageAdd" + id + "=" + ValueFormatter.Format(ModelProfiles[i].ScaleImageAdd));
                }
                sb.AppendLine("TrainImagePath=" + CleanSettingValue(txtTrainImage.Text));
                sb.AppendLine("ModelPath=" + CleanSettingValue(txtCreateModelPath.Text));
                sb.AppendLine("ImageDir=" + CleanSettingValue(txtImageDir.Text));
                sb.AppendLine("BatchKeyword=" + (cmbBatchKeyword != null && cmbBatchKeyword.SelectedItem != null ? cmbBatchKeyword.SelectedItem.ToString() : "全部"));
                sb.AppendLine("SelectedTestImage=" + CleanSettingValue(currentTestImagePath));

                sb.AppendLine("CreateThreshMin=" + numCThreshMin.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CreateThreshMax=" + numCThreshMax.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CreateOpenRadius=" + numCOpenRadius.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CreateCloseRadius=" + numCCloseRadius.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CreateModelNumLevels=" + numCModelLevels.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CreateModelAngleStart=" + numCModelAngleStart.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CreateModelAngleExtent=" + numCModelAngleExtent.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CreateModelScaleMin=" + numCModelScaleMin.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CreateModelScaleMax=" + numCModelScaleMax.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CreateModelMetric=" + (cmbCModelMetric.SelectedItem != null ? cmbCModelMetric.SelectedItem.ToString() : "use_polarity"));
                sb.AppendLine("CreateRoiRow1=" + numCRoiRow1.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CreateRoiCol1=" + numCRoiCol1.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CreateRoiRow2=" + numCRoiRow2.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CreateRoiCol2=" + numCRoiCol2.Value.ToString(CultureInfo.InvariantCulture));

                sb.AppendLine("TestThreshMin=" + numTThreshMin.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestThreshMax=" + numTThreshMax.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestOpenRadius=" + numTOpenRadius.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestCloseRadius=" + numTCloseRadius.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestScaleImageMult=" + numTScaleImageMult.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestScaleImageAdd=" + numTScaleImageAdd.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestRoiRow1=" + numTRoiRow1.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestRoiCol1=" + numTRoiCol1.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestRoiRow2=" + numTRoiRow2.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestRoiCol2=" + numTRoiCol2.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestAngleStart=" + numTAngleStart.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestAngleExtent=" + numTAngleExtent.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestScaleMin=" + numTScaleMin.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestScaleMax=" + numTScaleMax.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestMinScore=" + numTMinScore.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestNumMatches=" + numTNumMatches.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestMaxOverlap=" + numTMaxOverlap.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestNumLevels=" + numTNumLevels.Value.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TestGreediness=" + numTGreediness.Value.ToString(CultureInfo.InvariantCulture));

                File.WriteAllText(settingsPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        // 从设置表读取文本并填入文本框
        private static void ApplySettingText(Dictionary<string, string> map, string key, TextBox box)
        {
            string value;
            if (map.TryGetValue(key, out value)) box.Text = value;
        }

        // 读取数值设置，限幅后填入数字控件
        private static void ApplySettingNumber(Dictionary<string, string> map, string key, NumericUpDown ctrl)
        {
            string text;
            if (!map.TryGetValue(key, out text)) return;
            decimal value;
            if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value)) return;
            if (value < ctrl.Minimum) value = ctrl.Minimum;
            if (value > ctrl.Maximum) value = ctrl.Maximum;
            ctrl.Value = value;
        }

        // 从配置文件加载各项设置到界面
        private void LoadSettings()
        {
            loadingSettings = true;
            try
            {
                if (!File.Exists(settingsPath))
                {
                    createRoi = ReadRoiControls(numCRoiRow1, numCRoiCol1, numCRoiRow2, numCRoiCol2);
                    testRoi = ReadRoiControls(numTRoiRow1, numTRoiCol1, numTRoiRow2, numTRoiCol2);
                    return;
                }
                Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string[] lines = File.ReadAllLines(settingsPath, Encoding.UTF8);
                foreach (string line in lines)
                {
                    if (string.IsNullOrEmpty(line)) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1);
                    map[key] = value;
                }

                string themeValue;
                if (map.TryGetValue("Theme", out themeValue) && string.Equals(themeValue, "Light", StringComparison.OrdinalIgnoreCase))
                {
                    ThemeManager.CurrentTheme = AppTheme.Light;
                }
                else
                {
                    ThemeManager.CurrentTheme = AppTheme.Dark;
                }

                string modelIdValue;
                if (map.TryGetValue("ModelId", out modelIdValue) && !string.IsNullOrEmpty(modelIdValue))
                {
                    pendingModelId = modelIdValue.Trim();
                }
                for (int i = 0; i < ModelProfiles.Length; i++)
                {
                    string savedName;
                    if (map.TryGetValue("ModelName" + ModelProfiles[i].Id, out savedName) && !string.IsNullOrEmpty(savedName))
                    {
                        ModelProfiles[i].DisplayName = savedName.Trim();
                    }
                    string savedDir;
                    if (map.TryGetValue("TestImageDir" + ModelProfiles[i].Id, out savedDir) && !string.IsNullOrEmpty(savedDir))
                    {
                        ModelProfiles[i].TestImageDir = savedDir.Trim();
                    }
                    string id = ModelProfiles[i].Id;
                    double? d;
                    d = ParseDoubleSetting(map, "ModelFindAngleStart" + id); if (d.HasValue) ModelProfiles[i].FindAngleStartDeg = d.Value;
                    d = ParseDoubleSetting(map, "ModelFindAngleExtent" + id); if (d.HasValue) ModelProfiles[i].FindAngleExtentDeg = d.Value;
                    d = ParseDoubleSetting(map, "ModelFindScaleMin" + id); if (d.HasValue) ModelProfiles[i].FindScaleMin = d.Value;
                    d = ParseDoubleSetting(map, "ModelFindScaleMax" + id); if (d.HasValue) ModelProfiles[i].FindScaleMax = d.Value;
                    d = ParseDoubleSetting(map, "ModelFindMinScore" + id); if (d.HasValue) ModelProfiles[i].FindMinScore = d.Value;
                    d = ParseDoubleSetting(map, "ModelFindNumMatches" + id); if (d.HasValue) ModelProfiles[i].FindNumMatches = (int)Math.Round(d.Value);
                    d = ParseDoubleSetting(map, "ModelFindMaxOverlap" + id); if (d.HasValue) ModelProfiles[i].FindMaxOverlap = d.Value;
                    d = ParseDoubleSetting(map, "ModelFindGreediness" + id); if (d.HasValue) ModelProfiles[i].FindGreediness = d.Value;
                    string savedLevels;
                    if (map.TryGetValue("ModelFindNumLevels" + id, out savedLevels) && !string.IsNullOrEmpty(savedLevels))
                    {
                        ModelProfiles[i].FindNumLevels = savedLevels.Trim();
                    }
                    d = ParseDoubleSetting(map, "ModelCreateThreshMin" + id); if (d.HasValue) ModelProfiles[i].CreateThreshMin = d.Value;
                    d = ParseDoubleSetting(map, "ModelCreateThreshMax" + id); if (d.HasValue) ModelProfiles[i].CreateThreshMax = d.Value;
                    d = ParseDoubleSetting(map, "ModelCreateOpenRadius" + id); if (d.HasValue) ModelProfiles[i].CreateOpenRadius = d.Value;
                    d = ParseDoubleSetting(map, "ModelCreateCloseRadius" + id); if (d.HasValue) ModelProfiles[i].CreateCloseRadius = d.Value;
                    d = ParseDoubleSetting(map, "ModelCreateNumLevels" + id); if (d.HasValue) ModelProfiles[i].ModelNumLevels = (int)Math.Round(d.Value);
                    d = ParseDoubleSetting(map, "ModelCreateAngleStart" + id); if (d.HasValue) ModelProfiles[i].ModelAngleStartDeg = d.Value;
                    d = ParseDoubleSetting(map, "ModelCreateAngleExtent" + id); if (d.HasValue) ModelProfiles[i].ModelAngleExtentDeg = d.Value;
                    d = ParseDoubleSetting(map, "ModelCreateScaleMin" + id); if (d.HasValue) ModelProfiles[i].ModelScaleMin = d.Value;
                    d = ParseDoubleSetting(map, "ModelCreateScaleMax" + id); if (d.HasValue) ModelProfiles[i].ModelScaleMax = d.Value;
                    string savedMetric;
                    if (map.TryGetValue("ModelCreateMetric" + id, out savedMetric) && !string.IsNullOrEmpty(savedMetric))
                    {
                        ModelProfiles[i].ModelMetric = savedMetric.Trim();
                    }
                    d = ParseDoubleSetting(map, "ModelTestThreshMin" + id); if (d.HasValue) ModelProfiles[i].TestThreshMin = d.Value;
                    d = ParseDoubleSetting(map, "ModelTestThreshMax" + id); if (d.HasValue) ModelProfiles[i].TestThreshMax = d.Value;
                    d = ParseDoubleSetting(map, "ModelTestOpenRadius" + id); if (d.HasValue) ModelProfiles[i].TestOpenRadius = d.Value;
                    d = ParseDoubleSetting(map, "ModelTestCloseRadius" + id); if (d.HasValue) ModelProfiles[i].TestCloseRadius = d.Value;
                    d = ParseDoubleSetting(map, "ModelTestScaleImageMult" + id); if (d.HasValue) ModelProfiles[i].ScaleImageMult = d.Value;
                    d = ParseDoubleSetting(map, "ModelTestScaleImageAdd" + id); if (d.HasValue) ModelProfiles[i].ScaleImageAdd = d.Value;
                }
                ApplySettingText(map, "TrainImagePath", txtTrainImage);
                ApplySettingText(map, "ModelPath", txtCreateModelPath);
                ApplySettingText(map, "ModelPath", txtTestModelPath);
                ApplySettingText(map, "ImageDir", txtImageDir);
                string batchKeywordValue;
                if (cmbBatchKeyword != null && map.TryGetValue("BatchKeyword", out batchKeywordValue) && !string.IsNullOrEmpty(batchKeywordValue))
                {
                    for (int i = 0; i < cmbBatchKeyword.Items.Count; i++)
                    {
                        if (string.Equals(cmbBatchKeyword.Items[i].ToString(), batchKeywordValue, StringComparison.Ordinal))
                        {
                            cmbBatchKeyword.SelectedIndex = i;
                            break;
                        }
                    }
                }
                string selectedImage;
                if (map.TryGetValue("SelectedTestImage", out selectedImage))
                {
                    pendingSelectedTestImage = selectedImage;
                }

                ApplySettingNumber(map, "CreateThreshMin", numCThreshMin);
                ApplySettingNumber(map, "CreateThreshMax", numCThreshMax);
                ApplySettingNumber(map, "CreateOpenRadius", numCOpenRadius);
                ApplySettingNumber(map, "CreateCloseRadius", numCCloseRadius);
                ApplySettingNumber(map, "CreateModelNumLevels", numCModelLevels);
                ApplySettingNumber(map, "CreateModelAngleStart", numCModelAngleStart);
                ApplySettingNumber(map, "CreateModelAngleExtent", numCModelAngleExtent);
                ApplySettingNumber(map, "CreateModelScaleMin", numCModelScaleMin);
                ApplySettingNumber(map, "CreateModelScaleMax", numCModelScaleMax);
                string metricValue;
                if (map.TryGetValue("CreateModelMetric", out metricValue))
                {
                    for (int i = 0; i < cmbCModelMetric.Items.Count; i++)
                    {
                        if (string.Equals(cmbCModelMetric.Items[i].ToString(), metricValue, StringComparison.OrdinalIgnoreCase))
                        {
                            cmbCModelMetric.SelectedIndex = i;
                            break;
                        }
                    }
                }
                ApplySettingNumber(map, "CreateRoiRow1", numCRoiRow1);
                ApplySettingNumber(map, "CreateRoiCol1", numCRoiCol1);
                ApplySettingNumber(map, "CreateRoiRow2", numCRoiRow2);
                ApplySettingNumber(map, "CreateRoiCol2", numCRoiCol2);

                ApplySettingNumber(map, "TestThreshMin", numTThreshMin);
                ApplySettingNumber(map, "TestThreshMax", numTThreshMax);
                ApplySettingNumber(map, "TestOpenRadius", numTOpenRadius);
                ApplySettingNumber(map, "TestCloseRadius", numTCloseRadius);
                ApplySettingNumber(map, "TestScaleImageMult", numTScaleImageMult);
                ApplySettingNumber(map, "TestScaleImageAdd", numTScaleImageAdd);
                ApplySettingNumber(map, "TestRoiRow1", numTRoiRow1);
                ApplySettingNumber(map, "TestRoiCol1", numTRoiCol1);
                ApplySettingNumber(map, "TestRoiRow2", numTRoiRow2);
                ApplySettingNumber(map, "TestRoiCol2", numTRoiCol2);
                ApplySettingNumber(map, "TestAngleStart", numTAngleStart);
                ApplySettingNumber(map, "TestAngleExtent", numTAngleExtent);
                ApplySettingNumber(map, "TestScaleMin", numTScaleMin);
                ApplySettingNumber(map, "TestScaleMax", numTScaleMax);
                ApplySettingNumber(map, "TestMinScore", numTMinScore);
                ApplySettingNumber(map, "TestNumMatches", numTNumMatches);
                ApplySettingNumber(map, "TestMaxOverlap", numTMaxOverlap);
                string numLevelsValue;
                if (map.TryGetValue("TestNumLevels", out numLevelsValue) && !string.IsNullOrEmpty(numLevelsValue))
                {
                    string firstPart = numLevelsValue.Split(',')[0].Trim();
                    decimal parsedLevels;
                    if (decimal.TryParse(firstPart, NumberStyles.Number, CultureInfo.InvariantCulture, out parsedLevels))
                    {
                        SetNumValue(numTNumLevels, (double)parsedLevels);
                    }
                }
                ApplySettingNumber(map, "TestGreediness", numTGreediness);

                createRoi = ReadRoiControls(numCRoiRow1, numCRoiCol1, numCRoiRow2, numCRoiCol2);
                testRoi = ReadRoiControls(numTRoiRow1, numTRoiCol1, numTRoiRow2, numTRoiCol2);
            }
            catch (Exception ex)
            {
                AppendLog(txtTestLog, "[警告] 加载设置失败: " + ex.Message);
            }
            finally
            {
                loadingSettings = false;
            }
        }

        // 构建全部型号的配置数组
        private static ModelProfile[] BuildModelProfiles()
        {
            return new ModelProfile[]
            {
                BuildModel1LanmoProfile(),
                BuildModel2FrontCuProfile(),
                BuildModel3FrontAlProfile(),
                BuildModel4BackAlProfile(),
                BuildModel5BackCuProfile()
            };
        }

        // 从下拉项文本中提取型号 ID
        private static string GetModelIdFromComboItem(string item)
        {
            if (string.IsNullOrEmpty(item)) return null;
            int idx = item.IndexOf(" - ");
            if (idx > 0) return item.Substring(0, idx).Trim();
            int sp = item.IndexOf(' ');
            if (sp > 0) return item.Substring(0, sp).Trim();
            return item.Trim();
        }

        // 重新填充型号下拉列表并保持选中项
        private void RefreshModelComboItems()
        {
            if (cmbCreateModel == null) return;
            string selectedId = currentProfile != null ? currentProfile.Id : "1";
            syncingModelCombo = true;
            cmbCreateModel.BeginUpdate();
            cmbCreateModel.Items.Clear();
            int selectedIndex = 0;
            for (int i = 0; i < ModelProfiles.Length; i++)
            {
                cmbCreateModel.Items.Add(ModelProfiles[i].Id + " - " + ModelProfiles[i].DisplayName);
                if (ModelProfiles[i].Id == selectedId) selectedIndex = i;
            }
            if (cmbCreateModel.Items.Count > 0) cmbCreateModel.SelectedIndex = selectedIndex;
            cmbCreateModel.EndUpdate();
            syncingModelCombo = false;
        }

        // 弹出对话框获取用户输入的文本
        private string PromptInput(string title, string prompt, string defaultValue)
        {
            using (Form dlg = new Form())
            {
                dlg.Text = title;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MinimizeBox = false;
                dlg.MaximizeBox = false;
                dlg.ClientSize = new Size(380, 126);
                dlg.Font = Font;
                Label lbl = new Label
                {
                    Text = prompt,
                    Location = new Point(12, 12),
                    Size = new Size(356, 24)
                };
                TextBox txt = new TextBox
                {
                    Text = defaultValue ?? "",
                    Location = new Point(12, 42),
                    Size = new Size(356, 24)
                };
                Button ok = new Button
                {
                    Text = "确定",
                    DialogResult = DialogResult.OK,
                    Location = new Point(196, 82),
                    Size = new Size(80, 28)
                };
                Button cancel = new Button
                {
                    Text = "取消",
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(288, 82),
                    Size = new Size(80, 28)
                };
                dlg.Controls.Add(lbl);
                dlg.Controls.Add(txt);
                dlg.Controls.Add(ok);
                dlg.Controls.Add(cancel);
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;
                if (dlg.ShowDialog(this) == DialogResult.OK) return txt.Text;
                return null;
            }
        }

        // 弹窗修改当前型号名称并保存
        private void RenameCurrentModel()
        {
            if (currentProfile == null) return;
            string newName = PromptInput("修改型号名称", "请输入型号 " + currentProfile.Id + " 的名称:", currentProfile.DisplayName);
            if (string.IsNullOrEmpty(newName)) return;
            newName = newName.Trim();
            if (newName.Length == 0) return;
            currentProfile.DisplayName = newName;
            RefreshModelComboItems();
            SaveSettings();
            AppendLog(txtCreateLog, string.Format("型号 {0} 名称已修改为: {1}", currentProfile.Id, currentProfile.DisplayName));
            AppendLog(txtTestLog, string.Format("型号 {0} 名称已修改为: {1}", currentProfile.Id, currentProfile.DisplayName));
        }

        // 按ID查找模型配置，缺失时返回默认项
        private ModelProfile FindModelProfile(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < ModelProfiles.Length; i++)
                {
                    if (ModelProfiles[i].Id == id) return ModelProfiles[i];
                }
            }
            return ModelProfiles[0];
        }

        // 设置数值控件值并限制在最小最大范围内
        private void SetNumValue(NumericUpDown ctrl, double value)
        {
            if (ctrl == null) return;
            decimal d = (decimal)value;
            if (d < ctrl.Minimum) d = ctrl.Minimum;
            if (d > ctrl.Maximum) d = ctrl.Maximum;
            ctrl.Value = d;
        }

        // 将模型配置应用到界面控件并避免触发保存
        private void ApplyModelProfileToUi(ModelProfile profile)
        {
            bool prevLoading = loadingSettings;
            loadingSettings = true;
            try
            {
                txtTrainImage.Text = profile.TrainImagePath;
                txtCreateModelPath.Text = profile.ModelPath;
                txtTestModelPath.Text = profile.ModelPath;
                txtImageDir.Text = profile.TestImageDir;

                SetNumValue(numCThreshMin, profile.CreateThreshMin);
                SetNumValue(numCThreshMax, profile.CreateThreshMax);
                SetNumValue(numCCloseRadius, profile.CreateCloseRadius);
                SetNumValue(numCOpenRadius, profile.CreateOpenRadius);
                SetNumValue(numCModelLevels, profile.ModelNumLevels);
                SetNumValue(numCModelAngleStart, profile.ModelAngleStartDeg);
                SetNumValue(numCModelAngleExtent, profile.ModelAngleExtentDeg);
                SetNumValue(numCModelScaleMin, profile.ModelScaleMin);
                SetNumValue(numCModelScaleMax, profile.ModelScaleMax);
                if (cmbCModelMetric != null)
                {
                    bool metricFound = false;
                    for (int i = 0; i < cmbCModelMetric.Items.Count; i++)
                    {
                        if (string.Equals(cmbCModelMetric.Items[i].ToString(), profile.ModelMetric, StringComparison.OrdinalIgnoreCase))
                        {
                            cmbCModelMetric.SelectedIndex = i;
                            metricFound = true;
                            break;
                        }
                    }
                    if (!metricFound) cmbCModelMetric.SelectedIndex = 0;
                }
                SetNumValue(numTThreshMin, profile.TestThreshMin);
                SetNumValue(numTThreshMax, profile.TestThreshMax);
                SetNumValue(numTOpenRadius, profile.TestOpenRadius);
                SetNumValue(numTCloseRadius, profile.TestCloseRadius);
                SetNumValue(numTScaleImageMult, profile.ScaleImageMult > 0 ? profile.ScaleImageMult : 1);
                SetNumValue(numTScaleImageAdd, profile.ScaleImageMult > 0 ? profile.ScaleImageAdd : 0);
                if (grpTestScaleImage != null)
                {
                    grpTestScaleImage.Visible = profile.ScaleImageMult > 0;
                    if (grpTestScaleImage.Parent != null) grpTestScaleImage.Parent.PerformLayout();
                }

                numCRoiRow1.Value = 0m; numCRoiCol1.Value = 0m; numCRoiRow2.Value = 20000m; numCRoiCol2.Value = 20000m;
                numTRoiRow1.Value = 0m; numTRoiCol1.Value = 0m; numTRoiRow2.Value = 20000m; numTRoiCol2.Value = 20000m;
                createRoi = ReadRoiControls(numCRoiRow1, numCRoiCol1, numCRoiRow2, numCRoiCol2);
                testRoi = ReadRoiControls(numTRoiRow1, numTRoiCol1, numTRoiRow2, numTRoiCol2);

                SetNumValue(numTAngleStart, profile.FindAngleStartDeg);
                SetNumValue(numTAngleExtent, profile.FindAngleExtentDeg);
                SetNumValue(numTScaleMin, profile.FindScaleMin);
                SetNumValue(numTScaleMax, profile.FindScaleMax);
                SetNumValue(numTMinScore, profile.FindMinScore);
                SetNumValue(numTNumMatches, profile.FindNumMatches);
                SetNumValue(numTMaxOverlap, profile.FindMaxOverlap);
                SetNumValue(numTNumLevels, ParseNumLevelsUpper(profile.FindNumLevels));
                SetNumValue(numTGreediness, profile.FindGreediness);
            }
            finally
            {
                loadingSettings = prevLoading;
            }
            RefreshFileList();
        }

        // 切换模型配置并重置训练与测试步骤列表
        private void SelectModelProfile(string id, bool applyDefaults, bool save)
        {
            ModelProfile profile = FindModelProfile(id);
            currentProfile = profile;
            RefreshModelComboItems();

            if (applyDefaults) ApplyModelProfileToUi(profile);

            string[] createNames = GetCreateStepNames();
            string[] testNames = GetTestStepNames();
            ResetCreateSessionInternal(false, null);
            ResetTestSessionInternal(false, null);
            FillStepList(lstCreateSteps, createNames);
            FillStepList(lstTestSteps, testNames);
            lblCreateStepInfo.Text = "步骤进度: 0/" + createNames.Length;
            lblTestStepInfo.Text = "步骤进度: 0/" + testNames.Length;
            if (save) SaveSettings();
            AppendLog(txtCreateLog, string.Format("已切换型号 {0}: {1}，来源: {2}", profile.Id, profile.DisplayName, profile.SourceFile));
            AppendLog(txtTestLog, string.Format("已切换型号 {0}: {1}，来源: {2}", profile.Id, profile.DisplayName, profile.SourceFile));
        }
    }
}
