// 主窗体（部分类）：状态字段、构造与初始化。
using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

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
        private Button btnSettings;
        private Label lblStatus;
        private int currentPage;
        private bool isBusy;
        private bool batchRunning;
        private CancellationTokenSource batchCts;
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
        internal bool suppressInitialPreview;
        private CreateSession createSession;
        private TestSession testSession;

        // 启用窗口级双缓冲（WS_EX_COMPOSITED）并加回可缩放边框（WS_THICKFRAME），配合无边框自定义标题栏
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000;
                cp.Style |= 0x00040000 | 0x00080000;
                return cp;
            }
        }

        // 初始化主窗体界面并加载模板匹配设置
        public MainForm()
        {
            Text = "HALCON 模板匹配可视化系统 - 模板匹配_铆压_极柱正面Lanmo";
            FormBorderStyle = FormBorderStyle.None;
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
            HandleCreated += delegate { ThemeManager.ApplyTitleBarTheme(this); };
            ThemeManager.ApplyTheme(this);
            ApplyChromeTheme();
            if (!string.IsNullOrEmpty(pendingModelId)) SelectModelProfile(pendingModelId, false, false);
            else SelectModelProfile("1", true, false);
            ShowPage(0);
            AppendLog(txtCreateLog, "创建模板界面已就绪，默认参数已加载。");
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
    }
}
