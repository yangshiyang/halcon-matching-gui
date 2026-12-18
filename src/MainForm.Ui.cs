// 主窗体（部分类）：页面布局、主题与通用控件工厂。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace HalconMatchingApp
{
    public partial class MainForm
    {
        // 构建主界面并创建导航栏与页面容器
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
                Padding = new Padding(0, 0, 50, 0)
            };

            btnSettings = new Button
            {
                Text = "⚙",
                Size = new Size(34, 34),
                Top = 9,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(15, 31, 53),
                ForeColor = Color.FromArgb(185, 204, 228),
                Font = new Font("Segoe UI Symbol", 12F),
                Cursor = Cursors.Hand,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnSettings.FlatAppearance.BorderSize = 0;
            btnSettings.FlatAppearance.MouseOverBackColor = Color.FromArgb(234, 244, 255);
            btnSettings.Click += delegate { OpenSettingsDialog(); };
            navBar.Controls.Add(btnSettings);
            navBar.Resize += delegate { PositionSettingsButton(navBar); };
            PositionSettingsButton(navBar);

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
            if (lblTestPixelInfo != null) statusBar.Controls.Add(lblTestPixelInfo);
            if (lblCreatePixelInfo != null)
            {
                lblCreatePixelInfo.Visible = false;
                statusBar.Controls.Add(lblCreatePixelInfo);
            }

            Controls.Add(pageHost);
            Controls.Add(navBar);
            Controls.Add(statusBar);
            ApplyModernTheme(this);
        }

        // 创建带样式的导航按钮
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

        // 切换当前页面并更新导航按钮状态
        private void ShowPage(int index)
        {
            currentPage = index;
            pageTest.Visible = index == 0;
            pageCreate.Visible = index == 1;
            ThemePalette theme = ThemeManager.Current;
            Color active = theme.Accent;
            Color inactive = theme.SurfaceAlt;
            btnNavTest.BackColor = index == 0 ? active : inactive;
            btnNavCreate.BackColor = index == 1 ? active : inactive;
            btnNavTest.ForeColor = index == 0 ? theme.AccentText : theme.TextSecondary;
            btnNavCreate.ForeColor = index == 1 ? theme.AccentText : theme.TextSecondary;
            if (lblTestPixelInfo != null) lblTestPixelInfo.Visible = index == 0;
            if (lblCreatePixelInfo != null) lblCreatePixelInfo.Visible = index == 1;
        }

        // 把设置按钮固定在导航栏右侧
        private void PositionSettingsButton(Panel navBar)
        {
            if (btnSettings == null) return;
            btnSettings.Left = navBar.ClientSize.Width - btnSettings.Width - 10;
        }

        // 创建可拖动的分栏条：拖动时实时调整宽度，小于最小宽度即折叠，双击切换折叠/展开
        private Panel CreateSplitter(DockStyle dock, Panel target, int minExtra, int minWidth)
        {
            Panel splitter = new Panel
            {
                Dock = dock,
                Width = 5,
                BackColor = Color.FromArgb(227, 236, 248),
                Cursor = Cursors.VSplit
            };
            bool dragging = false;
            int startMouseX = 0;
            int startWidth = 0;
            int lastWidth = target.Width;

            splitter.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                dragging = true;
                startMouseX = Cursor.Position.X;
                startWidth = target.Width;
                splitter.Capture = true;
            };
            splitter.MouseMove += delegate
            {
                if (!dragging) return;
                int delta = Cursor.Position.X - startMouseX;
                int width = dock == DockStyle.Left ? startWidth + delta : startWidth - delta;
                int available = splitter.Parent != null ? splitter.Parent.ClientSize.Width : width + minExtra;
                int max = Math.Max(0, available - minExtra - splitter.Width);
                width = Math.Min(width, max);
                if (width < minWidth) width = 0;
                if (target.Width == width) return;
                target.Width = width;
                target.PerformLayout();
                target.Update();
            };
            splitter.MouseUp += delegate
            {
                if (!dragging) return;
                dragging = false;
                splitter.Capture = false;
                if (target.Width > 0) lastWidth = target.Width;
            };
            splitter.DoubleClick += delegate
            {
                if (target.Width > 0)
                {
                    lastWidth = target.Width;
                    target.Width = 0;
                }
                else
                {
                    target.Width = lastWidth;
                }
                target.PerformLayout();
                target.Update();
            };
            splitter.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (SolidBrush brush = new SolidBrush(ThemeManager.Current.TextMuted))
                {
                    int cx = splitter.Width / 2 - 1;
                    int cy = splitter.Height / 2;
                    for (int i = -1; i <= 1; i++)
                    {
                        e.Graphics.FillEllipse(brush, cx, cy + i * 9 - 1, 3, 3);
                    }
                }
            };
            return splitter;
        }

        // 构建测试页面及路径输入区域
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
                string selected = FolderPicker.Show(Handle, txtImageDir.Text.Replace('/', '\\'), "选择测试图片目录");
                if (!string.IsNullOrEmpty(selected))
                {
                    string selectedDir = selected.Replace('\\', '/');
                    if (currentProfile != null) currentProfile.TestImageDir = selectedDir;
                    txtImageDir.Text = selectedDir;
                    RefreshFileList();
                    SaveSettings();
                    if (!isBusy && lstImages.SelectedItem != null) await RunTestStepsAsync(1);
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
            leftFlow.Resize += delegate { FitGroupBoxes(leftFlow); };
            FitGroupBoxes(leftFlow);

            Panel center = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
            lblTestPixelInfo = new Label
            {
                Dock = DockStyle.Right,
                Width = 440,
                AutoSize = false,
                Text = "像素值: -- | Row: -- Col: --",
                Font = new Font("Consolas", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(107, 114, 128),
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 8, 0)
            };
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

            Panel splitterLeft = CreateSplitter(DockStyle.Left, left, 560, 260);
            Panel splitterRight = CreateSplitter(DockStyle.Right, right, 510, 320);
            page.Controls.Add(center);
            page.Controls.Add(splitterRight);
            page.Controls.Add(right);
            page.Controls.Add(splitterLeft);
            page.Controls.Add(left);
            page.Controls.Add(top);

            FillStepList(lstTestSteps, GetTestStepNames());
            return page;
        }

        // 构建创建模板页面布局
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
            leftFlow.Resize += delegate { FitGroupBoxes(leftFlow); };
            FitGroupBoxes(leftFlow);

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
            lblCreatePixelInfo = new Label
            {
                Dock = DockStyle.Right,
                Width = 440,
                AutoSize = false,
                Text = "像素值: -- | Row: -- Col: --",
                Font = new Font("Consolas", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(107, 114, 128),
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 8, 0)
            };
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

            Panel splitterLeft = CreateSplitter(DockStyle.Left, left, 530, 260);
            Panel splitterRight = CreateSplitter(DockStyle.Right, right, 530, 320);
            page.Controls.Add(center);
            page.Controls.Add(splitterRight);
            page.Controls.Add(right);
            page.Controls.Add(splitterLeft);
            page.Controls.Add(left);
            page.Controls.Add(top);

            FillStepList(lstCreateSteps, GetCreateStepNames());
            return page;
        }

        // 向表格添加一行路径选择控件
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

        // 美化列表框并自定义项绘制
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
                ThemePalette theme = ThemeManager.Current;
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color bg = selected
                    ? theme.SelectionBackground
                    : (e.Index % 2 == 0 ? theme.Surface : theme.AltRow);
                using (SolidBrush brush = new SolidBrush(bg))
                {
                    e.Graphics.FillRectangle(brush, e.Bounds);
                }
                if (selected)
                {
                    using (SolidBrush bar = new SolidBrush(theme.Accent))
                    {
                        e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 5, 3, e.Bounds.Height - 10);
                    }
                }
                Color fg = selected ? theme.SelectionText : theme.TextMuted;
                Rectangle textRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), list.Font, textRect, fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
        }

        // 美化选项卡控件并自绘标签页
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
                ThemePalette theme = ThemeManager.Current;
                bool selected = e.Index == tc.SelectedIndex;
                using (SolidBrush bg = new SolidBrush(selected ? theme.SelectionBackground : theme.GridHeader))
                {
                    e.Graphics.FillRectangle(bg, e.Bounds);
                }
                if (selected)
                {
                    using (SolidBrush line = new SolidBrush(theme.Accent))
                    {
                        e.Graphics.FillRectangle(line, e.Bounds.X + 10, e.Bounds.Bottom - 3, e.Bounds.Width - 20, 2);
                    }
                }
                Color fg = selected ? theme.Accent : theme.TextSecondary;
                TextRenderer.DrawText(e.Graphics, tc.TabPages[e.Index].Text, tc.Font, e.Bounds, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            };
        }

        // 为控件添加输入焦点变色效果
        private void AttachInputFocus(Control ctrl)
        {
            if (ctrl == null) return;
            ctrl.Enter += delegate { ctrl.BackColor = ThemeManager.Current.InputFocused; };
            ctrl.Leave += delegate { ctrl.BackColor = ThemeManager.Current.InputBackground; };
        }

        // 递归应用现代化控件主题样式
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
                        ThemePalette theme = ThemeManager.Current;
                        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                        Color bg = selected ? theme.SelectionBackground : theme.Surface;
                        using (SolidBrush brush = new SolidBrush(bg))
                        {
                            e.Graphics.FillRectangle(brush, e.Bounds);
                        }
                        if (e.Index >= 0 && e.Index < combo.Items.Count)
                        {
                            Color fg = selected ? theme.SelectionText : theme.TextSecondary;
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

        // 为控件设置圆角显示区域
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

        // 创建填充布局的路径输入框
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

        // 创建带扁平样式的小按钮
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

        // 创建带标题的卡片式分组框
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

        // 让参数卡片宽度跟随左侧面板，拖动分栏时内容同步伸缩
        private void FitGroupBoxes(FlowLayoutPanel flow)
        {
            int available = flow.ClientSize.Width - flow.Padding.Horizontal;
            if (available <= 0) return;
            foreach (Control card in flow.Controls)
            {
                int width = Math.Max(220, available - card.Margin.Horizontal);
                if (card.Width != width) card.Width = width;
            }
        }

        // 创建两列参数布局表格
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

        // 创建两列操作按钮布局表格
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

        // 向表格添加标签和控件行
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

        // 创建带范围和精度的数字输入框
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

        // 创建带颜色的操作按钮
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

        // 创建只读结果数据表格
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

        // 创建只读多行日志文本框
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

        // 浏览文件并填入目标文本框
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

        // 用步骤名称填充列表项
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

        // 更新指定步骤的状态标签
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

        // 根据忙碌与批量运行状态更新按钮可用性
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

        // 在状态栏显示测试步骤信息及错误颜色
        private void SetTestTitle(string text, bool isError)
        {
            if (lblStatus == null) return;
            lblStatus.Text = text;
            lblStatus.ForeColor = isError ? ThemeManager.Current.Danger : ThemeManager.Current.TextSecondary;
        }

        // 设置创建步骤标题文字及错误颜色
        private void SetCreateTitle(string text, bool isError)
        {
            lblCreateStepTitle.Text = text;
            lblCreateStepTitle.ForeColor = isError ? Color.FromArgb(220, 38, 38) : Color.FromArgb(71, 85, 105);
        }

        // 更换图片并释放旧图，尺寸变化时重置视图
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

        // 清空图片框并释放当前位图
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

        // 线程安全地向文本框追加带时间戳日志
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
    }
}
