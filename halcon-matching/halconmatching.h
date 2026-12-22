#pragma once

#include <QtWidgets/QMainWindow>
#include <QtWidgets>
#include <QMap>

#include "theme.h"
#include "pipeline.h"
#include "imageorganizer.h"

class CanvasWidget;

// 顶部标题栏：页面标签、型号选择、设置与窗口按钮。
class TitleBar : public QWidget
{
    Q_OBJECT

public:
    explicit TitleBar(QWidget* parent = nullptr);

    // 更新当前页面标签的选中状态。
    void setCurrentPage(int index);
    // 设置下拉框前的标签文字。
    void setSelectorLabel(const QString& text);
    // 显示模板项（创建模板页）。
    void setItems(const QStringList& names);
    // 当前选中的下标。
    int currentIndex() const;
    // 静默设置当前下标（不触发切换处理）。
    void setCurrentIndexSilently(int index);
    // 显示/隐藏与模板匹配绑定的控件（页面标签、日志、模板选择）。
    void setModelMatchingVisible(bool visible);

signals:
    // 请求切换到指定页面（0 测试，1 创建模板）。
    void pageRequested(int index);
    // 当前型号发生变化。
    void modelChanged(int index);
    // 请求打开运行日志窗口。
    void logRequested();
    // 请求打开设置窗口。
    void settingsRequested();

protected:
    // 在标题栏空白处按下左键时拖动窗口。
    void mousePressEvent(QMouseEvent* event) override;
    // 双击标题栏在最大化和还原之间切换。
    void mouseDoubleClickEvent(QMouseEvent* event) override;

private:
    // 创建窗口控制按钮（最小化/最大化/关闭/设置）。
    QPushButton* createChromeButton(const QString& text, int width);
    // 创建页面标签按钮。
    QPushButton* createTabButton(const QString& text, int width);
    // 在最大化与还原之间切换窗口。
    void toggleMaximize();

    QLabel* iconLabel_;
    QPushButton* testTab_;
    QPushButton* createTab_;
    QPushButton* logButton_;
    QLabel* modelLabel_;
    QComboBox* modelCombo_;
    QPushButton* settingsButton_;
    QPushButton* minimizeButton_;
    QPushButton* maximizeButton_;
    QPushButton* closeButton_;
};

// 单行标签：宽度不够时用省略号（不会换行）。
class ElidedLabel : public QLabel
{
public:
    explicit ElidedLabel(const QString& text, QWidget* parent = nullptr);

protected:
    // 按可用宽度省略绘制文本。
    void paintEvent(QPaintEvent* event) override;
};

// 无边框对话框：支持拖动边缘缩放。
class FramelessDialog : public QDialog
{
public:
    explicit FramelessDialog(QWidget* parent = nullptr);

protected:
    // 处理边缘缩放命中测试。
    bool nativeEvent(const QByteArray& eventType, void* message, long* result) override;
};

// 可折叠的参数卡片：点击标题展开/收起，收起时节省空间。
class CollapsibleCard : public QWidget
{
    Q_OBJECT

public:
    explicit CollapsibleCard(const QString& title, QWidget* parent = nullptr);
    // 卡片内容区域（用于放置布局）。
    QWidget* content() const { return content_; }
    // 设置展开状态。
    void setExpanded(bool expanded);
    // 是否展开。
    bool isExpanded() const;

private:
    QToolButton* header_;
    QWidget* content_;
    QSpacerItem* spacer_;
};

// 主窗口：无边框标题栏 + 测试/创建模板两个页面 + 状态栏。
class halconmatching : public QMainWindow
{
    Q_OBJECT

public:
    halconmatching(QWidget* parent = nullptr);
    ~halconmatching();

protected:
    // 处理无边框窗口的边缘缩放命中测试。
    bool nativeEvent(const QByteArray& eventType, void* message, long* result) override;
    // 日志窗口自定义标题栏的拖动。
    bool eventFilter(QObject* watched, QEvent* event) override;

private:
    // ---------- 通用 ----------
    // 加载主题文件（themes 目录，TOML），没有时生成默认主题文件。
    void loadThemes();
    // 按标识查找主题，找不到时返回当前主题。
    ThemePalette themeById(const QString& id) const;
    // 应用主题并刷新样式表。
    void applyTheme(const ThemePalette& theme);
    // 主题变化后刷新结果表中的颜色。
    void refreshResultColors();
    // 创建右侧功能栏（切换不同功能的界面）。
    QWidget* createFeatureBar();
    // 创建“图像整理”页（改名、解压、拷贝）。
    QWidget* createOrganizerPage();
    // 读取整理选项。
    OrganizeOptions organizerOptions() const;
    // 扫描整理计划并填入预览表。
    bool scanOrganizer();
    // 执行整理计划。
    void runOrganizer();
    // 保存整理页配置。
    void saveOrganizerConfig();
    // 创建可折叠的参数卡片。
    CollapsibleCard* createCard(const QString& title);
    // 创建两列参数表格。
    QGridLayout* createParamGrid(QWidget* owner, int rows);
    // 添加一行参数。
    void addParamRow(QGridLayout* grid, int row, const QString& label, QWidget* editor);
    // 创建数字输入框。
    QDoubleSpinBox* createNumber(double value, double min, double max, int decimals);
    // 创建小号扁平按钮。
    QPushButton* createSmallButton(const QString& text);
    // 按忙碌/批量状态更新按钮可用性。
    void updateButtonsEnabled();
    // 当前型号配置（模板配置模式下按图片所属模板项）。
    const ModelProfile& currentProfile() const;
    // 重新填充标题栏下拉项（型号 + 模板配置）。
    void refreshTitleBarItems();
    // 更新当前测试目录并刷新图片列表。
    void updateTestDirectory(const QString& directory);


    // ---------- 页面 ----------
    QWidget* createTestPage();
    QWidget* createCreatePage();

    // ---------- 图片列表 ----------
    void refreshImageList(const QString& directory);
    // 把扫描到的图片填入结果表。
    void fillImageTable();
    // 读取某个模板的模板文件路径。
    QString modelShmPath(int modelIndex) const;
    // 读取某个模板的匹配文件名（批量关键词）。
    QString modelMatchKeyword(int modelIndex) const;
    void openTestImage(const QString& path);
    // 从图片路径得到产品名称（photo 目录则取上一级）。
    static QString productNameFromPath(const QString& imagePath);
    // 在图片结果表中查找指定图片的行（-1 表示没有）。
    int findImageRow(const QString& imagePath) const;
    // 更新图片结果表中的一行。
    void updateImageRow(const QString& imagePath, const QString& result, const QString& score,
                        const QString& scale, const QString& elapsed, const QImage& preview = QImage());

    // ---------- 参数持久化 ----------
    QString settingsPath() const;
    void collectParams(QWidget* page, QMap<QString, QWidget*>& out);
    void initSettings();
    // 从原 WinForms 项目的 ini 导入设置。
    void importLegacySettings(const QString& path);
    // 判断 ini 是否是原 WinForms 项目的旧格式。
    bool isLegacyIni(const QString& path) const;
    void saveModelSettings(int modelIndex);
    void loadModelSettings(int modelIndex);
    void saveParams(QMap<QString, QString>& section, const QMap<QString, QWidget*>& params);
    void loadParams(const QMap<QString, QString>& section, const QMap<QString, QWidget*>& params,
                    const QMap<QString, QVariant>& defaults);
    QString defaultModelName(int modelIndex) const;
    void buildModelDefaults(int modelIndex, QMap<QString, QVariant>& testDefaults,
                            QMap<QString, QVariant>& createDefaults) const;
    double paramValue(const QString& label, double fallback) const;
    QString paramText(const QString& label) const;
    // 从指定参数表读取数值/文本。
    double paramValueIn(const QMap<QString, QWidget*>& params, const QString& label, double fallback) const;
    QString paramTextIn(const QMap<QString, QWidget*>& params, const QString& label) const;

    // ---------- 测试流程 ----------
    TestParams readTestParams() const;
    void runTestSteps(int count);
    void runBatchMatch();
    void resetTestSession(bool clearResults, const QString& logMessage);
    void appendTestLog(const QString& text);
    void markStep(QListWidget* list, const QStringList& names, int step, const QString& tag, qint64 elapsedMs = -1);
    void fillStepList(QListWidget* list, const QStringList& names);
    void clearResults();


    // ---------- 创建流程 ----------
    CreateParams readCreateParams() const;
    void runCreateSteps(int count);
    void resetCreateSession(const QString& logMessage);
    void appendCreateLog(const QString& text);

    // ---------- 成员 ----------
    ThemePalette theme_;
    QVector<ThemePalette> themes_;
    TitleBar* titleBar_;
    QStackedWidget* featureStack_;
    QVector<QToolButton*> featureButtons_;
    QStackedWidget* pageStack_;
    QLabel* statusLabel_;
    QLabel* pixelLabel_;

    QWidget* testPage_;
    QWidget* createPage_;
    CanvasWidget* testCanvas_;
    CanvasWidget* createCanvas_;

    QTableWidget* testImageTable_;
    QStringList allTestImagePaths_;
    QStringList templateNames_;

    QListWidget* testStepList_;
    QLabel* testProgressLabel_;
    QPushButton* testStopButton_;

    QListWidget* createStepList_;
    QLabel* createProgressLabel_;

    QHash<QString, QImage> rowPreviews_;
    QStringList previewOrder_;
    QPlainTextEdit* logView_;
    QDialog* logDialog_;
    QWidget* logHeader_;

    QMap<QString, QWidget*> testParams_;
    QMap<QString, QWidget*> createParams_;
    int currentModel_;
    bool loadingSettings_;
    QTimer* saveTimer_;

    TestSession testSession_;
    bool testRoiSelecting_;
    double testRoiRow1_;
    double testRoiCol1_;
    double testRoiRow2_;
    double testRoiCol2_;

    CreateSession createSession_;
    bool createRoiSelecting_;
    double createRoiRow1_;
    double createRoiCol1_;
    double createRoiRow2_;
    double createRoiCol2_;

    bool busy_;
    bool batchRunning_;
    bool batchStop_;
    QString currentTestImagePath_;

    // 图像整理页
    QLineEdit* organizerSrcEdit_;
    QLineEdit* organizerDstEdit_;
    QComboBox* organizerModeCombo_;
    QComboBox* organizerGroupCombo_;
    QCheckBox* organizerProductCheck_;
    QCheckBox* organizerRenameInnerCheck_;
    QTableWidget* organizerTable_;
    QLabel* organizerStatusLabel_;
    QVector<OrganizeItem> organizerItems_;
};
