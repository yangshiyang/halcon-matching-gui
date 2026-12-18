using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using HalconDotNet;

namespace HalconMatchingApp
{
    public partial class MainForm : Form
    {
        private static readonly string[] CreateStepNames = new string[]
        {
            "读取建模图像并通道分解 (read_image + decompose3)",
            "阈值分割 (get_image_size + threshold)",
            "框选区域筛选 (connection + gen_rectangle1 + intersection)",
            "开运算 (opening_circle)",
            "闭运算 (closing_circle)",
            "生成二值图 (region_to_bin)",
            "按框选区域裁剪模板域 (gen_rectangle1 + reduce_domain)",
            "创建形状模板并保存 (create_shape_model + write_shape_model)"
        };

        private static readonly string[] TestStepNames = new string[]
        {
            "读取测试图并通道分解 (read_image + decompose3)",
            "阈值分割 (get_image_size + threshold)",
            "框选区域筛选 (connection + gen_rectangle1 + intersection)",
            "开运算 (opening_circle)",
            "生成二值图 (region_to_bin)",
            "读取形状模板并提取轮廓 (read_shape_model + get_shape_model_contours)",
            "形状匹配定位 (find_shape_model)",
            "仿射变换匹配轮廓 (hom_mat2d_* + affine_trans_contour_xld)",
            "汇总显示与结果输出"
        };

        private const float DefaultRoiCol1 = 634.732f;
        private const float DefaultRoiRow1 = 743.804f;
        private const float DefaultRoiCol2 = 2408.170f;
        private const float DefaultRoiRow2 = 2215.710f;

        private static readonly ModelProfile[] ModelProfiles = BuildModelProfiles();

        private Panel pageHost;
        private Panel pageTest;
        private Panel pageCreate;
        private Button btnNavTest;
        private Button btnNavCreate;
        private Label lblStatus;
        private int currentPage;
        private bool isBusy;
        private bool batchRunning;
        private CancellationTokenSource batchCts;

        // Create page controls
        private TextBox txtTrainImage;
        private TextBox txtCreateModelPath;
        private NumericUpDown numCThreshMin;
        private NumericUpDown numCThreshMax;
        private NumericUpDown numCOpenRadius;
        private NumericUpDown numCCloseRadius;
        private NumericUpDown numCModelLevels;
        private NumericUpDown numCModelAngleStart;
        private NumericUpDown numCModelAngleExtent;
        private NumericUpDown numCModelScaleMin;
        private NumericUpDown numCModelScaleMax;
        private ComboBox cmbCModelMetric;
        private NumericUpDown numCRoiRow1;
        private NumericUpDown numCRoiCol1;
        private NumericUpDown numCRoiRow2;
        private NumericUpDown numCRoiCol2;
        private Button btnCreateStep;
        private Button btnCreateRunAll;
        private Button btnCreateReset;
        private Label lblCreateStepTitle;
        private Label lblCreatePixelInfo;
        private Label lblCreateStepInfo;
        private ListBox lstCreateSteps;
        private CanvasPictureBox picCreateCanvas;
        private Bitmap createBitmap;
        private TextBox txtCreateLog;
        private ComboBox cmbCreateModel;
        private bool syncingModelCombo;
        private string pendingModelId;
        private ModelProfile currentProfile;

        // Test page controls
        private TextBox txtTestModelPath;
        private TextBox txtImageDir;
        private ComboBox cmbBatchKeyword;
        private NumericUpDown numTThreshMin;
        private NumericUpDown numTThreshMax;
        private NumericUpDown numTOpenRadius;
        private NumericUpDown numTCloseRadius;
        private NumericUpDown numTScaleImageMult;
        private NumericUpDown numTScaleImageAdd;
        private GroupBox grpTestScaleImage;
        private NumericUpDown numTRoiRow1;
        private NumericUpDown numTRoiCol1;
        private NumericUpDown numTRoiRow2;
        private NumericUpDown numTRoiCol2;
        private NumericUpDown numTAngleStart;
        private NumericUpDown numTAngleExtent;
        private NumericUpDown numTScaleMin;
        private NumericUpDown numTScaleMax;
        private NumericUpDown numTMinScore;
        private NumericUpDown numTNumMatches;
        private NumericUpDown numTMaxOverlap;
        private NumericUpDown numTNumLevels;
        private NumericUpDown numTGreediness;
        private Button btnTestStep;
        private Button btnTestRunAll;
        private Button btnTestReset;
        private Button btnTestOpenSingle;
        private Button btnTestBatch;
        private Button btnTestStop;
        private Label lblTestStepTitle;
        private Label lblTestPixelInfo;
        private Label lblTestStepInfo;
        private ListBox lstTestSteps;
        private ListBox lstImages;
        private ToolTip lstImagesToolTip;
        private int lstImagesToolTipIndex = -1;
        private CanvasPictureBox picTestCanvas;
        private Bitmap testBitmap;
        private DataGridView dgvResults;
        private TextBox txtTestLog;
        private string currentTestImagePath;
        private bool suppressListEvents;
        private bool syncingModelPaths;

        private RectangleF createRoi = MakeDefaultRoi();
        private RectangleF testRoi = MakeDefaultRoi();
        private bool syncingCreateRoi;
        private bool syncingTestRoi;
        private bool createDragging;
        private bool testDragging;
        private bool createRoiSelecting;
        private bool testRoiSelecting;
        private PointF createDragStart;
        private PointF createDragCurrent;
        private PointF testDragStart;
        private PointF testDragCurrent;
        private PixelData createPixelData;
        private PixelData testPixelData;
        private bool createPanning;
        private bool testPanning;
        private Point createPanStart;
        private Point testPanStart;
        private PointF createPanOrigin;
        private PointF testPanOrigin;
        private string settingsPath;
        private bool loadingSettings;
        private string pendingSelectedTestImage;
        private bool suppressInitialPreview;

        private CreateSession createSession;
        private TestSession testSession;

        private static RectangleF MakeDefaultRoi()
        {
            return new RectangleF(DefaultRoiCol1, DefaultRoiRow1, DefaultRoiCol2 - DefaultRoiCol1, DefaultRoiRow2 - DefaultRoiRow1);
        }

        public MainForm()
        {
            Text = "HALCON 模板匹配可视化系统 - 模板匹配_铆压_极柱正面Lanmo";
            ClientSize = new Size(1460, 900);
            MinimumSize = new Size(1220, 760);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
            BackColor = Color.FromArgb(244, 248, 254);
            settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "halcon_matching_settings.ini");

            BuildUi();
            BindModelPathSync();
            AttachSettingsAutoSave();
            LoadSettings();
            if (!string.IsNullOrEmpty(pendingModelId)) SelectModelProfile(pendingModelId, false, false);
            else SelectModelProfile("1", true, false);
            ShowPage(0);
            AppendLog(txtCreateLog, "创建模板界面已就绪，默认参数取自 模板匹配_铆压_极柱正面Lanmo.hdev。");
            AppendLog(txtTestLog, "测试界面已就绪，默认模板: " + txtTestModelPath.Text);
            RefreshFileList();
            UpdateButtonsEnabled();
            Shown += async delegate
            {
                if (!suppressInitialPreview && lstImages.SelectedItem != null && testSession == null && !isBusy)
                {
                    await RunTestStepsAsync(1);
                }
            };
        }

        private void BuildUi()
        {
            pageHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(244, 248, 254) };
            pageTest = BuildTestPage();
            pageCreate = BuildCreatePage();
            pageTest.Dock = DockStyle.Fill;
            pageCreate.Dock = DockStyle.Fill;
            pageHost.Controls.Add(pageCreate);
            pageHost.Controls.Add(pageTest);

            Panel navBar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.FromArgb(15, 31, 53) };
            btnNavTest = CreateNavButton("1. 测试", 12);
            btnNavCreate = CreateNavButton("2. 创建模板", 132);
            btnNavTest.Click += delegate { ShowPage(0); };
            btnNavCreate.Click += delegate { ShowPage(1); };

            Label navTitle = new Label
            {
                Dock = DockStyle.Right,
                Width = 380,
                Text = "HALCON 20.11 形状模板匹配",
                ForeColor = Color.FromArgb(143, 168, 199),
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 12, 0)
            };

            Label lblModelSwitch = new Label
            {
                Text = "型号:",
                Location = new Point(260, 7),
                Size = new Size(42, 34),
                ForeColor = Color.FromArgb(185, 204, 228),
                TextAlign = ContentAlignment.MiddleLeft
            };
            cmbCreateModel = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(304, 12),
                Size = new Size(280, 24)
            };
            Button btnRenameModel = new Button
            {
                Text = "改名",
                Location = new Point(590, 12),
                Size = new Size(54, 24),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(243, 247, 253),
                ForeColor = Color.FromArgb(75, 85, 99),
                Cursor = Cursors.Hand
            };
            btnRenameModel.FlatAppearance.BorderSize = 1;
            btnRenameModel.FlatAppearance.BorderColor = Color.FromArgb(229, 231, 235);
            btnRenameModel.FlatAppearance.MouseOverBackColor = Color.FromArgb(234, 244, 255);
            btnRenameModel.Click += delegate { RenameCurrentModel(); };
            cmbCreateModel.SelectedIndexChanged += delegate
            {
                if (syncingModelCombo) return;
                string modelId = GetModelIdFromComboItem(cmbCreateModel.SelectedItem as string);
                if (!string.IsNullOrEmpty(modelId)) SelectModelProfile(modelId, true, true);
            };

            Panel navBottomLine = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 2,
                BackColor = Color.FromArgb(47, 128, 237)
            };
            navBar.Controls.Add(navBottomLine);
            navBar.Controls.Add(navTitle);
            navBar.Controls.Add(lblModelSwitch);
            navBar.Controls.Add(cmbCreateModel);
            navBar.Controls.Add(btnRenameModel);
            navBar.Controls.Add(btnNavTest);
            navBar.Controls.Add(btnNavCreate);

            Panel statusBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 30,
                BackColor = Color.White,
                Padding = new Padding(10, 0, 10, 0)
            };
            lblStatus = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(107, 114, 128),
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "状态: 就绪 | HALCON 20.11.1.0 引擎已加载"
            };
            statusBar.Controls.Add(lblStatus);

            Controls.Add(pageHost);
            Controls.Add(navBar);
            Controls.Add(statusBar);
            ApplyModernTheme(this);
        }

        private Button CreateNavButton(string text, int left)
        {
            Button btn = new Button
            {
                Text = text,
                Location = new Point(left, 7),
                Size = new Size(114, 34),
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.FromArgb(107, 114, 128),
                BackColor = Color.FromArgb(243, 247, 253),
                Font = new Font(Font, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(234, 244, 255);
            return btn;
        }

        private void ShowPage(int index)
        {
            currentPage = index;
            pageTest.Visible = index == 0;
            pageCreate.Visible = index == 1;
            Color active = Color.FromArgb(47, 128, 237);
            Color inactive = Color.FromArgb(243, 247, 253);
            btnNavTest.BackColor = index == 0 ? active : inactive;
            btnNavCreate.BackColor = index == 1 ? active : inactive;
            btnNavTest.ForeColor = index == 0 ? Color.White : Color.FromArgb(107, 114, 128);
            btnNavCreate.ForeColor = index == 1 ? Color.White : Color.FromArgb(107, 114, 128);
        }

        private Panel BuildTestPage()
        {
            Panel page = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(244, 248, 254) };

            Panel top = new Panel
            {
                Dock = DockStyle.Top,
                Height = 116,
                BackColor = Color.White,
                Padding = new Padding(10, 6, 10, 6)
            };
            TableLayoutPanel pathGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 3
            };
            pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 118F));
            pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92F));
            pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 122F));
            pathGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            pathGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            pathGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));

            txtTestModelPath = CreatePathTextBox(@"D:/modelFiles/template/my_frontLanmo.shm");
            txtImageDir = CreatePathTextBox(@"F:/瑞德丰盖板六面检/铆压盖板/图片/换型47213/调试图/极柱正面/模板匹配/photo");
            cmbBatchKeyword = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            cmbBatchKeyword.Items.AddRange(new object[]
            {
                "全部",
                "Main.IMAGE_ID_Line1.jpg",
                "Main.IMAGE_ID_Line2.jpg",
                "Main.IMAGE_ID_Line3.jpg"
            });
            cmbBatchKeyword.SelectedIndex = 0;
            cmbBatchKeyword.SelectedIndexChanged += async delegate
            {
                if (loadingSettings) return;
                RefreshFileList();
                SaveSettings();
                if (!isBusy && lstImages.SelectedItem != null) await RunTestStepsAsync(1);
            };

            Button btnBrowseModel = CreateSmallButton("浏览...", delegate
            {
                BrowseFileToTextBox(txtTestModelPath, "HALCON 模板 (*.shm)|*.shm|所有文件 (*.*)|*.*");
            });
            Button btnRefresh = CreateSmallButton("刷新目录", async delegate
            {
                RefreshFileList();
                SaveSettings();
                if (!isBusy && lstImages.SelectedItem != null) await RunTestStepsAsync(1);
            });
            Button btnBrowseDir = CreateSmallButton("选择目录...", async delegate
            {
                using (FolderBrowserDialog dlg = new FolderBrowserDialog())
                {
                    dlg.SelectedPath = txtImageDir.Text.Replace('/', '\\');
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        string selectedDir = dlg.SelectedPath.Replace('\\', '/');
                        if (currentProfile != null) currentProfile.TestImageDir = selectedDir;
                        txtImageDir.Text = selectedDir;
                        RefreshFileList();
                        SaveSettings();
                        if (!isBusy && lstImages.SelectedItem != null) await RunTestStepsAsync(1);
                    }
                }
            });
            btnTestOpenSingle = CreateSmallButton("选择单图...", async delegate
            {
                using (OpenFileDialog dlg = new OpenFileDialog())
                {
                    dlg.Filter = "图像文件 (*.jpg;*.png;*.bmp;*.tif)|*.jpg;*.png;*.bmp;*.tif|所有文件 (*.*)|*.*";
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        await SelectSingleTestImageAsync(dlg.FileName);
                    }
                }
            });

            AddPathRow(pathGrid, 0, "模板文件 (.shm):", txtTestModelPath, btnBrowseModel, btnRefresh);
            AddPathRow(pathGrid, 1, "测试图片目录:", txtImageDir, btnBrowseDir, btnTestOpenSingle);
            pathGrid.Controls.Add(new Label
            {
                Text = "批量关键词:",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Font = new Font(Font, FontStyle.Bold)
            }, 0, 2);
            pathGrid.Controls.Add(cmbBatchKeyword, 1, 2);
            pathGrid.SetColumnSpan(cmbBatchKeyword, 3);
            top.Controls.Add(pathGrid);

            Panel left = new Panel
            {
                Dock = DockStyle.Left,
                Width = 360,
                Padding = new Padding(10),
                AutoScroll = true,
                BackColor = Color.FromArgb(244, 248, 254)
            };
            FlowLayoutPanel leftFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.FromArgb(244, 248, 254)
            };

            GroupBox grpPre = CreateGroupBox("1. 图像预处理参数", 344, 160);
            TableLayoutPanel tblPre = CreateParamTable(4);
            numTThreshMin = CreateNum(0m, 0m, 255m, 0);
            numTThreshMax = CreateNum(100m, 0m, 255m, 0);
            numTOpenRadius = CreateNum(15m, 0m, 500m, 1);
            numTCloseRadius = CreateNum(5m, 0m, 500m, 1);
            AddParamRow(tblPre, 0, "灰度阈值下限 (MinGray):", numTThreshMin);
            AddParamRow(tblPre, 1, "灰度阈值上限 (MaxGray):", numTThreshMax);
            AddParamRow(tblPre, 2, "开运算半径 (Opening):", numTOpenRadius);
            AddParamRow(tblPre, 3, "闭运算半径 (Closing):", numTCloseRadius);
            grpPre.Controls.Add(tblPre);

            // 框选区域不再在左侧面板显示和调参，统一在测试步骤 3 的图像上拖动框选。
            numTRoiRow1 = CreateNum(743.804m, 0m, 20000m, 3);
            numTRoiCol1 = CreateNum(634.732m, 0m, 20000m, 3);
            numTRoiRow2 = CreateNum(2215.710m, 0m, 20000m, 3);
            numTRoiCol2 = CreateNum(2408.170m, 0m, 20000m, 3);

            GroupBox grpScaleImage = CreateGroupBox("2. 缩放图像参数 (scale_image)", 344, 108);
            TableLayoutPanel tblScaleImage = CreateParamTable(2);
            numTScaleImageMult = CreateNum(2m, -100m, 100m, 3);
            numTScaleImageAdd = CreateNum(0m, -255m, 255m, 2);
            AddParamRow(tblScaleImage, 0, "缩放倍数 (Mult):", numTScaleImageMult);
            AddParamRow(tblScaleImage, 1, "偏移量 (Add):", numTScaleImageAdd);
            grpScaleImage.Controls.Add(tblScaleImage);
            grpTestScaleImage = grpScaleImage;

            GroupBox grpMatch = CreateGroupBox("3. 形状匹配参数 (find_scaled_shape_model)", 344, 300);
            TableLayoutPanel tblMatch = CreateParamTable(9);
            numTAngleStart = CreateNum(0m, -360m, 360m, 1);
            numTAngleExtent = CreateNum(90m, 1m, 360m, 1);
            numTScaleMin = CreateNum(0.93m, 0.01m, 10m, 3);
            numTScaleMax = CreateNum(1.07m, 0.01m, 10m, 3);
            numTMinScore = CreateNum(0.20m, 0.01m, 1.00m, 2);
            numTNumMatches = CreateNum(1m, 0m, 100m, 0);
            numTMaxOverlap = CreateNum(0.50m, 0m, 1m, 2);
            numTNumLevels = CreateNum(7m, 0m, 100m, 0);
            numTGreediness = CreateNum(0.75m, 0.01m, 1.00m, 2);
            AddParamRow(tblMatch, 0, "起始角度 (AngleStart °):", numTAngleStart);
            AddParamRow(tblMatch, 1, "角度范围 (AngleExtent °):", numTAngleExtent);
            AddParamRow(tblMatch, 2, "最小尺度 (ScaleMin):", numTScaleMin);
            AddParamRow(tblMatch, 3, "最大尺度 (ScaleMax):", numTScaleMax);
            AddParamRow(tblMatch, 4, "最小匹配分数 (MinScore):", numTMinScore);
            AddParamRow(tblMatch, 5, "最大匹配个数 (NumMatches):", numTNumMatches);
            AddParamRow(tblMatch, 6, "最大重叠 (MaxOverlap):", numTMaxOverlap);
            AddParamRow(tblMatch, 7, "金字塔层数上限 (NumLevels):", numTNumLevels);
            AddParamRow(tblMatch, 8, "搜索贪婪度 (Greediness):", numTGreediness);
            grpMatch.Controls.Add(tblMatch);

            GroupBox grpActions = CreateGroupBox("4. 测试执行控制", 344, 172);
            TableLayoutPanel tblActions = CreateActionTable(4);
            btnTestStep = CreateActionButton("单步执行", Color.FromArgb(47, 128, 237), Color.White);
            btnTestReset = CreateActionButton("重置步骤", Color.FromArgb(243, 247, 253), Color.FromArgb(75, 85, 99));
            btnTestRunAll = CreateActionButton("执行当前图全部步骤", Color.FromArgb(37, 99, 235), Color.White);
            btnTestBatch = CreateActionButton("批量匹配目录", Color.White, Color.FromArgb(47, 128, 237));
            btnTestStop = CreateActionButton("停止批量", Color.FromArgb(254, 226, 226), Color.FromArgb(220, 38, 38));
            lblTestStepInfo = new Label { Text = "步骤进度: 0/" + GetTestStepNames().Length, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Color.FromArgb(107, 114, 128) };

            tblActions.Controls.Add(btnTestStep, 0, 0);
            tblActions.Controls.Add(btnTestReset, 1, 0);
            tblActions.Controls.Add(btnTestRunAll, 0, 1);
            tblActions.SetColumnSpan(btnTestRunAll, 2);
            tblActions.Controls.Add(btnTestBatch, 0, 2);
            tblActions.Controls.Add(btnTestStop, 1, 2);
            tblActions.Controls.Add(lblTestStepInfo, 0, 3);
            tblActions.SetColumnSpan(lblTestStepInfo, 2);
            grpActions.Controls.Add(tblActions);

            btnTestStep.Click += async delegate { await RunTestStepsAsync(1); };
            btnTestRunAll.Click += async delegate { await RunTestStepsAsync(GetTestStepNames().Length); };
            btnTestReset.Click += delegate
            {
                ResetTestSessionInternal(false, "已重置测试步骤。");
                SetTestTitle("等待执行步骤：请选择测试图片并点击 [单步执行]", false);
                lblStatus.Text = "状态: 测试步骤已重置";
            };
            btnTestBatch.Click += async delegate { await RunBatchMatchAsync(); };
            btnTestStop.Click += delegate
            {
                if (batchCts != null) batchCts.Cancel();
            };

            leftFlow.Controls.Add(grpPre);
            leftFlow.Controls.Add(grpScaleImage);
            leftFlow.Controls.Add(grpMatch);
            leftFlow.Controls.Add(grpActions);
            left.Controls.Add(leftFlow);

            Panel center = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
            Panel header = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.White };
            lblTestStepTitle = new Label
            {
                Dock = DockStyle.Fill,
                Text = "等待执行步骤：请选择测试图片并点击 [单步执行]",
                Font = new Font(Font.FontFamily, 10.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 8, 0)
            };
            header.Controls.Add(lblTestStepTitle);
            Panel pixelBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 26,
                BackColor = Color.FromArgb(247, 250, 255)
            };
            lblTestPixelInfo = new Label
            {
                Dock = DockStyle.Fill,
                Text = "像素值: -- | Row: -- Col: --",
                Font = new Font("Consolas", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(107, 114, 128),
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 8, 0)
            };
            pixelBar.Controls.Add(lblTestPixelInfo);
            picTestCanvas = new CanvasPictureBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(17, 24, 39),
                SizeMode = PictureBoxSizeMode.Normal
            };
            picTestCanvas.MouseDown += TestCanvas_MouseDown;
            picTestCanvas.MouseMove += TestCanvas_MouseMove;
            picTestCanvas.MouseUp += TestCanvas_MouseUp;
            picTestCanvas.MouseLeave += TestCanvas_MouseLeave;
            picTestCanvas.MouseWheel += Canvas_MouseWheel;
            picTestCanvas.MouseDoubleClick += Canvas_MouseDoubleClick;
            picTestCanvas.CanvasPaint += TestCanvas_Paint;
            Panel canvasWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };
            canvasWrap.Controls.Add(picTestCanvas);
            center.Controls.Add(canvasWrap);
            center.Controls.Add(pixelBar);
            center.Controls.Add(header);

            Panel right = new Panel { Dock = DockStyle.Right, Width = 410, Padding = new Padding(8) };
            TableLayoutPanel rightLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 170F));
            rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 230F));
            rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            GroupBox grpFiles = new CardGroupBox { Dock = DockStyle.Fill, Text = "测试图片列表 (单击图片直接显示)" };
            lstImages = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true };
            StyleListItem(lstImages);
            lstImagesToolTip = new ToolTip
            {
                AutoPopDelay = 60000,
                InitialDelay = 300,
                ReshowDelay = 100,
                ShowAlways = true
            };
            lstImages.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                int idx = lstImages.IndexFromPoint(e.Location);
                if (idx == lstImagesToolTipIndex) return;
                lstImagesToolTipIndex = idx;
                if (idx >= 0 && idx < lstImages.Items.Count)
                {
                    string fullPath = lstImages.Items[idx].ToString();
                    lstImagesToolTip.Show(fullPath, lstImages, e.X + 16, e.Y + 18, 60000);
                }
                else
                {
                    lstImagesToolTip.Hide(lstImages);
                }
            };
            lstImages.MouseLeave += delegate
            {
                lstImagesToolTipIndex = -1;
                if (lstImagesToolTip != null) lstImagesToolTip.Hide(lstImages);
            };
            lstImages.SelectedIndexChanged += async delegate
            {
                if (suppressListEvents) return;
                string selected = lstImages.SelectedItem as string;
                if (selected != currentTestImagePath)
                {
                    currentTestImagePath = selected;
                    SaveSettings();
                    if (string.IsNullOrEmpty(currentTestImagePath))
                    {
                        ResetTestSessionInternal(false, "已取消测试图片选择。");
                        SetTestTitle("请选择测试图片", true);
                        lblStatus.Text = "状态: 未选择测试图片";
                    }
                    else
                    {
                        List<int> matchingRows = FindResultRowsForImage(currentTestImagePath);
                        if (matchingRows.Count > 0 && dgvResults != null)
                        {
                            dgvResults.ClearSelection();
                            for (int i = 0; i < matchingRows.Count; i++)
                            {
                                int rowIndex = matchingRows[i];
                                if (rowIndex >= 0 && rowIndex < dgvResults.Rows.Count)
                                {
                                    dgvResults.Rows[rowIndex].Selected = true;
                                }
                            }
                            int firstRow = matchingRows[0];
                            if (firstRow >= 0 && firstRow < dgvResults.Rows.Count && dgvResults.Rows[firstRow].Cells.Count > 0)
                            {
                                dgvResults.CurrentCell = dgvResults.Rows[firstRow].Cells[0];
                                dgvResults.FirstDisplayedScrollingRowIndex = firstRow;
                            }
                            DgvResults_CellClick(dgvResults, new DataGridViewCellEventArgs(0, firstRow));
                        }
                        else
                        {
                            ResetTestSessionInternal(false, "已选择测试图片: " + Path.GetFileName(currentTestImagePath) + "，正在加载图像...");
                            if (!isBusy) await RunTestStepsAsync(1);
                        }
                    }
                }
            };
            grpFiles.Controls.Add(lstImages);

            GroupBox grpSteps = new CardGroupBox { Dock = DockStyle.Fill, Text = "测试步骤 (单步调试)" };
            lstTestSteps = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
            StyleListItem(lstTestSteps);
            grpSteps.Controls.Add(lstTestSteps);

            TabControl tabs = new TabControl { Dock = DockStyle.Fill };
            StyleTabControl(tabs);
            TabPage tabResult = new TabPage("匹配结果");
            dgvResults = CreateResultsGrid();
            dgvResults.CellClick += DgvResults_CellClick;
            tabResult.Controls.Add(dgvResults);
            TabPage tabLog = new TabPage("运行日志");
            txtTestLog = CreateLogBox();
            tabLog.Controls.Add(txtTestLog);
            tabs.TabPages.Add(tabResult);
            tabs.TabPages.Add(tabLog);

            rightLayout.Controls.Add(grpFiles, 0, 0);
            rightLayout.Controls.Add(grpSteps, 0, 1);
            rightLayout.Controls.Add(tabs, 0, 2);
            right.Controls.Add(rightLayout);

            page.Controls.Add(center);
            page.Controls.Add(left);
            page.Controls.Add(right);
            page.Controls.Add(top);

            FillStepList(lstTestSteps, GetTestStepNames());
            return page;
        }

        private Panel BuildCreatePage()
        {
            Panel page = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(244, 248, 254) };

            Panel top = new Panel
            {
                Dock = DockStyle.Top,
                Height = 82,
                BackColor = Color.White,
                Padding = new Padding(10, 6, 10, 6)
            };
            TableLayoutPanel pathGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 2
            };
            pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 118F));
            pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96F));
            pathGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            pathGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));

            txtTrainImage = CreatePathTextBox(@"F:/瑞德丰盖板六面检/铆压盖板/图片/换型47213/调试图/极柱正面/模板匹配/photo/Main.IMAGE_ID_Line2.jpg");
            txtCreateModelPath = CreatePathTextBox(@"D:/modelFiles/template/my_frontLanmo.shm");

            Button btnBrowseTrain = CreateSmallButton("浏览...", delegate
            {
                BrowseFileToTextBox(txtTrainImage, "图像文件 (*.jpg;*.png;*.bmp;*.tif)|*.jpg;*.png;*.bmp;*.tif|所有文件 (*.*)|*.*");
            });
            Button btnSaveModel = CreateSmallButton("保存位置...", delegate
            {
                using (SaveFileDialog dlg = new SaveFileDialog())
                {
                    dlg.Filter = "HALCON 形状模板 (*.shm)|*.shm|所有文件 (*.*)|*.*";
                    dlg.FileName = Path.GetFileName(txtCreateModelPath.Text.Trim());
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        txtCreateModelPath.Text = dlg.FileName.Replace('\\', '/');
                    }
                }
            });

            AddPathRow(pathGrid, 0, "建模基准图像:", txtTrainImage, btnBrowseTrain, null);
            AddPathRow(pathGrid, 1, "模板保存路径:", txtCreateModelPath, btnSaveModel, null);
            top.Controls.Add(pathGrid);

            Panel left = new Panel
            {
                Dock = DockStyle.Left,
                Width = 378,
                Padding = new Padding(10),
                AutoScroll = true,
                BackColor = Color.FromArgb(244, 248, 254)
            };
            FlowLayoutPanel leftFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.FromArgb(244, 248, 254)
            };

            GroupBox grpPre = CreateGroupBox("1. 图像预处理参数", 362, 160);
            TableLayoutPanel tblPre = CreateParamTable(4);
            numCThreshMin = CreateNum(0m, 0m, 255m, 0);
            numCThreshMax = CreateNum(100m, 0m, 255m, 0);
            numCOpenRadius = CreateNum(15m, 0m, 500m, 1);
            numCCloseRadius = CreateNum(3.5m, 0m, 500m, 1);
            AddParamRow(tblPre, 0, "灰度阈值下限 (MinGray):", numCThreshMin);
            AddParamRow(tblPre, 1, "灰度阈值上限 (MaxGray):", numCThreshMax);
            AddParamRow(tblPre, 2, "开运算半径 (Opening):", numCOpenRadius);
            AddParamRow(tblPre, 3, "闭运算半径 (Closing):", numCCloseRadius);
            grpPre.Controls.Add(tblPre);

            // 框选区域/模板 ROI 面板不再显示，模板域默认使用全幅图像。
            numCRoiRow1 = CreateNum(0m, 0m, 20000m, 3);
            numCRoiCol1 = CreateNum(0m, 0m, 20000m, 3);
            numCRoiRow2 = CreateNum(20000m, 0m, 20000m, 3);
            numCRoiCol2 = CreateNum(20000m, 0m, 20000m, 3);

            GroupBox grpModelParams = CreateGroupBox("2. 形状模板创建参数 (create_scaled_shape_model)", 362, 216);
            TableLayoutPanel tblModelParams = CreateParamTable(6);
            numCModelLevels = CreateNum(7m, 1m, 20m, 0);
            numCModelAngleStart = CreateNum(0m, -360m, 360m, 1);
            numCModelAngleExtent = CreateNum(360m, 1m, 360m, 1);
            numCModelScaleMin = CreateNum(0.93m, 0.01m, 10m, 3);
            numCModelScaleMax = CreateNum(1.07m, 0.01m, 10m, 3);
            cmbCModelMetric = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            cmbCModelMetric.Items.AddRange(new object[] { "use_polarity", "ignore_color_polarity", "ignore_local_polarity" });
            cmbCModelMetric.SelectedIndex = 0;
            AddParamRow(tblModelParams, 0, "金字塔层数 (NumLevels):", numCModelLevels);
            AddParamRow(tblModelParams, 1, "起始角度 (AngleStart °):", numCModelAngleStart);
            AddParamRow(tblModelParams, 2, "角度范围 (AngleExtent °):", numCModelAngleExtent);
            AddParamRow(tblModelParams, 3, "最小尺度 (ScaleMin):", numCModelScaleMin);
            AddParamRow(tblModelParams, 4, "最大尺度 (ScaleMax):", numCModelScaleMax);
            AddParamRow(tblModelParams, 5, "极性模式 (Metric):", cmbCModelMetric);
            grpModelParams.Controls.Add(tblModelParams);

            GroupBox grpActions = CreateGroupBox("3. 创建执行控制", 362, 140);
            TableLayoutPanel tblActions = CreateActionTable(3);
            btnCreateStep = CreateActionButton("单步执行", Color.FromArgb(47, 128, 237), Color.White);
            btnCreateReset = CreateActionButton("重置步骤", Color.FromArgb(243, 247, 253), Color.FromArgb(75, 85, 99));
            btnCreateRunAll = CreateActionButton("连续执行全部步骤", Color.FromArgb(37, 99, 235), Color.White);
            lblCreateStepInfo = new Label { Text = "步骤进度: 0/" + GetCreateStepNames().Length, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Color.FromArgb(107, 114, 128) };

            tblActions.Controls.Add(btnCreateStep, 0, 0);
            tblActions.Controls.Add(btnCreateReset, 1, 0);
            tblActions.Controls.Add(btnCreateRunAll, 0, 1);
            tblActions.SetColumnSpan(btnCreateRunAll, 2);
            tblActions.Controls.Add(lblCreateStepInfo, 0, 2);
            tblActions.SetColumnSpan(lblCreateStepInfo, 2);
            grpActions.Controls.Add(tblActions);

            btnCreateStep.Click += async delegate { await RunCreateStepsAsync(1); };
            btnCreateRunAll.Click += async delegate { await RunCreateStepsAsync(GetCreateStepNames().Length); };
            btnCreateReset.Click += delegate
            {
                ResetCreateSessionInternal(false, "已重置创建模板步骤。");
                SetCreateTitle("等待执行步骤：点击 [单步执行] 从第 1 步开始", false);
                lblStatus.Text = "状态: 创建模板步骤已重置";
            };

            leftFlow.Controls.Add(grpPre);
            leftFlow.Controls.Add(grpModelParams);
            leftFlow.Controls.Add(grpActions);
            left.Controls.Add(leftFlow);

            Panel center = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
            Panel header = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.White };
            lblCreateStepTitle = new Label
            {
                Dock = DockStyle.Fill,
                Text = "等待执行步骤：点击 [单步执行] 从第 1 步开始",
                Font = new Font(Font.FontFamily, 10.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 8, 0)
            };
            header.Controls.Add(lblCreateStepTitle);
            Panel pixelBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 26,
                BackColor = Color.FromArgb(247, 250, 255)
            };
            lblCreatePixelInfo = new Label
            {
                Dock = DockStyle.Fill,
                Text = "像素值: -- | Row: -- Col: --",
                Font = new Font("Consolas", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(107, 114, 128),
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 8, 0)
            };
            pixelBar.Controls.Add(lblCreatePixelInfo);
            picCreateCanvas = new CanvasPictureBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(17, 24, 39),
                SizeMode = PictureBoxSizeMode.Normal
            };
            picCreateCanvas.MouseDown += CreateCanvas_MouseDown;
            picCreateCanvas.MouseMove += CreateCanvas_MouseMove;
            picCreateCanvas.MouseUp += CreateCanvas_MouseUp;
            picCreateCanvas.MouseLeave += CreateCanvas_MouseLeave;
            picCreateCanvas.MouseWheel += Canvas_MouseWheel;
            picCreateCanvas.MouseDoubleClick += Canvas_MouseDoubleClick;
            picCreateCanvas.CanvasPaint += CreateCanvas_Paint;
            Panel canvasWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };
            canvasWrap.Controls.Add(picCreateCanvas);
            center.Controls.Add(canvasWrap);
            center.Controls.Add(pixelBar);
            center.Controls.Add(header);

            Panel right = new Panel { Dock = DockStyle.Right, Width = 380, Padding = new Padding(8) };
            TableLayoutPanel rightLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };
            rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 290F));
            rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            GroupBox grpSteps = new CardGroupBox { Dock = DockStyle.Fill, Text = "创建步骤 (单步调试)" };
            lstCreateSteps = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
            StyleListItem(lstCreateSteps);
            grpSteps.Controls.Add(lstCreateSteps);

            GroupBox grpLog = new CardGroupBox { Dock = DockStyle.Fill, Text = "创建运行日志" };
            txtCreateLog = CreateLogBox();
            grpLog.Controls.Add(txtCreateLog);

            rightLayout.Controls.Add(grpSteps, 0, 0);
            rightLayout.Controls.Add(grpLog, 0, 1);
            right.Controls.Add(rightLayout);

            page.Controls.Add(center);
            page.Controls.Add(left);
            page.Controls.Add(right);
            page.Controls.Add(top);

            FillStepList(lstCreateSteps, GetCreateStepNames());
            return page;
        }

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

        private static string CleanSettingValue(string value)
        {
            if (value == null) return "";
            return value.Replace("\r", " ").Replace("\n", " ");
        }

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

        private static double? ParseDoubleSetting(Dictionary<string, string> map, string key)
        {
            string value;
            if (!map.TryGetValue(key, out value) || string.IsNullOrEmpty(value)) return null;
            double result;
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result)) return result;
            return null;
        }

        private void SaveSettings()
        {
            if (loadingSettings || string.IsNullOrEmpty(settingsPath) || txtTrainImage == null) return;
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Version=1");
                sb.AppendLine("ModelId=" + (currentProfile != null ? currentProfile.Id : "1"));
                for (int i = 0; i < ModelProfiles.Length; i++)
                {
                    string id = ModelProfiles[i].Id;
                    sb.AppendLine("ModelName" + id + "=" + CleanSettingValue(ModelProfiles[i].DisplayName));
                    sb.AppendLine("TestImageDir" + id + "=" + CleanSettingValue(ModelProfiles[i].TestImageDir));
                    sb.AppendLine("ModelFindAngleStart" + id + "=" + F(ModelProfiles[i].FindAngleStartDeg));
                    sb.AppendLine("ModelFindAngleExtent" + id + "=" + F(ModelProfiles[i].FindAngleExtentDeg));
                    sb.AppendLine("ModelFindScaleMin" + id + "=" + F(ModelProfiles[i].FindScaleMin));
                    sb.AppendLine("ModelFindScaleMax" + id + "=" + F(ModelProfiles[i].FindScaleMax));
                    sb.AppendLine("ModelFindMinScore" + id + "=" + F(ModelProfiles[i].FindMinScore));
                    sb.AppendLine("ModelFindNumMatches" + id + "=" + ModelProfiles[i].FindNumMatches.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("ModelFindMaxOverlap" + id + "=" + F(ModelProfiles[i].FindMaxOverlap));
                    sb.AppendLine("ModelFindNumLevels" + id + "=" + CleanSettingValue(ModelProfiles[i].FindNumLevels));
                    sb.AppendLine("ModelFindGreediness" + id + "=" + F(ModelProfiles[i].FindGreediness));
                    sb.AppendLine("ModelCreateThreshMin" + id + "=" + F(ModelProfiles[i].CreateThreshMin));
                    sb.AppendLine("ModelCreateThreshMax" + id + "=" + F(ModelProfiles[i].CreateThreshMax));
                    sb.AppendLine("ModelCreateOpenRadius" + id + "=" + F(ModelProfiles[i].CreateOpenRadius));
                    sb.AppendLine("ModelCreateCloseRadius" + id + "=" + F(ModelProfiles[i].CreateCloseRadius));
                    sb.AppendLine("ModelCreateNumLevels" + id + "=" + ModelProfiles[i].ModelNumLevels.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("ModelCreateAngleStart" + id + "=" + F(ModelProfiles[i].ModelAngleStartDeg));
                    sb.AppendLine("ModelCreateAngleExtent" + id + "=" + F(ModelProfiles[i].ModelAngleExtentDeg));
                    sb.AppendLine("ModelCreateScaleMin" + id + "=" + F(ModelProfiles[i].ModelScaleMin));
                    sb.AppendLine("ModelCreateScaleMax" + id + "=" + F(ModelProfiles[i].ModelScaleMax));
                    sb.AppendLine("ModelCreateMetric" + id + "=" + CleanSettingValue(ModelProfiles[i].ModelMetric));
                    sb.AppendLine("ModelTestThreshMin" + id + "=" + F(ModelProfiles[i].TestThreshMin));
                    sb.AppendLine("ModelTestThreshMax" + id + "=" + F(ModelProfiles[i].TestThreshMax));
                    sb.AppendLine("ModelTestOpenRadius" + id + "=" + F(ModelProfiles[i].TestOpenRadius));
                    sb.AppendLine("ModelTestCloseRadius" + id + "=" + F(ModelProfiles[i].TestCloseRadius));
                    sb.AppendLine("ModelTestScaleImageMult" + id + "=" + F(ModelProfiles[i].ScaleImageMult));
                    sb.AppendLine("ModelTestScaleImageAdd" + id + "=" + F(ModelProfiles[i].ScaleImageAdd));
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

        private static void ApplySettingText(Dictionary<string, string> map, string key, TextBox box)
        {
            string value;
            if (map.TryGetValue(key, out value)) box.Text = value;
        }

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

        private void AddPathRow(TableLayoutPanel grid, int row, string label, TextBox textBox, Button button, Button extraButton)
        {
            grid.Controls.Add(new Label
            {
                Text = label,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Font = new Font(Font, FontStyle.Bold)
            }, 0, row);
            grid.Controls.Add(textBox, 1, row);
            grid.Controls.Add(button, 2, row);
            if (extraButton != null)
            {
                grid.Controls.Add(extraButton, 3, row);
            }
        }

        private void StyleListItem(ListBox list)
        {
            if (list == null) return;
            list.BorderStyle = BorderStyle.None;
            list.BackColor = Color.White;
            list.ForeColor = Color.FromArgb(55, 65, 81);
            list.ItemHeight = 28;
            list.IntegralHeight = false;
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
            list.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= list.Items.Count) return;
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color bg = selected
                    ? Color.FromArgb(234, 244, 255)
                    : (e.Index % 2 == 0 ? Color.White : Color.FromArgb(249, 251, 255));
                using (SolidBrush brush = new SolidBrush(bg))
                {
                    e.Graphics.FillRectangle(brush, e.Bounds);
                }
                if (selected)
                {
                    using (SolidBrush bar = new SolidBrush(Color.FromArgb(47, 128, 237)))
                    {
                        e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 5, 3, e.Bounds.Height - 10);
                    }
                }
                Color fg = selected ? Color.FromArgb(30, 64, 175) : Color.FromArgb(100, 116, 139);
                Rectangle textRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), list.Font, textRect, fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
        }

        private void StyleTabControl(TabControl tabs)
        {
            if (tabs == null) return;
            tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            tabs.SizeMode = TabSizeMode.Fixed;
            tabs.ItemSize = new Size(100, 32);
            tabs.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            tabs.Padding = new Point(10, 4);
            foreach (TabPage page in tabs.TabPages)
            {
                page.BackColor = Color.White;
                page.ForeColor = Color.FromArgb(31, 41, 55);
            }
            tabs.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                TabControl tc = (TabControl)sender;
                if (e.Index < 0 || e.Index >= tc.TabPages.Count) return;
                bool selected = e.Index == tc.SelectedIndex;
                using (SolidBrush bg = new SolidBrush(selected ? Color.FromArgb(234, 244, 255) : Color.FromArgb(247, 250, 255)))
                {
                    e.Graphics.FillRectangle(bg, e.Bounds);
                }
                if (selected)
                {
                    using (SolidBrush line = new SolidBrush(Color.FromArgb(47, 128, 237)))
                    {
                        e.Graphics.FillRectangle(line, e.Bounds.X + 10, e.Bounds.Bottom - 3, e.Bounds.Width - 20, 2);
                    }
                }
                Color fg = selected ? Color.FromArgb(47, 128, 237) : Color.FromArgb(107, 114, 128);
                TextRenderer.DrawText(e.Graphics, tc.TabPages[e.Index].Text, tc.Font, e.Bounds, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            };
        }

        private void AttachInputFocus(Control ctrl)
        {
            if (ctrl == null) return;
            Color normal = Color.FromArgb(243, 247, 253);
            Color focused = Color.White;
            ctrl.Enter += delegate { ctrl.BackColor = focused; };
            ctrl.Leave += delegate { ctrl.BackColor = normal; };
        }

        private void ApplyModernTheme(Control root)
        {
            if (root == null) return;
            foreach (Control ctrl in root.Controls)
            {
                TableLayoutPanel tlp = ctrl as TableLayoutPanel;
                Label lbl = ctrl as Label;
                NumericUpDown nud = ctrl as NumericUpDown;
                ComboBox cb = ctrl as ComboBox;
                TextBox tb = ctrl as TextBox;
                Button btn = ctrl as Button;
                if (tlp != null && ctrl.Parent != null)
                {
                    tlp.BackColor = ctrl.Parent.BackColor;
                }
                else if (lbl != null)
                {
                    if (lbl.ForeColor == Color.Black || lbl.ForeColor == SystemColors.ControlText)
                    {
                        lbl.ForeColor = Color.FromArgb(100, 116, 139);
                    }
                }
                else if (nud != null)
                {
                    nud.BackColor = Color.FromArgb(243, 247, 253);
                    nud.ForeColor = Color.FromArgb(71, 85, 105);
                    AttachInputFocus(nud);
                }
                else if (cb != null)
                {
                    cb.FlatStyle = FlatStyle.Flat;
                    cb.BackColor = Color.FromArgb(243, 247, 253);
                    cb.ForeColor = Color.FromArgb(71, 85, 105);
                    AttachInputFocus(cb);
                    cb.DrawMode = DrawMode.OwnerDrawFixed;
                    cb.ItemHeight = 22;
                    cb.DrawItem += delegate(object sender, DrawItemEventArgs e)
                    {
                        ComboBox combo = (ComboBox)sender;
                        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                        Color bg = selected ? Color.FromArgb(234, 244, 255) : Color.White;
                        using (SolidBrush brush = new SolidBrush(bg))
                        {
                            e.Graphics.FillRectangle(brush, e.Bounds);
                        }
                        if (e.Index >= 0 && e.Index < combo.Items.Count)
                        {
                            Color fg = selected ? Color.FromArgb(30, 64, 175) : Color.FromArgb(71, 85, 105);
                            Rectangle r = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height);
                            TextRenderer.DrawText(e.Graphics, combo.Items[e.Index].ToString(), combo.Font, r, fg,
                                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                        }
                    };
                }
                else if (tb != null)
                {
                    if (!(tb.ReadOnly && tb.Multiline))
                    {
                        tb.BorderStyle = BorderStyle.None;
                        tb.BackColor = Color.FromArgb(243, 247, 253);
                        tb.ForeColor = Color.FromArgb(71, 85, 105);
                        AttachInputFocus(tb);
                    }
                }
                else if (btn != null)
                {
                    ApplyRoundedRegion(btn, 8);
                }
                ApplyModernTheme(ctrl);
            }
        }

        private static void ApplyRoundedRegion(Control ctrl, int radius)
        {
            EventHandler apply = delegate
            {
                if (ctrl.Width <= 0 || ctrl.Height <= 0) return;
                using (GraphicsPath path = new GraphicsPath())
                {
                    int d = radius * 2;
                    Rectangle r = new Rectangle(0, 0, ctrl.Width, ctrl.Height);
                    path.AddArc(r.X, r.Y, d, d, 180, 90);
                    path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                    path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                    path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                    path.CloseFigure();
                    ctrl.Region = new Region(path);
                }
            };
            ctrl.Resize += apply;
            apply(ctrl, EventArgs.Empty);
        }

        private TextBox CreatePathTextBox(string defaultText)
        {
            return new TextBox
            {
                Dock = DockStyle.Fill,
                Text = defaultText,
                Margin = new Padding(4, 4, 4, 4),
                BorderStyle = BorderStyle.None
            };
        }

        private Button CreateSmallButton(string text, EventHandler onClick)
        {
            Button btn = new Button
            {
                Text = text,
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(75, 85, 99),
                Font = new Font(Font, FontStyle.Regular),
                Cursor = Cursors.Hand,
                Margin = new Padding(4, 2, 4, 2)
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Color.FromArgb(229, 231, 235);
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 247, 255);
            if (onClick != null) btn.Click += onClick;
            return btn;
        }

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

        private static string GetModelIdFromComboItem(string item)
        {
            if (string.IsNullOrEmpty(item)) return null;
            int idx = item.IndexOf(" - ");
            if (idx > 0) return item.Substring(0, idx).Trim();
            int sp = item.IndexOf(' ');
            if (sp > 0) return item.Substring(0, sp).Trim();
            return item.Trim();
        }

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

        private void SetNumValue(NumericUpDown ctrl, double value)
        {
            if (ctrl == null) return;
            decimal d = (decimal)value;
            if (d < ctrl.Minimum) d = ctrl.Minimum;
            if (d > ctrl.Maximum) d = ctrl.Maximum;
            ctrl.Value = d;
        }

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

        private string[] GetCreateStepNames()
        {
            List<CreateStepDef> plan = GetCreateStepPlan();
            string[] names = new string[plan.Count];
            for (int i = 0; i < plan.Count; i++) names[i] = plan[i].Name;
            return names;
        }

        private int GetCreateRoiStepIndex()
        {
            List<CreateStepDef> plan = GetCreateStepPlan();
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan[i].Kind == CreateStepKind.RoiSelect) return i;
            }
            return 2;
        }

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

        private string[] GetTestStepNames()
        {
            List<TestStepDef> plan = GetTestStepPlan();
            string[] names = new string[plan.Count];
            for (int i = 0; i < plan.Count; i++) names[i] = plan[i].Name;
            return names;
        }

        private int GetTestRoiStepIndex()
        {
            List<TestStepDef> plan = GetTestStepPlan();
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan[i].Kind == TestStepKind.RoiSelect) return i;
            }
            return -1;
        }

        private GroupBox CreateGroupBox(string title, int width, int height)
        {
            return new CardGroupBox
            {
                Text = title,
                Size = new Size(width, height),
                BackColor = Color.White,
                Margin = new Padding(0, 0, 0, 8)
            };
        }

        private TableLayoutPanel CreateParamTable(int rows)
        {
            TableLayoutPanel tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = rows,
                Padding = new Padding(10, 5, 10, 5)
            };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            for (int i = 0; i < rows; i++)
            {
                tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
            }
            return tbl;
        }

        private TableLayoutPanel CreateActionTable(int rows)
        {
            TableLayoutPanel tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = rows,
                Padding = new Padding(6, 5, 6, 5)
            };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            for (int i = 0; i < rows; i++)
            {
                tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, i == rows - 1 ? 26F : 32F));
            }
            return tbl;
        }

        private void AddParamRow(TableLayoutPanel tbl, int row, string label, Control ctrl)
        {
            Label lbl = new Label
            {
                Text = label,
                AutoSize = true,
                Anchor = AnchorStyles.Left
            };
            ctrl.Dock = DockStyle.Fill;
            tbl.Controls.Add(lbl, 0, row);
            tbl.Controls.Add(ctrl, 1, row);
        }

        private NumericUpDown CreateNum(decimal val, decimal min, decimal max, int decimals)
        {
            decimal inc = 1m;
            if (decimals == 1) inc = 0.1m;
            else if (decimals == 2) inc = 0.01m;
            else if (decimals == 3) inc = 0.001m;
            return new NumericUpDown
            {
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(243, 247, 253),
                ForeColor = Color.FromArgb(31, 41, 55),
                Minimum = min,
                Maximum = max,
                DecimalPlaces = decimals,
                Value = val,
                Increment = inc
            };
        }

        private Button CreateActionButton(string text, Color backColor, Color foreColor)
        {
            Button btn = new Button
            {
                Text = text,
                Dock = DockStyle.Fill,
                BackColor = backColor,
                ForeColor = foreColor,
                FlatStyle = FlatStyle.Flat,
                Font = new Font(Font, FontStyle.Bold),
                Margin = new Padding(4),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = backColor.GetBrightness() > 0.85f ? 1 : 0;
            btn.FlatAppearance.BorderColor = Color.FromArgb(229, 231, 235);
            btn.FlatAppearance.MouseOverBackColor = backColor.GetBrightness() > 0.85f
                ? Color.FromArgb(234, 244, 255)
                : ControlPaint.Light(backColor, 0.10f);
            btn.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(backColor, 0.06f);
            return btn;
        }

        private DataGridView CreateResultsGrid()
        {
            DataGridView grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                EnableHeadersVisualStyles = false,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(232, 240, 250),
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                ColumnHeadersHeight = 36,
                RowTemplate = { Height = 30 }
            };
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(247, 250, 255);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(107, 114, 128);
            grid.ColumnHeadersDefaultCellStyle.Font = new Font(Font, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(247, 250, 255);
            grid.DefaultCellStyle.BackColor = Color.White;
            grid.DefaultCellStyle.ForeColor = Color.FromArgb(100, 116, 139);
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(234, 244, 255);
            grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(29, 78, 216);
            grid.DefaultCellStyle.Font = new Font(Font, FontStyle.Regular);
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(249, 251, 255);
            grid.Columns.Add("Image", "图片");
            grid.Columns["Image"].FillWeight = 120;
            grid.Columns.Add("Index", "#");
            grid.Columns["Index"].FillWeight = 32;
            grid.Columns.Add("Score", "分数 (Score)");
            grid.Columns.Add("Scale", "缩放比例 (Scale)");
            grid.Columns.Add("AngleDeg", "角度 (°)");
            grid.Columns.Add("ElapsedMs", "总耗时 (ms)");
            grid.Columns["ElapsedMs"].FillWeight = 70;
            return grid;
        }

        private TextBox CreateLogBox()
        {
            return new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(247, 250, 255),
                ForeColor = Color.FromArgb(100, 116, 139),
                Font = new Font("Consolas", 9F)
            };
        }

        private void BrowseFileToTextBox(TextBox target, string filter)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Filter = filter;
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    target.Text = dlg.FileName.Replace('\\', '/');
                }
            }
        }

        private void FillStepList(ListBox list, string[] names)
        {
            list.BeginUpdate();
            list.Items.Clear();
            for (int i = 0; i < names.Length; i++)
            {
                list.Items.Add("[ ] " + (i + 1) + ". " + names[i]);
            }
            list.EndUpdate();
        }

        private void SetStepTag(ListBox list, string[] names, int index, string tag, long elapsedMs = -1)
        {
            if (list == null || names == null || index < 0 || index >= names.Length) return;
            if (index < list.Items.Count)
            {
                string text = tag + " " + (index + 1) + ". " + names[index];
                if (elapsedMs >= 0) text += string.Format("  [{0} ms]", elapsedMs);
                list.Items[index] = text;
                list.SelectedIndex = index;
            }
        }

        private void UpdateButtonsEnabled()
        {
            if (btnCreateStep == null) return;
            if (cmbCreateModel != null) cmbCreateModel.Enabled = !isBusy;
            btnCreateStep.Enabled = !isBusy;
            btnCreateRunAll.Enabled = !isBusy;
            btnCreateReset.Enabled = !isBusy;
            btnTestStep.Enabled = !isBusy;
            btnTestRunAll.Enabled = !isBusy;
            btnTestReset.Enabled = !isBusy;
            btnTestOpenSingle.Enabled = !isBusy;
            btnTestBatch.Enabled = !isBusy;
            btnTestStop.Enabled = batchRunning;
        }

        private void SetTestTitle(string text, bool isError)
        {
            lblTestStepTitle.Text = text;
            lblTestStepTitle.ForeColor = isError ? Color.FromArgb(220, 38, 38) : Color.FromArgb(71, 85, 105);
        }

        private void SetCreateTitle(string text, bool isError)
        {
            lblCreateStepTitle.Text = text;
            lblCreateStepTitle.ForeColor = isError ? Color.FromArgb(220, 38, 38) : Color.FromArgb(71, 85, 105);
        }

        private void SetPictureBoxImage(PictureBox box, ref Bitmap current, Bitmap next)
        {
            CanvasPictureBox canvas = box as CanvasPictureBox;
            Bitmap old = current;
            if (canvas != null && (old == null || next == null || old.Size != next.Size))
            {
                canvas.ResetView();
            }
            current = next;
            box.Image = current;
            if (old != null) old.Dispose();
        }

        private void ClearPictureBox(PictureBox box, ref Bitmap current)
        {
            CanvasPictureBox canvas = box as CanvasPictureBox;
            if (canvas != null) canvas.ResetView();
            box.Image = null;
            if (current != null)
            {
                current.Dispose();
                current = null;
            }
        }

        private void AppendLog(TextBox target, string msg)
        {
            if (target == null || target.IsDisposed) return;
            if (target.InvokeRequired)
            {
                try { target.BeginInvoke(new Action<TextBox, string>(AppendLog), target, msg); }
                catch { }
                return;
            }
            target.AppendText(string.Format("[{0:HH:mm:ss}] {1}{2}", DateTime.Now, msg, Environment.NewLine));
        }

        private void UpdateResultsGrid(List<MatchItem> matches, long elapsedMs = -1)
        {
            if (dgvResults == null) return;
            dgvResults.Rows.Clear();
            if (matches == null) return;
            AppendResultRows(matches, currentTestImagePath, true, elapsedMs);
        }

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
                    lblStatus.Text = lblTestStepTitle.Text;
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

        // ====================================================================
        // Step core implementations (HALCON pipeline from .hdev)
        // ====================================================================
        private static HTuple BuildTuple(string[] values)
        {
            if (values == null || values.Length == 0) return new HTuple();
            HTuple t = new HTuple(values[0]);
            for (int i = 1; i < values.Length; i++) t = t.TupleConcat(values[i]);
            return t;
        }

        private static HTuple BuildTuple(double[] values)
        {
            if (values == null || values.Length == 0) return new HTuple();
            HTuple t = new HTuple(values[0]);
            for (int i = 1; i < values.Length; i++) t = t.TupleConcat(values[i]);
            return t;
        }

        private static int ParseNumLevelsUpper(string text)
        {
            if (string.IsNullOrEmpty(text)) return 7;
            string first = text.Split(',')[0].Trim();
            int value;
            if (int.TryParse(first, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return value;
            return 7;
        }

        private static string BuildNumLevelsParameter(string profileNumLevels, int upperLimit)
        {
            if (string.IsNullOrEmpty(profileNumLevels)) return upperLimit.ToString(CultureInfo.InvariantCulture);
            string[] parts = profileNumLevels.Split(',');
            if (parts.Length >= 2)
            {
                return upperLimit.ToString(CultureInfo.InvariantCulture) + "," + parts[1].Trim();
            }
            return upperLimit.ToString(CultureInfo.InvariantCulture);
        }

        private static HTuple ParseNumLevelsTuple(string text)
        {
            if (string.IsNullOrEmpty(text)) return new HTuple(7);
            string[] parts = text.Split(',');
            HTuple t = new HTuple(int.Parse(parts[0].Trim(), CultureInfo.InvariantCulture));
            for (int i = 1; i < parts.Length; i++)
            {
                t = t.TupleConcat(int.Parse(parts[i].Trim(), CultureInfo.InvariantCulture));
            }
            return t;
        }

        private static HObject EnsureGrayImage(HObject image, out bool isTemporary)
        {
            isTemporary = false;
            HTuple chs;
            HOperatorSet.CountChannels(image, out chs);
            int cc = (chs != null && chs.Length > 0) ? chs[0].I : 1;
            if (cc <= 1) return image;
            HObject gray;
            HOperatorSet.Rgb1ToGray(image, out gray);
            isTemporary = true;
            return gray;
        }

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

        // ====================================================================
        // HALCON rendering / utility helpers
        // ====================================================================
        private int CountObjects(HObject obj)
        {
            if (obj == null || !obj.IsInitialized()) return 0;
            HTuple count;
            HOperatorSet.CountObj(obj, out count);
            return count.I;
        }

        private byte[] ExtractSingleChannelBytes(HObject singleChannelImage, out int width, out int height)
        {
            HTuple ptr, type, w, h;
            HOperatorSet.GetImagePointer1(singleChannelImage, out ptr, out type, out w, out h);
            width = w[0].I;
            height = h[0].I;
            byte[] data = new byte[width * height];
            Marshal.Copy(ptr.IP, data, 0, data.Length);
            return data;
        }

        private PixelData ExtractPixelData(HObject channel1, HObject channel2, HObject channel3, bool isColor)
        {
            PixelData data = new PixelData();
            data.IsColor = isColor;
            int w1, h1;
            data.Channel1 = ExtractSingleChannelBytes(channel1, out w1, out h1);
            data.Width = w1;
            data.Height = h1;
            if (isColor)
            {
                int w2, h2, w3, h3;
                data.Channel2 = ExtractSingleChannelBytes(channel2, out w2, out h2);
                data.Channel3 = ExtractSingleChannelBytes(channel3, out w3, out h3);
            }
            return data;
        }

        private PixelData ExtractSingleChannelPixelData(Bitmap bmp)
        {
            PixelData data = new PixelData();
            data.IsColor = false;
            data.Width = bmp.Width;
            data.Height = bmp.Height;
            byte[] channel = new byte[bmp.Width * bmp.Height];
            if (bmp.PixelFormat == PixelFormat.Format8bppIndexed)
            {
                BitmapData bd8 = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format8bppIndexed);
                try
                {
                    int stride8 = bd8.Stride;
                    if (stride8 == bmp.Width)
                    {
                        Marshal.Copy(bd8.Scan0, channel, 0, channel.Length);
                    }
                    else
                    {
                        for (int y = 0; y < bmp.Height; y++)
                        {
                            Marshal.Copy(IntPtr.Add(bd8.Scan0, y * stride8), channel, y * bmp.Width, bmp.Width);
                        }
                    }
                }
                finally
                {
                    bmp.UnlockBits(bd8);
                }
                data.Channel1 = channel;
                return data;
            }
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                int absStride = Math.Abs(bd.Stride);
                byte[] row = new byte[absStride];
                for (int y = 0; y < bmp.Height; y++)
                {
                    Marshal.Copy(IntPtr.Add(bd.Scan0, y * bd.Stride), row, 0, absStride);
                    int dstRow = y * bmp.Width;
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        channel[dstRow + x] = row[x * 3];
                    }
                }
            }
            finally
            {
                bmp.UnlockBits(bd);
            }
            data.Channel1 = channel;
            return data;
        }

        private bool IsCreateRoiStepActive()
        {
            return createSession != null && (createRoiSelecting || createSession.CompletedSteps == GetCreateRoiStepIndex() + 1);
        }

        private bool IsTestRoiStepActive()
        {
            int roiIndex = GetTestRoiStepIndex();
            return testSession != null && roiIndex >= 0 && (testRoiSelecting || testSession.CompletedSteps == roiIndex + 1);
        }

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

        private RectangleF ReadRoiControls(NumericUpDown row1, NumericUpDown col1, NumericUpDown row2, NumericUpDown col2)
        {
            float r1 = (float)row1.Value;
            float c1 = (float)col1.Value;
            float r2 = (float)row2.Value;
            float c2 = (float)col2.Value;
            return new RectangleF(c1, r1, c2 - c1, r2 - r1);
        }

        private decimal ClampDecimal(decimal value, NumericUpDown ctrl)
        {
            if (value < ctrl.Minimum) return ctrl.Minimum;
            if (value > ctrl.Maximum) return ctrl.Maximum;
            return value;
        }

        private void SetRoiControls(RectangleF roi, NumericUpDown row1, NumericUpDown col1, NumericUpDown row2, NumericUpDown col2)
        {
            row1.Value = ClampDecimal(Math.Round((decimal)roi.Top, 3), row1);
            col1.Value = ClampDecimal(Math.Round((decimal)roi.Left, 3), col1);
            row2.Value = ClampDecimal(Math.Round((decimal)roi.Bottom, 3), row2);
            col2.Value = ClampDecimal(Math.Round((decimal)roi.Right, 3), col2);
        }

        private void OnCreateRoiControlsChanged()
        {
            if (syncingCreateRoi) return;
            createRoi = ReadRoiControls(numCRoiRow1, numCRoiCol1, numCRoiRow2, numCRoiCol2);
            SyncRoiSignatureIfNeeded(true);
            if (picCreateCanvas != null) picCreateCanvas.Invalidate();
        }

        private void OnTestRoiControlsChanged()
        {
            if (syncingTestRoi) return;
            testRoi = ReadRoiControls(numTRoiRow1, numTRoiCol1, numTRoiRow2, numTRoiCol2);
            SyncRoiSignatureIfNeeded(false);
            if (picTestCanvas != null) picTestCanvas.Invalidate();
        }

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

        private RectangleF NormalizeDragRect(PointF a, PointF b)
        {
            float x1 = Math.Min(a.X, b.X);
            float x2 = Math.Max(a.X, b.X);
            float y1 = Math.Min(a.Y, b.Y);
            float y2 = Math.Max(a.Y, b.Y);
            return new RectangleF(x1, y1, x2 - x1, y2 - y1);
        }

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

        private void TestCanvas_MouseDown(object sender, MouseEventArgs e) { StartCanvasDrag(picTestCanvas, e, false); }
        private void TestCanvas_MouseMove(object sender, MouseEventArgs e) { MoveCanvasDrag(picTestCanvas, e, false); }
        private void TestCanvas_MouseUp(object sender, MouseEventArgs e) { EndCanvasDrag(picTestCanvas, e, false); }
        private void TestCanvas_MouseLeave(object sender, EventArgs e)
        {
            if (!testDragging) lblTestPixelInfo.Text = "像素值: -- | Row: -- Col: --";
        }
        private void TestCanvas_Paint(object sender, PaintEventArgs e)
        {
            if (testDragging || IsTestRoiStepActive())
            {
                PaintRoiOverlay(picTestCanvas, e.Graphics, testRoi, testDragging, testDragStart, testDragCurrent);
            }
        }

        private void CreateCanvas_MouseDown(object sender, MouseEventArgs e) { StartCanvasDrag(picCreateCanvas, e, true); }
        private void CreateCanvas_MouseMove(object sender, MouseEventArgs e) { MoveCanvasDrag(picCreateCanvas, e, true); }
        private void CreateCanvas_MouseUp(object sender, MouseEventArgs e) { EndCanvasDrag(picCreateCanvas, e, true); }
        private void CreateCanvas_MouseLeave(object sender, EventArgs e)
        {
            if (!createDragging) lblCreatePixelInfo.Text = "像素值: -- | Row: -- Col: --";
        }
        private void CreateCanvas_Paint(object sender, PaintEventArgs e)
        {
            if (createDragging || IsCreateRoiStepActive())
            {
                PaintRoiOverlay(picCreateCanvas, e.Graphics, createRoi, createDragging, createDragStart, createDragCurrent);
            }
        }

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

        private class SoftNumericUpDown : NumericUpDown
        {
            private Control buttonsControl;
            private Control editControl;

            public SoftNumericUpDown()
            {
                BorderStyle = BorderStyle.None;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Color.FromArgb(243, 247, 253);
                ForeColor = Color.FromArgb(31, 41, 55);
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                HookChildren();
            }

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

            protected override void OnLayout(LayoutEventArgs levent)
            {
                base.OnLayout(levent);
                if (buttonsControl != null) buttonsControl.Visible = false;
                LayoutEdit();
            }

            private void LayoutEdit()
            {
                if (editControl == null) return;
                int editHeight = Math.Max(14, Math.Min(20, Height - 6));
                int top = Math.Max(1, (Height - editHeight) / 2);
                editControl.Bounds = new Rectangle(6, top, Math.Max(10, Width - 28), editHeight);
            }

            protected override void OnBackColorChanged(EventArgs e)
            {
                base.OnBackColorChanged(e);
                if (editControl != null) editControl.BackColor = BackColor;
            }

            protected override void OnForeColorChanged(EventArgs e)
            {
                base.OnForeColorChanged(e);
                if (editControl != null) editControl.ForeColor = ForeColor;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float cx = Width - 11f;
                float cy = Height / 2f;
                using (Pen pen = new Pen(Color.FromArgb(156, 163, 175), 1.6f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLines(pen, new PointF[] { new PointF(cx - 3f, cy - 4f), new PointF(cx, cy - 7f), new PointF(cx + 3f, cy - 4f) });
                    g.DrawLines(pen, new PointF[] { new PointF(cx - 3f, cy + 4f), new PointF(cx, cy + 7f), new PointF(cx + 3f, cy + 4f) });
                }
            }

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

        private class PathHintForm : Form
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

        private class GlassPanel : Panel
        {
            public GlassPanel()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Color.FromArgb(10, 17, 30);
            }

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

        private class CardGroupBox : GroupBox
        {
            private readonly Padding cardPadding = new Padding(8, 27, 8, 7);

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

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(244, 248, 254));
                RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
                using (GraphicsPath shadowPath = RoundedRect(new RectangleF(rect.X + 1f, rect.Y + 2f, rect.Width, rect.Height), 12f))
                using (SolidBrush shadow = new SolidBrush(Color.FromArgb(18, 17, 24, 39)))
                {
                    g.FillPath(shadow, shadowPath);
                }
                using (GraphicsPath path = RoundedRect(rect, 12f))
                {
                    using (SolidBrush bg = new SolidBrush(Color.White))
                    {
                        g.FillPath(bg, path);
                    }
                    using (Pen border = new Pen(Color.FromArgb(227, 236, 248), 1f))
                    {
                        g.DrawPath(border, path);
                    }
                }
                using (SolidBrush accent = new SolidBrush(Color.FromArgb(47, 128, 237)))
                {
                    g.FillRectangle(accent, 12f, 10f, 3f, 14f);
                }
                TextRenderer.DrawText(g, Text, Font, new Point(22, 8), ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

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

        private class CanvasPictureBox : PictureBox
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

            public CanvasPictureBox()
            {
                SetStyle(ControlStyles.Selectable, true);
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                UpdateStyles();
                TabStop = false;
            }

            public void ResetView()
            {
                Zoom = 1f;
                Pan = PointF.Empty;
                IsPanning = false;
                IsZooming = false;
                if (zoomIdleTimer != null) zoomIdleTimer.Stop();
                Invalidate();
            }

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

            private void DisposeRenderCache()
            {
                if (cacheBitmap != null)
                {
                    cacheBitmap.Dispose();
                    cacheBitmap = null;
                }
                cacheSource = null;
            }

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

            public float GetFitScale(Size imageSize)
            {
                Rectangle client = ClientRectangle;
                if (imageSize.Width <= 0 || imageSize.Height <= 0 || client.Width <= 0 || client.Height <= 0)
                {
                    return 0f;
                }
                return Math.Min((float)client.Width / imageSize.Width, (float)client.Height / imageSize.Height);
            }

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

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                Focus();
            }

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
                            pe.Graphics.DrawImage(cacheBitmap, new RectangleF(rect.X, rect.Y, cacheBitmap.Width, cacheBitmap.Height));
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

        private static void DisposeHObjects(params HObject[] objects)
        {
            if (objects == null) return;
            foreach (HObject obj in objects)
            {
                if (obj != null) obj.Dispose();
            }
        }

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

        // ====================================================================
        // Session / parameter models
        // ====================================================================
        private class MatchItem
        {
            public int Index;
            public double Row;
            public double Col;
            public double AngleRad;
            public double AngleDeg;
            public double Score;
            public double Scale;
        }

        private class ResultRowInfo
        {
            public string ImagePath;
            public string ModelPath;
            public List<MatchItem> Matches;
        }

        private class RenderedResult
        {
            public Bitmap Bitmap;
            public PixelData PixelData;
        }

        private class StepResult
        {
            public Bitmap Bitmap;
            public string Title;
            public string Log;
            public bool Completed;
            public List<MatchItem> Matches;
            public PixelData PixelData;
        }

        private class BatchResult
        {
            public Bitmap Bitmap;
            public List<MatchItem> Matches;
            public long ElapsedMs;
            public PixelData PixelData;
        }

        private class PixelData
        {
            public int Width;
            public int Height;
            public bool IsColor;
            public byte[] Channel1;
            public byte[] Channel2;
            public byte[] Channel3;
        }

        private enum CreateStepKind
        {
            ReadPreprocess,
            Threshold,
            SelectShape,
            RoiSelect,
            CloseRegion,
            OpenRegion,
            FillUp,
            RegionToBin,
            ReduceDomain,
            CreateModel
        }

        private class CreateStepDef
        {
            public CreateStepKind Kind;
            public string Name;
        }

        private enum TestStepKind
        {
            ReadPreprocess,
            ScaleImage,
            Threshold,
            SelectShape,
            RoiSelect,
            CloseRegion,
            OpenRegion,
            FillUp,
            RegionToBin,
            ReadModel,
            FindModel,
            Affine,
            Summary
        }

        private class TestStepDef
        {
            public TestStepKind Kind;
            public string Name;
        }

        private class ModelProfile
        {
            public string Id;
            public string DisplayName;
            public string SourceFile;
            public string TrainImagePath;
            public string TestImageDir;
            public string ModelPath;
            public string Preprocess;
            public double ThreshMin;
            public double ThreshMax;
            public string[] SelectFeatures;
            public double[] SelectMin;
            public double[] SelectMax;
            public string CloseMode;
            public double CloseRadius;
            public int CloseRectWidth;
            public int CloseRectHeight;
            public bool HasOpening;
            public string OpenMode;
            public double OpenRadius;
            public int OpenRectWidth;
            public int OpenRectHeight;
            public bool FillUpCreate;
            public bool FillUpTest;
            public int ModelNumLevels;
            public double ModelAngleStartDeg;
            public double ModelAngleExtentDeg;
            public bool ModelAngleStepAuto;
            public double ModelAngleStepRad;
            public double ModelScaleMin;
            public double ModelScaleMax;
            public bool ModelScaleStepAuto;
            public double ModelScaleStep;
            public bool ModelOptimizationAuto;
            public string[] ModelOptimization;
            public string ModelMetric;
            public double[] ModelContrast;
            public int ModelMinContrast;
            public double FindAngleStartDeg;
            public double FindAngleExtentDeg;
            public double FindScaleMin;
            public double FindScaleMax;
            public double FindMinScore;
            public int FindNumMatches;
            public double FindMaxOverlap;
            public string FindSubPixel;
            public string FindNumLevels;
            public double FindGreediness;
            public string FindSource;
            public double FindScaleImageMult;
            public double ScaleImageMult;
            public double ScaleImageAdd;
            public bool DirectMatchOriginal;
            public double CreateThreshMin;
            public double CreateThreshMax;
            public double CreateOpenRadius;
            public double CreateCloseRadius;
            public double TestThreshMin;
            public double TestThreshMax;
            public double TestOpenRadius;
            public double TestCloseRadius;
        }

        private class CreateStepParams
        {
            public string TrainImagePath;
            public string ModelPath;
            public double ThreshMin;
            public double ThreshMax;
            public double OpenRadius;
            public double CloseRadius;
            public double Row1;
            public double Col1;
            public double Row2;
            public double Col2;
            public string ProfileId;
            public int ModelNumLevels;
            public double ModelAngleStartDeg;
            public double ModelAngleExtentDeg;
            public double ModelScaleMin;
            public double ModelScaleMax;
            public string ModelMetric;
            public string Signature()
            {
                return string.Join("|", new string[]
                {
                    "C", TrainImagePath ?? "", ModelPath ?? "", ProfileId ?? "",
                    F(ThreshMin), F(ThreshMax), F(OpenRadius), F(CloseRadius),
                    F(Row1), F(Col1), F(Row2), F(Col2),
                    ModelNumLevels.ToString(CultureInfo.InvariantCulture),
                    F(ModelAngleStartDeg), F(ModelAngleExtentDeg), F(ModelScaleMin), F(ModelScaleMax), ModelMetric ?? ""
                });
            }
            public string SignatureWithoutRoi()
            {
                return string.Join("|", new string[]
                {
                    "CB", TrainImagePath ?? "", ModelPath ?? "", ProfileId ?? "",
                    F(ThreshMin), F(ThreshMax), F(OpenRadius), F(CloseRadius),
                    ModelNumLevels.ToString(CultureInfo.InvariantCulture),
                    F(ModelAngleStartDeg), F(ModelAngleExtentDeg), F(ModelScaleMin), F(ModelScaleMax), ModelMetric ?? ""
                });
            }
        }

        private class TestParams
        {
            public string ImagePath;
            public string ModelPath;
            public double ThreshMin;
            public double ThreshMax;
            public double OpenRadius;
            public double CloseRadius;
            public double ScaleImageMult;
            public double ScaleImageAdd;
            public double Row1;
            public double Col1;
            public double Row2;
            public double Col2;
            public double AngleStartDeg;
            public double AngleExtentDeg;
            public double ScaleMin;
            public double ScaleMax;
            public double MinScore;
            public int NumMatches;
            public double MaxOverlap;
            public string NumLevels;
            public double Greediness;
            public string ProfileId;
            public string Signature()
            {
                return string.Join("|", new string[]
                {
                    "T", ImagePath ?? "", ModelPath ?? "", ProfileId ?? "",
                    F(ThreshMin), F(ThreshMax), F(OpenRadius), F(CloseRadius),
                    F(ScaleImageMult), F(ScaleImageAdd),
                    F(Row1), F(Col1), F(Row2), F(Col2),
                    F(AngleStartDeg), F(AngleExtentDeg), F(ScaleMin), F(ScaleMax),
                    F(MinScore), NumMatches.ToString(CultureInfo.InvariantCulture), F(MaxOverlap),
                    NumLevels ?? "", F(Greediness)
                });
            }
            public string SignatureWithoutRoi()
            {
                return string.Join("|", new string[]
                {
                    "TB", ImagePath ?? "", ModelPath ?? "", ProfileId ?? "",
                    F(ThreshMin), F(ThreshMax), F(OpenRadius), F(CloseRadius),
                    F(ScaleImageMult), F(ScaleImageAdd),
                    F(AngleStartDeg), F(AngleExtentDeg), F(ScaleMin), F(ScaleMax),
                    F(MinScore), NumMatches.ToString(CultureInfo.InvariantCulture), F(MaxOverlap),
                    NumLevels ?? "", F(Greediness)
                });
            }
        }

        private static string F(double v)
        {
            return v.ToString("R", CultureInfo.InvariantCulture);
        }

        private class CreateSession : IDisposable
        {
            public string Signature;
            public string BaseSignature;
            public int CompletedSteps;
            public HObject Image, Image1, Image2, Image3;
            public HObject Region, Connected, Selected, Opening, Closing, BinImage;
            public HObject RoiRegion, ModelRegion, TemplateImage, ModelContours, TransContours;
            public HTuple Width, Height, ModelID, AreaCenterVal, RefRow, RefCol, HomMat2D;

            public CreateSession(string signature, string baseSignature)
            {
                Signature = signature;
                BaseSignature = baseSignature;
            }

            public void Dispose()
            {
                DisposeHObjects(Image, Image1, Image2, Image3, Region, Connected, Selected,
                    Opening, Closing, BinImage, RoiRegion, ModelRegion, TemplateImage, ModelContours, TransContours);
                Image = Image1 = Image2 = Image3 = null;
                Region = Connected = Selected = Opening = Closing = BinImage = null;
                RoiRegion = ModelRegion = TemplateImage = ModelContours = TransContours = null;
            }
        }

        private class TestSession : IDisposable
        {
            public string Signature;
            public string BaseSignature;
            public int CompletedSteps;
            public HObject Image, Image1, Image2, Image3;
            public HObject Region, Connected, Selected, Opening, Closing, BinImage, ScaledImage;
            public HObject RoiRegion, ModelContours;
            public HTuple Channels, Width, Height, ModelID, Rows, Columns, Angles, Scales, Scores;
            public PixelData OriginalPixelData;
            public long TotalElapsedMs;
            public List<MatchItem> Matches = new List<MatchItem>();
            public List<List<PointF>> AllContours = new List<List<PointF>>();

            public TestSession(string signature, string baseSignature)
            {
                Signature = signature;
                BaseSignature = baseSignature;
            }

            public void Dispose()
            {
                DisposeHObjects(Image, Image1, Image2, Image3, Region, Connected, Selected,
                    Opening, Closing, BinImage, ScaledImage, RoiRegion, ModelContours);
                Image = Image1 = Image2 = Image3 = null;
                Region = Connected = Selected = Opening = Closing = BinImage = ScaledImage = RoiRegion = ModelContours = null;
            }
        }

        [STAThread]
        public static void Main(string[] args)
        {
            string halconRoot = Environment.GetEnvironmentVariable("HALCONROOT");
            if (string.IsNullOrEmpty(halconRoot))
            {
                halconRoot = @"D:\govion_software\officeSoftware\halcon";
            }
            string halconBin = Path.Combine(halconRoot, "bin", "x64-win64");
            if (Directory.Exists(halconBin))
            {
                string currentPath = Environment.GetEnvironmentVariable("PATH") ?? "";
                if (currentPath.IndexOf(halconBin, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    Environment.SetEnvironmentVariable("PATH", halconBin + ";" + currentPath);
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                MainForm form = new MainForm();
                if (args != null && args.Length > 0 && args[0] == "--self-test")
                {
                    form.suppressInitialPreview = true;
                    form.Shown += async delegate
                    {
                        string reportPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "self_test_result.txt");
                        bool ok = await form.RunSelfTestAsync(reportPath);
                        Environment.ExitCode = ok ? 0 : 1;
                        form.Close();
                    };
                }
                Application.Run(form);
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup_error.txt"), ex.ToString());
                MessageBox.Show(ex.ToString(), "启动错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
