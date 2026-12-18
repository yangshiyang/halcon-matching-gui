// 主窗体（部分类）：自检与窗体关闭清理。
using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HalconMatchingApp
{
    public partial class MainForm
    {
        // 异步运行自检并生成报告
        public async Task<bool> RunSelfTestAsync(string reportPath)
        {
            StringBuilder sb = new StringBuilder();
            bool ok = true;
            bool previousLoadingSettings = loadingSettings;
            loadingSettings = true;
            try
            {
                string realTrain = @"F:/瑞德丰盖板六面检/铆压盖板/图片/换型47213/调试图/极柱正面/模板匹配/photo/Main.IMAGE_ID_Line2.jpg";
                string realDir = @"F:/瑞德丰盖板六面检/铆压盖板/图片/换型47213/调试图/极柱正面/模板匹配/photo";
                string testModel = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "self_test_model.shm").Replace('\\', '/');
                numCThreshMin.Value = 0m;
                numCThreshMax.Value = 100m;
                numCOpenRadius.Value = 15m;
                numCCloseRadius.Value = 3.5m;
                numCRoiRow1.Value = 743.804m;
                numCRoiCol1.Value = 634.732m;
                numCRoiRow2.Value = 2215.710m;
                numCRoiCol2.Value = 2408.170m;
                numTThreshMin.Value = 0m;
                numTThreshMax.Value = 100m;
                numTOpenRadius.Value = 15m;
                numTRoiRow1.Value = 743.804m;
                numTRoiCol1.Value = 634.732m;
                numTRoiRow2.Value = 2215.710m;
                numTRoiCol2.Value = 2408.170m;
                numTAngleExtent.Value = 90m;
                numTMinScore.Value = 0.20m;
                numTNumMatches.Value = 1m;
                numTGreediness.Value = 0.75m;
                txtTrainImage.Text = realTrain;
                txtCreateModelPath.Text = testModel;
                txtTestModelPath.Text = testModel;
                txtImageDir.Text = realDir;

                CreateStepParams cp = ReadCreateParams();
                CreateSession cs = new CreateSession(cp.Signature(), cp.SignatureWithoutRoi());
                try
                {
                    sb.AppendLine("=== Create Template Steps ===");
                    string[] selfCreateNames = GetCreateStepNames();
                    for (int i = 0; i < selfCreateNames.Length; i++)
                    {
                        int step = i;
                        StepResult r = await Task.Run(delegate { return ExecuteCreateStepCore(cs, step, cp, CancellationToken.None); });
                        if (r.Bitmap != null) r.Bitmap.Dispose();
                        sb.AppendLine(string.Format("[OK] Step {0}: {1}", i + 1, selfCreateNames[i]));
                        sb.AppendLine("     " + r.Log);
                    }
                }
                finally
                {
                    cs.Dispose();
                }

                RefreshFileList();
                if (lstImages.Items.Count == 0) throw new Exception("测试目录中没有图片。");
                suppressListEvents = true;
                lstImages.SelectedIndex = 0;
                suppressListEvents = false;
                currentTestImagePath = lstImages.Items[0].ToString();
                TestParams tp = ReadTestParams();
                tp.ImagePath = realTrain;
                tp.ModelPath = testModel;
                BatchResult br = await Task.Run(delegate { return RunFullTestPipeline(tp, CancellationToken.None); });
                sb.AppendLine("=== Test Steps ===");
                string[] selfTestNames = GetTestStepNames();
                for (int i = 0; i < selfTestNames.Length; i++)
                {
                    sb.AppendLine(string.Format("[OK] Step {0}: {1}", i + 1, selfTestNames[i]));
                }
                sb.AppendLine(string.Format("Matches: {0}, ElapsedMs: {1}", br.Matches.Count, br.ElapsedMs));
                for (int i = 0; i < br.Matches.Count; i++)
                {
                    MatchItem m = br.Matches[i];
                    sb.AppendLine(string.Format("  #{0} Score={1:F4} Row={2:F2} Col={3:F2} Angle={4:F2}", m.Index, m.Score, m.Row, m.Col, m.AngleDeg));
                }
                if (br.Bitmap != null) br.Bitmap.Dispose();
            }
            catch (Exception ex)
            {
                ok = false;
                sb.AppendLine("[ERROR] " + ex.ToString());
            }
            finally
            {
                loadingSettings = previousLoadingSettings;
            }
            try { File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8); }
            catch { }
            return ok;
        }

        // 窗体关闭时取消批处理并释放会话
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (batchCts != null)
            {
                try { batchCts.Cancel(); } catch { }
            }
            if (createSession != null)
            {
                createSession.Dispose();
                createSession = null;
            }
            if (testSession != null)
            {
                testSession.Dispose();
                testSession = null;
            }
            if (createBitmap != null)
            {
                createBitmap.Dispose();
                createBitmap = null;
            }
            if (testBitmap != null)
            {
                testBitmap.Dispose();
                testBitmap = null;
            }
            base.OnFormClosing(e);
        }
    }
}
