#include "pch.h"
#include "halconmatching.h"
#include "canvaswidget.h"
#include "modelprofile.h"
#include "settingsdialog.h"
#include "loghighlighter.h"
#include "imageorganizer.h"

#include <windowsx.h>

#include <stdexcept>

namespace
{
// 读取 TOML：返回 段名 -> (键 -> 值)。支持注释、[表]、带引号的键和字符串值。
QMap<QString, QMap<QString, QString>> readToml(const QString& path)
{
    QMap<QString, QMap<QString, QString>> result;
    QFile file(path);
    if (!file.open(QIODevice::ReadOnly | QIODevice::Text))
    {
        return result;
    }

    auto unescape = [](const QString& s) {
        QString out;
        for (int i = 0; i < s.size(); ++i)
        {
            const QChar c = s[i];
            if (c == '\\' && i + 1 < s.size())
            {
                const QChar n = s[++i];
                if (n == 'n') out += '\n';
                else if (n == 't') out += '\t';
                else out += n;
            }
            else
            {
                out += c;
            }
        }
        return out;
    };

    QString section;
    while (!file.atEnd())
    {
        const QString line = QString::fromUtf8(file.readLine()).trimmed();
        if (line.isEmpty() || line.startsWith('#'))
        {
            continue;
        }
        if (line.startsWith('[') && line.endsWith(']'))
        {
            section = line.mid(1, line.size() - 2).trimmed();
            if (section.startsWith('"') && section.endsWith('"'))
            {
                section = section.mid(1, section.size() - 2);
            }
            continue;
        }

        // 解析键：支持 "带引号的键" 或普通键
        QString key;
        int pos = 0;
        if (line.startsWith('"'))
        {
            ++pos;
            bool closed = false;
            while (pos < line.size())
            {
                const QChar c = line[pos];
                if (c == '\\') { pos += 2; continue; }
                if (c == '"') { closed = true; break; }
                ++pos;
            }
            if (!closed)
            {
                continue;
            }
            key = unescape(line.mid(1, pos - 1));
            pos = line.indexOf('=', pos);
        }
        else
        {
            pos = line.indexOf('=');
            if (pos > 0)
            {
                key = line.left(pos).trimmed();
            }
        }
        if (pos < 0 || key.isEmpty())
        {
            continue;
        }

        // 解析值：带引号的字符串或裸值
        QString rawValue = line.mid(pos + 1).trimmed();
        QString value;
        if (rawValue.startsWith('"'))
        {
            int end = 1;
            while (end < rawValue.size())
            {
                if (rawValue[end] == '\\') { end += 2; continue; }
                if (rawValue[end] == '"') { break; }
                ++end;
            }
            value = unescape(rawValue.mid(1, end - 1));
        }
        else
        {
            const int hash = rawValue.indexOf('#');
            if (hash >= 0)
            {
                rawValue = rawValue.left(hash).trimmed();
            }
            value = rawValue;
        }
        result[section][key] = value;
    }
    return result;
}

// 转义 TOML 字符串。
QString escapeToml(const QString& value)
{
    QString out;
    for (const QChar c : value)
    {
        if (c == '\\') out += "\\\\";
        else if (c == '"') out += "\\\"";
        else if (c == '\n') out += "\\n";
        else if (c == '\r') continue;
        else out += c;
    }
    return out;
}

// 写入 TOML。
void writeToml(const QString& path, const QMap<QString, QMap<QString, QString>>& sections)
{
    QFile file(path);
    if (!file.open(QIODevice::WriteOnly | QIODevice::Text | QIODevice::Truncate))
    {
        return;
    }

    QTextStream out(&file);
    out.setCodec("UTF-8");
    out << "# halcon-matching settings (UTF-8)\n";
    for (auto it = sections.constBegin(); it != sections.constEnd(); ++it)
    {
        if (it.value().isEmpty())
        {
            continue;
        }
        out << "\n[" << it.key() << "]\n";
        for (auto kv = it.value().constBegin(); kv != it.value().constEnd(); ++kv)
        {
            out << "\"" << escapeToml(kv.key()) << "\" = \"" << escapeToml(kv.value()) << "\"\n";
        }
    }
}

// 主题转 TOML 文本。
QString themeToToml(const ThemePalette& t)
{
    auto line = [](const QString& key, const QColor& color) {
        return QString("\"%1\" = \"%2\"\n").arg(key, color.name(QColor::HexRgb));
    };
    QString out;
    out += "[theme]\n";
    out += QString("\"name\" = \"%1\"\n").arg(escapeToml(t.displayName));
    out += QString("\"dark\" = \"%1\"\n").arg(t.dark ? "true" : "false");
    out += "\n[colors]\n";
    out += line("windowBackground", t.windowBackground);
    out += line("surface", t.surface);
    out += line("surfaceAlt", t.surfaceAlt);
    out += line("surfaceElevated", t.surfaceElevated);
    out += line("navBackground", t.navBackground);
    out += line("border", t.border);
    out += line("borderSubtle", t.borderSubtle);
    out += line("textPrimary", t.textPrimary);
    out += line("textSecondary", t.textSecondary);
    out += line("textMuted", t.textMuted);
    out += line("accent", t.accent);
    out += line("accentHover", t.accentHover);
    out += line("accentText", t.accentText);
    out += line("selectionBackground", t.selectionBackground);
    out += line("selectionText", t.selectionText);
    out += line("inputBackground", t.inputBackground);
    out += line("inputFocused", t.inputFocused);
    out += line("gridLine", t.gridLine);
    out += line("gridHeader", t.gridHeader);
    out += line("altRow", t.altRow);
    out += line("logBackground", t.logBackground);
    out += line("errorBackground", t.errorBackground);
    out += line("danger", t.danger);
    return out;
}
} // namespace

// ------------------- TitleBar -------------------

TitleBar::TitleBar(QWidget* parent)
    : QWidget(parent)
    , iconLabel_(nullptr)
    , testTab_(nullptr)
    , createTab_(nullptr)
    , logButton_(nullptr)
    , modelLabel_(nullptr)
    , modelCombo_(nullptr)
    , settingsButton_(nullptr)
    , minimizeButton_(nullptr)
    , maximizeButton_(nullptr)
    , closeButton_(nullptr)
{
    setObjectName("titleBar");
    setFixedHeight(40);

    auto* layout = new QHBoxLayout(this);
    layout->setContentsMargins(12, 0, 0, 0);
    layout->setSpacing(2);

    iconLabel_ = new QLabel("H", this);
    iconLabel_->setObjectName("appIcon");
    iconLabel_->setFixedSize(18, 18);
    iconLabel_->setAlignment(Qt::AlignCenter);

    testTab_ = createTabButton("测试", 76);
    createTab_ = createTabButton("创建模板", 100);
    testTab_->setCheckable(true);
    createTab_->setCheckable(true);
    testTab_->setChecked(true);
    connect(testTab_, &QPushButton::clicked, this, [this]() { emit pageRequested(0); });
    connect(createTab_, &QPushButton::clicked, this, [this]() { emit pageRequested(1); });

    logButton_ = createTabButton("日志", 60);
    connect(logButton_, &QPushButton::clicked, this, [this]() { emit logRequested(); });

    layout->addWidget(iconLabel_);
    layout->addSpacing(12);
    layout->addWidget(testTab_);
    layout->addWidget(createTab_);
    layout->addSpacing(8);
    layout->addWidget(logButton_);
    layout->addStretch(1);

    modelLabel_ = new QLabel("配置", this);
    modelLabel_->setObjectName("modelLabel");

    modelCombo_ = new QComboBox(this);
    modelCombo_->setObjectName("modelCombo");
    modelCombo_->setFixedWidth(210);


    settingsButton_ = createChromeButton("⚙", 40);
    minimizeButton_ = createChromeButton("─", 46);
    maximizeButton_ = createChromeButton("□", 46);
    closeButton_ = createChromeButton("✕", 46);
    closeButton_->setObjectName("closeButton");

    layout->addWidget(modelLabel_);
    layout->addWidget(modelCombo_);
    layout->addSpacing(8);
    layout->addWidget(settingsButton_);
    layout->addWidget(minimizeButton_);
    layout->addWidget(maximizeButton_);
    layout->addWidget(closeButton_);

    connect(minimizeButton_, &QPushButton::clicked, this, [this]() { window()->showMinimized(); });
    connect(maximizeButton_, &QPushButton::clicked, this, &TitleBar::toggleMaximize);
    connect(closeButton_, &QPushButton::clicked, this, [this]() { window()->close(); });
    connect(settingsButton_, &QPushButton::clicked, this, [this]() { emit settingsRequested(); });
    connect(modelCombo_, QOverload<int>::of(&QComboBox::currentIndexChanged), this, [this](int index) {
        emit modelChanged(index);
    });
}

// 创建窗口控制按钮。
QPushButton* TitleBar::createChromeButton(const QString& text, int width)
{
    auto* button = new QPushButton(text, this);
    button->setObjectName("chromeButton");
    button->setFixedSize(width, 40);
    button->setFlat(true);
    button->setCursor(Qt::PointingHandCursor);
    button->setFocusPolicy(Qt::NoFocus);
    return button;
}

// 创建页面标签按钮。
QPushButton* TitleBar::createTabButton(const QString& text, int width)
{
    auto* button = new QPushButton(text, this);
    button->setObjectName("navTab");
    button->setFixedSize(width, 28);
    button->setFlat(true);
    button->setCursor(Qt::PointingHandCursor);
    button->setFocusPolicy(Qt::NoFocus);
    return button;
}

// 更新页面标签选中状态。
void TitleBar::setCurrentPage(int index)
{
    testTab_->setChecked(index == 0);
    createTab_->setChecked(index == 1);
}

// 设置下拉框前的标签文字。
void TitleBar::setSelectorLabel(const QString& text)
{
    modelLabel_->setText(text);
}

// 显示模板项。
void TitleBar::setItems(const QStringList& names)
{
    const QSignalBlocker blocker(modelCombo_);
    modelCombo_->clear();
    modelCombo_->addItems(names);
}

// 当前下标。
int TitleBar::currentIndex() const
{
    return modelCombo_->currentIndex();
}

// 静默设置当前下标。
void TitleBar::setCurrentIndexSilently(int index)
{
    const QSignalBlocker blocker(modelCombo_);
    modelCombo_->setCurrentIndex(index);
}

// 显示/隐藏与模板匹配绑定的控件。
void TitleBar::setModelMatchingVisible(bool visible)
{
    testTab_->setVisible(visible);
    createTab_->setVisible(visible);
    logButton_->setVisible(visible);
    modelLabel_->setVisible(visible);
    modelCombo_->setVisible(visible);
}

// 最大化/还原切换。
void TitleBar::toggleMaximize()
{
    if (window()->isMaximized())
    {
        window()->showNormal();
    }
    else
    {
        window()->showMaximized();
    }
}

// 拖动窗口。
void TitleBar::mousePressEvent(QMouseEvent* event)
{
    if (event->button() == Qt::LeftButton && window()->windowHandle() != nullptr)
    {
        window()->windowHandle()->startSystemMove();
    }
    QWidget::mousePressEvent(event);
}

// 双击最大化/还原。
void TitleBar::mouseDoubleClickEvent(QMouseEvent* event)
{
    if (event->button() == Qt::LeftButton)
    {
        toggleMaximize();
    }
    QWidget::mouseDoubleClickEvent(event);
}

// ------------------- ElidedLabel -------------------

// 构造省略式标签。
ElidedLabel::ElidedLabel(const QString& text, QWidget* parent)
    : QLabel(text, parent)
{
    setToolTip(text);
    setMinimumWidth(0);
    setSizePolicy(QSizePolicy::Ignored, QSizePolicy::Preferred);
}

// 省略绘制。
void ElidedLabel::paintEvent(QPaintEvent* event)
{
    Q_UNUSED(event);
    QPainter painter(this);
    painter.setPen(palette().color(QPalette::WindowText));
    const QString elided = fontMetrics().elidedText(text(), Qt::ElideRight, width());
    painter.drawText(rect(), Qt::AlignLeft | Qt::AlignVCenter, elided);
}

// ------------------- FramelessDialog -------------------

// 构造无边框对话框。
FramelessDialog::FramelessDialog(QWidget* parent)
    : QDialog(parent)
{
    setWindowFlags(Qt::Window | Qt::FramelessWindowHint);
}

// 边缘缩放命中测试，让无边框窗口也能拖动边缘改变大小。
bool FramelessDialog::nativeEvent(const QByteArray& eventType, void* message, long* result)
{
    if (eventType == "windows_generic_MSG" || eventType == "windows_dispatcher_MSG")
    {
        auto* msg = static_cast<MSG*>(message);
        if (msg->message == WM_NCHITTEST)
        {
            const int border = 6;
            const LONG x = GET_X_LPARAM(msg->lParam);
            const LONG y = GET_Y_LPARAM(msg->lParam);
            RECT rect;
            ::GetWindowRect(reinterpret_cast<HWND>(winId()), &rect);

            const bool left = x >= rect.left && x < rect.left + border;
            const bool right = x <= rect.right && x > rect.right - border;
            const bool top = y >= rect.top && y < rect.top + border;
            const bool bottom = y <= rect.bottom && y > rect.bottom - border;

            if (top && left) { *result = HTTOPLEFT; return true; }
            if (top && right) { *result = HTTOPRIGHT; return true; }
            if (bottom && left) { *result = HTBOTTOMLEFT; return true; }
            if (bottom && right) { *result = HTBOTTOMRIGHT; return true; }
            if (left) { *result = HTLEFT; return true; }
            if (right) { *result = HTRIGHT; return true; }
            if (top) { *result = HTTOP; return true; }
            if (bottom) { *result = HTBOTTOM; return true; }
        }
    }
    return QDialog::nativeEvent(eventType, message, result);
}

// ------------------- CollapsibleCard -------------------

// 构造可折叠卡片。
CollapsibleCard::CollapsibleCard(const QString& title, QWidget* parent)
    : QWidget(parent)
    , header_(nullptr)
    , content_(nullptr)
    , spacer_(nullptr)
{
    setObjectName("card");
    auto* layout = new QVBoxLayout(this);
    layout->setContentsMargins(6, 2, 6, 2);
    layout->setSpacing(2);

    header_ = new QToolButton(this);
    header_->setObjectName("cardHeader");
    header_->setText(title);
    header_->setCheckable(true);
    header_->setChecked(true);
    header_->setToolButtonStyle(Qt::ToolButtonTextBesideIcon);
    header_->setArrowType(Qt::DownArrow);
    // 允许标题被压缩（窄面板时不再把整个卡片撑宽）
    header_->setSizePolicy(QSizePolicy::Ignored, QSizePolicy::Fixed);
    header_->setToolTip(title);
    header_->setCursor(Qt::PointingHandCursor);
    layout->addWidget(header_);

    content_ = new QWidget(this);
    layout->addWidget(content_, 1);
    // 收起时用一个可伸展的空白把标题留在顶部
    spacer_ = new QSpacerItem(0, 0, QSizePolicy::Minimum, QSizePolicy::Minimum);
    layout->addSpacerItem(spacer_);

    connect(header_, &QToolButton::toggled, this, &CollapsibleCard::setExpanded);
}

// 展开/收起。
void CollapsibleCard::setExpanded(bool expanded)
{
    header_->setChecked(expanded);
    header_->setArrowType(expanded ? Qt::DownArrow : Qt::RightArrow);
    content_->setVisible(expanded);
    spacer_->changeSize(0, expanded ? 0 : QWIDGETSIZE_MAX, QSizePolicy::Minimum,
                        expanded ? QSizePolicy::Minimum : QSizePolicy::Expanding);
    layout()->invalidate();
}

// 是否展开。
bool CollapsibleCard::isExpanded() const
{
    return header_->isChecked();
}

// ------------------- halconmatching -------------------

// 构造主窗口。
halconmatching::halconmatching(QWidget* parent)
    : QMainWindow(parent)
    , theme_(darkTheme())
    , titleBar_(nullptr)
    , featureStack_(nullptr)
    , pageStack_(nullptr)
    , statusLabel_(nullptr)
    , pixelLabel_(nullptr)
    , testPage_(nullptr)
    , createPage_(nullptr)
    , testCanvas_(nullptr)
    , createCanvas_(nullptr)
    , testImageTable_(nullptr)
    , testStepList_(nullptr)
    , testProgressLabel_(nullptr)
    , createStepList_(nullptr)
    , createProgressLabel_(nullptr)
    , logView_(nullptr)
    , logDialog_(nullptr)
    , logHeader_(nullptr)
    , currentModel_(0)
    , loadingSettings_(false)
    , saveTimer_(nullptr)
    , testRoiSelecting_(false)
    , testRoiRow1_(743.804)
    , testRoiCol1_(634.732)
    , testRoiRow2_(2215.710)
    , testRoiCol2_(2408.170)
    , createRoiSelecting_(false)
    , createRoiRow1_(0)
    , createRoiCol1_(0)
    , createRoiRow2_(20000)
    , createRoiCol2_(20000)
    , busy_(false)
    , batchRunning_(false)
    , batchStop_(false)
    , organizerSrcEdit_(nullptr)
    , organizerDstEdit_(nullptr)
    , organizerModeCombo_(nullptr)
    , organizerGroupCombo_(nullptr)
    , organizerProductCheck_(nullptr)
    , organizerRenameInnerCheck_(nullptr)
    , organizerTable_(nullptr)
    , organizerStatusLabel_(nullptr)
{
    setWindowTitle("halconmatching");
    setWindowFlags(Qt::Window | Qt::FramelessWindowHint);
    setMinimumSize(1080, 680);
    resize(1440, 900);

    auto* central = new QWidget(this);
    central->setObjectName("centralWidget");
    auto* rootLayout = new QVBoxLayout(central);
    rootLayout->setContentsMargins(0, 0, 0, 0);
    rootLayout->setSpacing(0);

    titleBar_ = new TitleBar(central);
    pageStack_ = new QStackedWidget(central);
    pageStack_->setObjectName("pageStack");
    testPage_ = createTestPage();
    createPage_ = createCreatePage();
    pageStack_->addWidget(testPage_);
    pageStack_->addWidget(createPage_);

    // 功能区：右侧功能栏切换不同功能的界面（模板匹配 = 现有页面）
    featureStack_ = new QStackedWidget(central);
    featureStack_->setObjectName("featureStack");
    featureStack_->addWidget(pageStack_);
    featureStack_->addWidget(createOrganizerPage());

    auto* contentRow = new QHBoxLayout;
    contentRow->setContentsMargins(0, 0, 0, 0);
    contentRow->setSpacing(0);
    contentRow->addWidget(createFeatureBar());
    contentRow->addWidget(featureStack_, 1);

    rootLayout->addWidget(titleBar_);
    rootLayout->addLayout(contentRow, 1);
    setCentralWidget(central);

    auto* bar = new QStatusBar(this);
    bar->setObjectName("statusBar");
    bar->setFixedHeight(30);
    bar->setSizeGripEnabled(false);
    statusLabel_ = new QLabel("状态: 就绪 | HALCON 20.11.1.0 引擎已加载", bar);
    pixelLabel_ = new QLabel("像素值: -- | Row: -- Col: --", bar);
    pixelLabel_->setObjectName("pixelLabel");
    bar->addWidget(statusLabel_, 1);
    bar->addPermanentWidget(pixelLabel_);
    setStatusBar(bar);

    connect(titleBar_, &TitleBar::pageRequested, this, [this](int index) {
        pageStack_->setCurrentIndex(index);
        titleBar_->setCurrentPage(index);
    });

    // 共享运行日志窗口（非模态，可随时关闭）
    logDialog_ = new FramelessDialog(this);
    logDialog_->resize(820, 460);
    logDialog_->setModal(false);

    auto* logRoot = new QVBoxLayout(logDialog_);
    logRoot->setContentsMargins(0, 0, 0, 0);
    logRoot->setSpacing(0);

    // 自定义标题栏：标题 + 清空(垃圾桶) + 关闭
    logHeader_ = new QWidget(logDialog_);
    logHeader_->setObjectName("logHeader");
    logHeader_->setFixedHeight(32);
    logHeader_->installEventFilter(this);
    auto* logHeaderLayout = new QHBoxLayout(logHeader_);
    logHeaderLayout->setContentsMargins(10, 0, 4, 0);
    logHeaderLayout->setSpacing(2);
    auto* logTitle = new QLabel("运行日志", logHeader_);
    logTitle->setObjectName("logTitle");
    logHeaderLayout->addWidget(logTitle);
    logHeaderLayout->addStretch(1);

    auto* clearLogButton = new QToolButton(logHeader_);
    clearLogButton->setObjectName("logToolButton");
    clearLogButton->setIcon(style()->standardIcon(QStyle::SP_TrashIcon));
    clearLogButton->setIconSize(QSize(16, 16));
    clearLogButton->setFixedSize(28, 26);
    clearLogButton->setToolTip("清空日志");
    clearLogButton->setCursor(Qt::PointingHandCursor);

    auto* closeLogButton = new QToolButton(logHeader_);
    closeLogButton->setObjectName("logCloseButton");
    closeLogButton->setText("✕");
    closeLogButton->setFixedSize(28, 26);
    closeLogButton->setToolTip("关闭");
    closeLogButton->setCursor(Qt::PointingHandCursor);

    logHeaderLayout->addWidget(clearLogButton);
    logHeaderLayout->addWidget(closeLogButton);
    logRoot->addWidget(logHeader_);

    auto* logLayout = new QVBoxLayout;
    logLayout->setContentsMargins(10, 8, 10, 10);
    logView_ = new QPlainTextEdit(logDialog_);
    logView_->setReadOnly(true);
    // 只保留最近 5000 行，避免长时间运行占用内存
    logView_->setMaximumBlockCount(5000);
    new LogHighlighter(logView_->document());
    logView_->setFont(QFont("Consolas", 9));
    logView_->setStyleSheet("QPlainTextEdit { background: #1e1e1e; color: #d4d4d4; border: 1px solid #3f3f46; border-radius: 6px; padding: 8px; selection-background-color: #2f3b4d; }");
    logLayout->addWidget(logView_);
    auto* gripRow = new QHBoxLayout;
    gripRow->addStretch(1);
    gripRow->addWidget(new QSizeGrip(logDialog_));
    logLayout->addLayout(gripRow);
    logRoot->addLayout(logLayout, 1);

    connect(closeLogButton, &QToolButton::clicked, logDialog_, &QWidget::hide);
    connect(clearLogButton, &QToolButton::clicked, this, [this]() { logView_->clear(); });
    connect(titleBar_, &TitleBar::settingsRequested, this, [this]() {
        const QStringList modelNames = templateNames_;
        // 各模板当前的模板文件路径与匹配文件名（用于模板配置页显示）
        QStringList modelShmPaths;
        QStringList modelMatchFileNames;
        const auto currentSections = readToml(settingsPath());
        for (int i = 0; i < modelProfiles().size(); ++i)
        {
            const auto testSection = currentSections.value(QString("model%1.test").arg(i));
            modelShmPaths << testSection.value("模板文件 (.shm):");
            modelMatchFileNames << testSection.value("批量关键词:");
        }
        SettingsDialog dialog(themes_, theme_.id, modelNames, modelShmPaths, modelMatchFileNames, this);
        applyTitleBarTheme(&dialog, theme_.dark);
        connect(&dialog, &SettingsDialog::themeSelected, this, [this](const QString& id) {
            applyTheme(themeById(id));
            auto sections = readToml(settingsPath());
            sections["app"]["theme"] = id;
            writeToml(settingsPath(), sections);
        });
        connect(&dialog, &SettingsDialog::modelConfigChanged, this, [this](int index, const QString& name, const QString& shmPath, const QString& matchFileName) {
            auto sections = readToml(settingsPath());
            if (!name.isEmpty())
            {
                templateNames_[index] = name;
                sections[QString("model%1").arg(index)]["name"] = name;
            }
            if (!shmPath.isEmpty())
            {
                sections[QString("model%1.test").arg(index)]["模板文件 (.shm):"] = shmPath;
                sections[QString("model%1.create").arg(index)]["模板保存路径:"] = shmPath;
            }
            sections[QString("model%1.test").arg(index)]["批量关键词:"] = matchFileName;
            writeToml(settingsPath(), sections);
            if (index == currentModel_)
            {
                loadModelSettings(index);
            }
            refreshTitleBarItems();
            refreshImageList(paramText("测试图片目录:"));
        });
        dialog.exec();
    });

    connect(titleBar_, &TitleBar::logRequested, this, [this]() {
        logDialog_->show();
        logDialog_->raise();
        logDialog_->activateWindow();
    });

    // 从 themes 目录加载主题（TOML），并按上次选择应用
    loadThemes();
    const auto startupSections = readToml(QCoreApplication::applicationDirPath() + "/halcon_matching_settings.toml");
    applyTheme(themeById(startupSections.value("app").value("theme", "dark")));
    initSettings();
}

// 析构。
halconmatching::~halconmatching()
{
    if (saveTimer_) saveTimer_->stop();
    saveModelSettings(currentModel_);
    ImageOrganizer::cleanupStaging();
}

// 当前型号配置。
const ModelProfile& halconmatching::currentProfile() const
{
    const int index = qBound(0, currentModel_, modelProfiles().size() - 1);
    return modelProfiles()[index];
}

// 更新当前测试目录并刷新图片列表。
void halconmatching::updateTestDirectory(const QString& directory)
{
    const QString normalized = QDir::fromNativeSeparators(directory.trimmed());
    if (normalized.isEmpty()) return;

    if (auto* edit = qobject_cast<QLineEdit*>(testParams_.value("测试图片目录:")))
    {
        if (QDir::fromNativeSeparators(edit->text().trimmed()).compare(normalized, Qt::CaseInsensitive) != 0)
        {
            edit->setText(QDir::toNativeSeparators(normalized));
        }
    }

    refreshImageList(normalized);
}

// 日志窗口标题栏拖动。
bool halconmatching::eventFilter(QObject* watched, QEvent* event)
{
    if (logDialog_ && watched == logHeader_ && event->type() == QEvent::MouseButtonPress)
    {
        auto* mouseEvent = static_cast<QMouseEvent*>(event);
        if (mouseEvent->button() == Qt::LeftButton && logDialog_->windowHandle())
        {
            logDialog_->windowHandle()->startSystemMove();
            return true;
        }
    }
    return QMainWindow::eventFilter(watched, event);
}

// 无边框窗口的边缘缩放。
bool halconmatching::nativeEvent(const QByteArray& eventType, void* message, long* result)
{
    if ((eventType == "windows_generic_MSG" || eventType == "windows_dispatcher_MSG") && !isMaximized())
    {
        auto* msg = static_cast<MSG*>(message);
        if (msg->message == WM_NCHITTEST)
        {
            const int border = 6;
            const LONG x = GET_X_LPARAM(msg->lParam);
            const LONG y = GET_Y_LPARAM(msg->lParam);
            RECT rect;
            ::GetWindowRect(reinterpret_cast<HWND>(winId()), &rect);

            const bool left = x >= rect.left && x < rect.left + border;
            const bool right = x <= rect.right && x > rect.right - border;
            const bool top = y >= rect.top && y < rect.top + border;
            const bool bottom = y <= rect.bottom && y > rect.bottom - border;

            if (top && left) { *result = HTTOPLEFT; return true; }
            if (top && right) { *result = HTTOPRIGHT; return true; }
            if (bottom && left) { *result = HTBOTTOMLEFT; return true; }
            if (bottom && right) { *result = HTBOTTOMRIGHT; return true; }
            if (left) { *result = HTLEFT; return true; }
            if (right) { *result = HTRIGHT; return true; }
            if (top) { *result = HTTOP; return true; }
            if (bottom) { *result = HTBOTTOM; return true; }
        }
    }
    return QMainWindow::nativeEvent(eventType, message, result);
}

// ------------------- 主题与通用控件 -------------------

// 从 themes 目录加载全部主题文件。
void halconmatching::loadThemes()
{
    const QString dirPath = QCoreApplication::applicationDirPath() + "/themes";
    QDir dir(dirPath);
    if (!dir.exists())
    {
        dir.mkpath(".");
    }

    QStringList files = dir.entryList({ "*.toml" }, QDir::Files, QDir::Name);
    if (files.isEmpty())
    {
        // 生成默认主题文件，用户可复制修改来自定义主题
        const QVector<ThemePalette> defaults = { darkTheme(), lightTheme() };
        for (const ThemePalette& t : defaults)
        {
            QFile file(dirPath + "/" + t.id + ".toml");
            if (file.open(QIODevice::WriteOnly | QIODevice::Text))
            {
                file.write(themeToToml(t).toUtf8());
            }
        }
        files = dir.entryList({ "*.toml" }, QDir::Files, QDir::Name);
    }

    themes_.clear();
    for (const QString& file : files)
    {
        const auto sections = readToml(dirPath + "/" + file);
        const QString id = QFileInfo(file).completeBaseName();
        ThemePalette t = id.startsWith("light", Qt::CaseInsensitive) ? lightTheme() : darkTheme();
        t.id = id;
        const auto meta = sections.value("theme");
        if (meta.contains("name")) t.displayName = meta.value("name");
        if (meta.contains("dark")) t.dark = meta.value("dark") != "false";
        const auto colors = sections.value("colors");
        for (auto it = colors.constBegin(); it != colors.constEnd(); ++it)
        {
            applyThemeColor(t, it.key(), it.value());
        }
        themes_ << t;
    }

    if (themes_.isEmpty())
    {
        themes_ << darkTheme() << lightTheme();
    }
}

// 按标识查找主题。
ThemePalette halconmatching::themeById(const QString& id) const
{
    for (const ThemePalette& t : themes_)
    {
        if (t.id == id) return t;
    }
    // 兼容旧配置
    if (id == "light")
    {
        for (const ThemePalette& t : themes_) if (!t.dark) return t;
    }
    if (id == "dark")
    {
        for (const ThemePalette& t : themes_) if (t.dark) return t;
    }
    return themes_.isEmpty() ? darkTheme() : themes_.first();
}

// 主题变化后刷新结果表颜色。
void halconmatching::refreshResultColors()
{
    if (!testImageTable_) return;
    for (int row = 0; row < testImageTable_->rowCount(); ++row)
    {
        auto* item = testImageTable_->item(row, 2);
        if (!item) continue;
        const QString text = item->text();
        if (text == "成功") item->setForeground(theme_.textSecondary);
        else if (text != "-") item->setForeground(theme_.danger);
    }
}

// 应用主题样式。
void halconmatching::applyTheme(const ThemePalette& theme)
{
    theme_ = theme;
    const ThemePalette& t = theme_;

    QString css;
    css += "QWidget { color: " + t.textPrimary.name() + "; font-family: 'Microsoft YaHei UI'; font-size: 9pt; }";
    css += "QMainWindow, QWidget#centralWidget, QWidget#page, QStackedWidget#pageStack { background: " + t.windowBackground.name() + "; }";
    css += "QWidget#titleBar { background: " + t.surface.name() + "; border-bottom: 1px solid " + t.borderSubtle.name() + "; }";
    css += "QLabel#appIcon { background: " + t.accent.name() + "; color: " + t.textPrimary.name() + "; border-radius: 4px; font-weight: bold; }";
    css += "QLabel#modelLabel { color: " + t.textSecondary.name() + "; padding-right: 4px; }";
    css += "QPushButton#navTab { background: transparent; border: none; border-bottom: 2px solid transparent; color: " + t.textSecondary.name() + "; font-weight: bold; }";
    css += "QPushButton#navTab:hover { background: " + t.surfaceAlt.name() + "; }";
    css += "QPushButton#navTab:checked { color: " + t.textPrimary.name() + "; border-bottom: 2px solid " + t.accent.name() + "; }";
    css += "QPushButton#chromeButton { background: transparent; border: none; color: " + t.textSecondary.name() + "; }";
    css += "QPushButton#chromeButton:hover { background: " + t.surfaceAlt.name() + "; }";
    css += "QPushButton#closeButton { background: transparent; border: none; color: " + t.textSecondary.name() + "; }";
    css += "QPushButton#closeButton:hover { background: #e81123; color: white; }";
    css += "QComboBox#modelCombo { background: " + t.inputBackground.name() + "; border: 1px solid " + t.border.name() + "; border-radius: 4px; padding: 2px 6px; color: " + t.textPrimary.name() + "; }";
    css += "QComboBox QAbstractItemView { background: " + t.surface.name() + "; color: " + t.textPrimary.name() + "; selection-background-color: " + t.selectionBackground.name() + "; selection-color: " + t.selectionText.name() + "; }";
    css += "QPushButton#renameButton { background: " + t.surfaceAlt.name() + "; border: 1px solid " + t.border.name() + "; border-radius: 4px; color: " + t.textSecondary.name() + "; }";
    css += "QPushButton#renameButton:hover { background: " + t.windowBackground.name() + "; }";
    css += "QStatusBar { background: " + t.surface.name() + "; border-top: 1px solid " + t.borderSubtle.name() + "; }";
    css += "QStatusBar::item { border: none; }";
    css += "QStatusBar QLabel { color: " + t.textSecondary.name() + "; }";
    css += "QLabel#pixelLabel { color: " + t.textMuted.name() + "; font-family: Consolas; font-weight: bold; padding-right: 8px; }";
    css += "QWidget#pathPanel { background: " + t.surface.name() + "; border-bottom: 1px solid " + t.borderSubtle.name() + "; }";
    css += "QLabel#fieldLabel { color: " + t.textSecondary.name() + "; }";
    css += "QLineEdit { background: " + t.inputBackground.name() + "; border: 1px solid transparent; border-radius: 4px; padding: 3px 6px; color: " + t.textPrimary.name() + "; }";
    css += "QLineEdit:focus { border: 1px solid " + t.accent.name() + "; background: " + t.inputFocused.name() + "; }";
    css += "QComboBox { background: " + t.inputBackground.name() + "; border: 1px solid transparent; border-radius: 4px; padding: 2px 6px; color: " + t.textPrimary.name() + "; }";
    css += "QPushButton { background: " + t.surfaceAlt.name() + "; border: 1px solid " + t.border.name() + "; border-radius: 4px; padding: 4px 12px; color: " + t.textPrimary.name() + "; }";
    css += "QPushButton:hover { background: " + t.surface.name() + "; }";
    css += "QPushButton#smallButton { background: " + t.surface.name() + "; border: 1px solid " + t.border.name() + "; border-radius: 4px; padding: 3px 10px; color: " + t.textSecondary.name() + "; }";
    css += "QPushButton#smallButton:hover { background: " + t.surfaceAlt.name() + "; color: " + t.textPrimary.name() + "; }";
    css += "QPushButton#smallButton:disabled { color: " + t.border.name() + "; }";
    css += "QPushButton#primaryButton { background: " + t.accent.name() + "; border: none; border-radius: 4px; padding: 4px 10px; color: " + t.textPrimary.name() + "; font-weight: bold; }";
    css += "QPushButton#primaryButton:hover { background: " + t.accentHover.name() + "; }";
    css += "QPushButton#primaryButton:disabled { background: " + t.border.name() + "; }";
    css += "QPushButton#dangerButton { background: " + t.errorBackground.name() + "; border: none; border-radius: 4px; padding: 4px 10px; color: " + t.danger.name() + "; }";
    css += "QPushButton#dangerButton:disabled { color: " + t.border.name() + "; }";
    css += "QWidget#card { background: " + t.surface.name() + "; border: 1px solid " + t.borderSubtle.name() + "; border-radius: 6px; }";
    css += "QToolButton#cardHeader { border: none; background: transparent; color: " + t.textPrimary.name() + "; font-weight: bold; text-align: left; padding: 0; }";
    css += "QToolButton#cardHeader:hover { color: " + t.accent.name() + "; }";
    css += "QScrollArea#leftPanel, QWidget#leftContent, QWidget#centerPanel, QWidget#rightPanel { background: " + t.windowBackground.name() + "; }";
    css += "QSplitter::handle { background: " + t.borderSubtle.name() + "; }";
    css += "QScrollBar:vertical { background: transparent; width: 6px; margin: 1px; }";
    css += "QScrollBar::handle:vertical { background: " + t.border.name() + "; border-radius: 3px; min-height: 24px; }";
    css += "QScrollBar::handle:vertical:hover { background: " + t.textMuted.name() + "; }";
    css += "QScrollBar:horizontal { background: transparent; height: 6px; margin: 1px; }";
    css += "QScrollBar::handle:horizontal { background: " + t.border.name() + "; border-radius: 3px; min-width: 24px; }";
    css += "QScrollBar::handle:horizontal:hover { background: " + t.textMuted.name() + "; }";
    css += "QScrollBar::add-line, QScrollBar::sub-line { width: 0; height: 0; }";
    css += "QScrollBar::add-page, QScrollBar::sub-page { background: none; }";
    css += "QListWidget, QTableWidget, QPlainTextEdit { background: " + t.surface.name() + "; border: 1px solid " + t.borderSubtle.name() + "; border-radius: 4px; color: " + t.textSecondary.name() + "; alternate-background-color: " + t.altRow.name() + "; }";
    css += "QListWidget::item { height: 26px; padding-left: 4px; }";
    css += "QListWidget::item:selected { background: " + t.selectionBackground.name() + "; color: " + t.selectionText.name() + "; }";
    css += "QTabWidget::pane { border: 1px solid " + t.borderSubtle.name() + "; background: " + t.surface.name() + "; }";
    css += "QTabBar::tab { background: " + t.gridHeader.name() + "; color: " + t.textSecondary.name() + "; padding: 6px 16px; border: none; }";
    css += "QTabBar::tab:selected { background: " + t.surface.name() + "; color: " + t.accent.name() + "; border-bottom: 2px solid " + t.accent.name() + "; }";
    css += "QHeaderView::section { background: " + t.gridHeader.name() + "; color: " + t.textSecondary.name() + "; border: none; border-bottom: 1px solid " + t.gridLine.name() + "; padding: 4px 6px; }";
    css += "QTableWidget { gridline-color: transparent; border: none; background: " + t.surface.name() + "; }";
    css += "QTableWidget::item { border: none; padding: 2px 6px; }";
    css += "QTableWidget::item:selected { background: " + t.selectionBackground.name() + "; color: " + t.selectionText.name() + "; }";
    css += "QHeaderView { background: transparent; border: none; }";
    css += "QDoubleSpinBox { background: " + t.inputBackground.name() + "; border: 1px solid transparent; border-radius: 4px; padding: 2px 6px; color: " + t.textPrimary.name() + "; }";
    css += "QDoubleSpinBox:focus { border: 1px solid " + t.accent.name() + "; }";
    css += "QLabel#canvas { background: #111827; color: " + t.textPrimary.name() + "; border-radius: 4px; }";
    css += "QDialog, QMessageBox, QInputDialog { background: " + t.windowBackground.name() + "; color: " + t.textPrimary.name() + "; }";
    css += "QDialog QLabel, QMessageBox QLabel, QInputDialog QLabel { color: " + t.textPrimary.name() + "; }";
    css += "QToolTip { background: " + t.surface.name() + "; color: " + t.textPrimary.name() + "; border: 1px solid " + t.border.name() + "; padding: 3px; }";
    css += "QListWidget#settingsCategories { background: " + t.surface.name() + "; border: none; border-right: 1px solid " + t.borderSubtle.name() + "; padding: 8px; }";
    css += "QListWidget#settingsCategories::item { height: 32px; padding-left: 8px; border-radius: 4px; }";
    css += "QListWidget#settingsCategories::item:selected { background: " + t.selectionBackground.name() + "; color: " + t.selectionText.name() + "; }";
    css += "QLabel#settingsPageTitle { font-size: 16pt; font-weight: bold; }";
    css += "QLabel#settingTitle { font-weight: bold; }";
    css += "QLabel#settingDescription { color: " + t.textSecondary.name() + "; }";
    css += "QWidget#settingsRow { border-bottom: 1px solid " + t.borderSubtle.name() + "; }";
    css += "QWidget#logHeader { background: " + t.surface.name() + "; border-bottom: 1px solid " + t.borderSubtle.name() + "; }";
    css += "QLabel#logTitle { color: " + t.textPrimary.name() + "; font-weight: bold; }";
    css += "QToolButton#logToolButton, QToolButton#logCloseButton { background: transparent; border: none; color: " + t.textSecondary.name() + "; border-radius: 4px; }";
    css += "QToolButton#logToolButton:hover { background: " + t.surfaceAlt.name() + "; }";
    css += "QToolButton#logCloseButton:hover { background: #e81123; color: white; }";
    css += "QWidget#canvasHeader { background: " + t.surface.name() + "; border: 1px solid " + t.borderSubtle.name() + "; border-radius: 4px; }";
    css += "QLabel#stepTitle { color: " + t.textSecondary.name() + "; font-weight: bold; }";
    css += "QWidget#featureBar { background: " + t.windowBackground.name() + "; }";
    css += "QToolButton#featureButton { background: transparent; border: none; border-right: 3px solid transparent; color: " + t.textSecondary.name() + "; padding: 1px; font-size: 7pt; }";
    css += "QToolButton#featureButton:hover { background: " + t.surfaceAlt.name() + "; color: " + t.textPrimary.name() + "; }";
    css += "QToolButton#featureButton:checked { background: " + t.surfaceAlt.name() + "; border-right: 3px solid " + t.accent.name() + "; color: " + t.textPrimary.name() + "; }";
    setStyleSheet(css);
    applyTitleBarTheme(this, t.dark);
    // 画布背景跟随主题：深色主题深底，浅色主题浅灰
    const QColor canvasBackground = t.dark ? QColor(17, 24, 39) : QColor(245, 246, 248);
    if (testCanvas_) testCanvas_->setBackgroundColor(canvasBackground);
    if (createCanvas_) createCanvas_->setBackgroundColor(canvasBackground);
    refreshResultColors();
}

// 创建右侧功能栏（竖排按钮，类似 VS Code 活动栏）。
QWidget* halconmatching::createFeatureBar()
{
    auto* bar = new QWidget;
    bar->setObjectName("featureBar");
    bar->setFixedWidth(36);
    auto* layout = new QVBoxLayout(bar);
    layout->setContentsMargins(0, 0, 0, 0);
    layout->setSpacing(0);

    // 功能列表：名称 + 对应界面下标（0 = 模板匹配，1 = 占位页）；加新功能在这里加一行即可
    const QVector<QPair<QString, int>> features = {
        { "模板匹配", 0 },
        { "图像整理", 1 },
    };
    featureButtons_.clear();
    for (int i = 0; i < features.size(); ++i)
    {
        auto* button = new QToolButton(bar);
        button->setObjectName("featureButton");
        // 竖排文字：每个字一行
        QString verticalText;
        for (const QChar ch : features[i].first) verticalText += QString(ch) + "\n";
        verticalText.chop(1);
        button->setText(verticalText);
        button->setCheckable(true);
        button->setChecked(i == 0);
        button->setCursor(Qt::PointingHandCursor);
        button->setFixedSize(36, 68);
        button->setToolTip(features[i].first);
        const int pageIndex = features[i].second;
        connect(button, &QToolButton::clicked, this, [this, i, pageIndex]() {
            for (int j = 0; j < featureButtons_.size(); ++j)
            {
                featureButtons_[j]->setChecked(j == i);
            }
            featureStack_->setCurrentIndex(pageIndex);
            // 页面标签、日志、模板选择只在模板匹配页显示
            titleBar_->setModelMatchingVisible(pageIndex == 0);
        });
        featureButtons_ << button;
        layout->addWidget(button);
    }
    layout->addStretch(1);
    return bar;
}

// 创建可折叠参数卡片。
CollapsibleCard* halconmatching::createCard(const QString& title)
{
    return new CollapsibleCard(title);
}

// 创建两列参数表格。
QGridLayout* halconmatching::createParamGrid(QWidget* owner, int rows)
{
    QWidget* host = owner;
    if (auto* card = qobject_cast<CollapsibleCard*>(owner))
    {
        host = card->content();
    }
    auto* grid = new QGridLayout(host);
    grid->setContentsMargins(10, 2, 10, 6);
    grid->setHorizontalSpacing(8);
    grid->setVerticalSpacing(4);
    grid->setColumnStretch(0, 3);
    grid->setColumnStretch(1, 2);
    for (int i = 0; i < rows; ++i)
    {
        grid->setRowMinimumHeight(i, 26);
    }
    return grid;
}

// 添加一行参数。
void halconmatching::addParamRow(QGridLayout* grid, int row, const QString& label, QWidget* editor)
{
    auto* lbl = new ElidedLabel(label);
    lbl->setObjectName("fieldLabel");
    editor->setSizePolicy(QSizePolicy::Expanding, QSizePolicy::Fixed);
    editor->setMinimumWidth(60);
    grid->addWidget(lbl, row, 0);
    grid->addWidget(editor, row, 1);
}

// 创建数字输入框。
QDoubleSpinBox* halconmatching::createNumber(double value, double min, double max, int decimals)
{
    auto* box = new QDoubleSpinBox;
    box->setDecimals(decimals);
    box->setRange(min, max);
    box->setValue(value);
    box->setSingleStep(decimals <= 0 ? 1.0 : (decimals == 1 ? 0.1 : (decimals == 2 ? 0.01 : 0.001)));
    box->setButtonSymbols(QAbstractSpinBox::NoButtons);
    box->setFixedHeight(24);
    return box;
}

// 创建小号扁平按钮。
QPushButton* halconmatching::createSmallButton(const QString& text)
{
    auto* button = new QPushButton(text);
    button->setObjectName("smallButton");
    button->setCursor(Qt::PointingHandCursor);
    button->setFocusPolicy(Qt::NoFocus);
    return button;
}

// 更新按钮可用性。
void halconmatching::updateButtonsEnabled()
{
    const QList<QPushButton*> all = findChildren<QPushButton*>();
    for (auto* button : all)
    {
        if (button->objectName() == "smallButton" || button->objectName() == "primaryButton" || button->objectName() == "dangerButton")
        {
            button->setEnabled(!busy_);
        }
    }

    // 批量运行期间允许点击“停止批量”
    if (testStopButton_)
    {
        testStopButton_->setEnabled(batchRunning_);
    }
}

// ------------------- 测试页 -------------------

// 创建测试页面。
QWidget* halconmatching::createTestPage()
{
    auto* page = new QWidget;
    page->setObjectName("page");
    auto* root = new QVBoxLayout(page);
    root->setContentsMargins(0, 0, 0, 0);
    root->setSpacing(0);

    // 顶部路径输入区
    auto* top = new QWidget(page);
    top->setObjectName("pathPanel");
    top->setFixedHeight(46);
    auto* pathGrid = new QGridLayout(top);
    pathGrid->setContentsMargins(10, 6, 10, 6);
    pathGrid->setHorizontalSpacing(6);
    pathGrid->setVerticalSpacing(4);
    pathGrid->setColumnStretch(1, 1);

    auto* imageDir = new QLineEdit("", top);

    auto* dirLabel = new QLabel("测试图片目录:", top);
    dirLabel->setObjectName("fieldLabel");
    auto* dirButtons = new QWidget(top);
    auto* dirButtonsLayout = new QHBoxLayout(dirButtons);
    dirButtonsLayout->setContentsMargins(0, 0, 0, 0);
    dirButtonsLayout->setSpacing(4);
    auto* chooseDirButton = createSmallButton("选择目录...");
    dirButtonsLayout->addWidget(chooseDirButton);
    pathGrid->addWidget(dirLabel, 0, 0);
    pathGrid->addWidget(imageDir, 0, 1);
    pathGrid->addWidget(dirButtons, 0, 2);

    root->addWidget(top);

    // 路径区按钮
    connect(chooseDirButton, &QPushButton::clicked, this, [this, imageDir]() {
        const QString dir = QFileDialog::getExistingDirectory(this, "选择测试图片目录", imageDir->text());
        if (dir.isEmpty()) return;
        imageDir->setText(QDir::toNativeSeparators(dir));
        updateTestDirectory(dir);
    });
    // 手动输入目录后按回车或失去焦点时刷新图片列表
    connect(imageDir, &QLineEdit::editingFinished, this, [this, imageDir]() {
        const QString dir = imageDir->text().trimmed();
        if (!dir.isEmpty()) updateTestDirectory(dir);
    });

    // 三栏主体
    auto* splitter = new QSplitter(Qt::Horizontal, page);
    splitter->setHandleWidth(5);

    // 左：参数区
    auto* leftScroll = new QScrollArea(splitter);
    leftScroll->setObjectName("leftPanel");
    leftScroll->setWidgetResizable(true);
    leftScroll->setHorizontalScrollBarPolicy(Qt::ScrollBarAlwaysOff);
    leftScroll->setFrameShape(QFrame::NoFrame);
    leftScroll->setMinimumWidth(260);
    auto* leftContent = new QWidget;
    leftContent->setObjectName("leftContent");
    auto* leftLayout = new QVBoxLayout(leftContent);
    leftLayout->setContentsMargins(10, 10, 0, 10);
    leftLayout->setSpacing(8);

    auto* preCard = createCard("1. 图像预处理参数");
    auto* preGrid = createParamGrid(preCard, 4);
    addParamRow(preGrid, 0, "灰度阈值下限 (MinGray):", createNumber(0, 0, 255, 0));
    addParamRow(preGrid, 1, "灰度阈值上限 (MaxGray):", createNumber(100, 0, 255, 0));
    addParamRow(preGrid, 2, "开运算半径 (Opening):", createNumber(15, 0, 500, 1));
    addParamRow(preGrid, 3, "闭运算半径 (Closing):", createNumber(5, 0, 500, 1));
    leftLayout->addWidget(preCard);

    auto* regionCard = createCard("2. 区域筛选参数 (connection + select_shape)");
    auto* regionGrid = createParamGrid(regionCard, 4);
    addParamRow(regionGrid, 0, "宽度下限 (WidthMin):", createNumber(0, 0, 1000000000, 0));
    addParamRow(regionGrid, 1, "宽度上限 (WidthMax):", createNumber(0, 0, 1000000000, 0));
    addParamRow(regionGrid, 2, "面积下限 (AreaMin):", createNumber(0, 0, 1000000000, 0));
    addParamRow(regionGrid, 3, "面积上限 (AreaMax):", createNumber(0, 0, 1000000000, 0));
    leftLayout->addWidget(regionCard);

    auto* scaleCard = createCard("3. 缩放图像参数 (scale_image)");
    auto* scaleGrid = createParamGrid(scaleCard, 2);
    addParamRow(scaleGrid, 0, "缩放倍数 (Mult):", createNumber(2, -100, 100, 3));
    addParamRow(scaleGrid, 1, "偏移量 (Add):", createNumber(0, -1e12, 1e12, 2));
    leftLayout->addWidget(scaleCard);

    auto* matchCard = createCard("4. 形状匹配参数 (find_scaled_shape_model)");
    auto* matchGrid = createParamGrid(matchCard, 9);
    addParamRow(matchGrid, 0, "起始角度 (AngleStart °):", createNumber(0, -360, 360, 1));
    addParamRow(matchGrid, 1, "角度范围 (AngleExtent °):", createNumber(90, 1, 360, 1));
    addParamRow(matchGrid, 2, "最小尺度 (ScaleMin):", createNumber(0.93, 0.01, 10, 3));
    addParamRow(matchGrid, 3, "最大尺度 (ScaleMax):", createNumber(1.07, 0.01, 10, 3));
    addParamRow(matchGrid, 4, "最小匹配分数 (MinScore):", createNumber(0.20, 0.01, 1.00, 2));
    addParamRow(matchGrid, 5, "最大匹配个数 (NumMatches):", createNumber(1, 0, 100, 0));
    addParamRow(matchGrid, 6, "最大重叠 (MaxOverlap):", createNumber(0.50, 0, 1, 2));
    addParamRow(matchGrid, 7, "金字塔层数上限 (NumLevels):", createNumber(7, 0, 100, 0));
    addParamRow(matchGrid, 8, "搜索贪婪度 (Greediness):", createNumber(0.75, 0.01, 1.00, 2));
    leftLayout->addWidget(matchCard);

    auto* actionCard = createCard("测试执行控制");
    auto* actionGrid = new QGridLayout(actionCard->content());
    actionGrid->setContentsMargins(10, 2, 10, 6);
    actionGrid->setSpacing(6);
    auto* stepButton = createSmallButton("单步执行");
    stepButton->setObjectName("primaryButton");
    auto* resetButton = createSmallButton("重置步骤");
    auto* runAllButton = createSmallButton("执行当前图全部步骤");
    runAllButton->setObjectName("primaryButton");
    auto* batchButton = createSmallButton("批量匹配目录");
    testStopButton_ = createSmallButton("停止批量");
    auto* stopButton = testStopButton_;
    stopButton->setObjectName("dangerButton");
    stopButton->setEnabled(false);
    testProgressLabel_ = new QLabel("步骤进度: 0/0");
    testProgressLabel_->setObjectName("fieldLabel");
    actionGrid->addWidget(stepButton, 0, 0);
    actionGrid->addWidget(resetButton, 0, 1);
    actionGrid->addWidget(runAllButton, 1, 0, 1, 2);
    actionGrid->addWidget(batchButton, 2, 0);
    actionGrid->addWidget(stopButton, 2, 1);
    actionGrid->addWidget(testProgressLabel_, 3, 0, 1, 2);
    leftLayout->addStretch(1);
    leftScroll->setWidget(leftContent);

    // 中：图像画布
    auto* center = new QWidget(splitter);
    center->setObjectName("centerPanel");
    auto* centerLayout = new QVBoxLayout(center);
    centerLayout->setContentsMargins(4, 4, 4, 4);
    testCanvas_ = new CanvasWidget(center);
    centerLayout->addWidget(testCanvas_);

    // 右：图片列表 / 步骤 / 结果标签页
    auto* right = new QWidget(splitter);
    right->setObjectName("rightPanel");
    right->setMinimumWidth(320);
    auto* rightLayout = new QVBoxLayout(right);
    rightLayout->setContentsMargins(2, 6, 2, 2);
    rightLayout->setSpacing(4);

    auto* filesCard = createCard("测试图片列表与结果 (单击图片直接显示)");
    auto* filesLayout = new QVBoxLayout(filesCard->content());
    filesLayout->setContentsMargins(0, 0, 0, 0);
    testImageTable_ = new QTableWidget(0, 6, filesCard);
    testImageTable_->setHorizontalHeaderLabels({ "序号", "产品名称", "结果", "分数", "尺度", "耗时" });
    testImageTable_->horizontalHeader()->setSectionResizeMode(QHeaderView::Stretch);
    testImageTable_->horizontalHeader()->setSectionResizeMode(0, QHeaderView::ResizeToContents);
    testImageTable_->horizontalHeader()->setSectionResizeMode(2, QHeaderView::Fixed);
    testImageTable_->horizontalHeader()->setSectionResizeMode(3, QHeaderView::Fixed);
    testImageTable_->horizontalHeader()->setSectionResizeMode(4, QHeaderView::Fixed);
    testImageTable_->horizontalHeader()->setSectionResizeMode(5, QHeaderView::Fixed);
    testImageTable_->setColumnWidth(2, 70);
    testImageTable_->setColumnWidth(3, 70);
    testImageTable_->setColumnWidth(4, 70);
    testImageTable_->setColumnWidth(5, 70);
    testImageTable_->verticalHeader()->setVisible(false);
    testImageTable_->setSelectionBehavior(QAbstractItemView::SelectRows);
    testImageTable_->setSelectionMode(QAbstractItemView::SingleSelection);
    testImageTable_->setEditTriggers(QAbstractItemView::NoEditTriggers);
    testImageTable_->setShowGrid(false);
    // 不要单元格焦点虚线框，点击即整行选中
    testImageTable_->setFocusPolicy(Qt::NoFocus);
    testImageTable_->setFrameShape(QFrame::NoFrame);
    testImageTable_->setAlternatingRowColors(false);
    testImageTable_->verticalHeader()->setDefaultSectionSize(32);
    testImageTable_->verticalHeader()->setMinimumSectionSize(32);
    filesLayout->addWidget(testImageTable_);

    auto* stepsCard = createCard("测试步骤 (单步调试)");
    auto* stepsLayout = new QVBoxLayout(stepsCard->content());
    stepsLayout->setContentsMargins(6, 2, 6, 4);
    testStepList_ = new QListWidget(stepsCard);
    stepsLayout->addWidget(testStepList_);

    // 左栏：两页（图片与结果 / 参数）
    auto* leftTabs = new QTabWidget;
    leftTabs->setObjectName("rightTabs");
    leftTabs->addTab(filesCard, "图片与结果");
    leftTabs->addTab(leftScroll, "参数");

    // 右栏：上方执行控制，下方测试步骤
    rightLayout->addWidget(actionCard);
    rightLayout->addWidget(stepsCard, 1);

    splitter->addWidget(leftTabs);
    splitter->addWidget(center);
    splitter->addWidget(right);
    splitter->setStretchFactor(0, 0);
    splitter->setStretchFactor(1, 1);
    splitter->setStretchFactor(2, 0);
    splitter->setSizes({ 430, 700, 330 });
    root->addWidget(splitter, 1);

    // 画布事件
    connect(testCanvas_, &CanvasWidget::pixelInfoChanged, this, [this](int row, int col, int gray, bool valid) {
        if (!pixelLabel_) return;
        pixelLabel_->setText(valid ? QString("像素值: %1 | Row: %2 Col: %3").arg(gray).arg(row).arg(col)
                                   : QString("像素值: -- | Row: -- Col: --"));
    });
    connect(testCanvas_, &CanvasWidget::roiSelected, this, [this](const QRectF& rect) {
        testRoiRow1_ = rect.top();
        testRoiCol1_ = rect.left();
        testRoiRow2_ = rect.bottom();
        testRoiCol2_ = rect.right();
        testCanvas_->setRoiMode(false);
        statusLabel_->setText(QString("已框选区域 Row %1..%2 Col %3..%4，再次点击 [单步执行] 继续。")
            .arg(testRoiRow1_, 0, 'f', 1).arg(testRoiRow2_, 0, 'f', 1).arg(testRoiCol1_, 0, 'f', 1).arg(testRoiCol2_, 0, 'f', 1));
    });

    // 执行控制
    connect(stepButton, &QPushButton::clicked, this, [this]() { runTestSteps(1); });
    connect(runAllButton, &QPushButton::clicked, this, [this]() { runTestSteps(1000); });
    connect(resetButton, &QPushButton::clicked, this, [this]() { resetTestSession(true, "已重置测试步骤。"); });
    connect(batchButton, &QPushButton::clicked, this, [this]() { runBatchMatch(); });
    connect(stopButton, &QPushButton::clicked, this, [this]() { batchStop_ = true; });

    // 图片表点击：有结果预览就显示预览，否则加载原图
    connect(testImageTable_, &QTableWidget::cellClicked, this, [this](int row, int) {
        if (busy_ || row < 0) return;
        auto* first = testImageTable_->item(row, 0);
        if (!first) return;
        const QString path = first->data(Qt::UserRole).toString();
        const QImage preview = rowPreviews_.value(QDir::fromNativeSeparators(path));
        if (!preview.isNull()) testCanvas_->setImage(preview);
        else openTestImage(path);
    });

    return page;
}

// ------------------- 创建模板页 -------------------

// 创建“创建模板”页面。
QWidget* halconmatching::createCreatePage()
{
    auto* page = new QWidget;
    page->setObjectName("page");
    auto* root = new QVBoxLayout(page);
    root->setContentsMargins(0, 0, 0, 0);
    root->setSpacing(0);

    // 顶部路径输入区
    auto* top = new QWidget(page);
    top->setObjectName("pathPanel");
    top->setFixedHeight(82);
    auto* pathGrid = new QGridLayout(top);
    pathGrid->setContentsMargins(10, 6, 10, 6);
    pathGrid->setHorizontalSpacing(6);
    pathGrid->setVerticalSpacing(4);
    pathGrid->setColumnStretch(1, 1);

    auto* trainImage = new QLineEdit("F:/瑞德丰盖板六面检/铆压盖板/图片/换型47213/调试图/极柱正面/模板匹配/photo/Main.IMAGE_ID_Line2.jpg", top);
    auto* modelPath = new QLineEdit("D:/modelFiles/template/my_frontLanmo.shm", top);

    auto* trainLabel = new QLabel("建模基准图像:", top);
    trainLabel->setObjectName("fieldLabel");
    auto* trainButton = createSmallButton("浏览...");
    pathGrid->addWidget(trainLabel, 0, 0);
    pathGrid->addWidget(trainImage, 0, 1);
    pathGrid->addWidget(trainButton, 0, 2);

    auto* modelLabel = new QLabel("模板保存路径:", top);
    modelLabel->setObjectName("fieldLabel");
    auto* modelButton = createSmallButton("保存位置...");
    pathGrid->addWidget(modelLabel, 1, 0);
    pathGrid->addWidget(modelPath, 1, 1);
    pathGrid->addWidget(modelButton, 1, 2);
    root->addWidget(top);

    connect(trainButton, &QPushButton::clicked, this, [this, trainImage]() {
        const QString file = QFileDialog::getOpenFileName(this, "选择建模基准图像", trainImage->text(), "图像文件 (*.jpg *.png *.bmp *.tif);;所有文件 (*.*)");
        if (!file.isEmpty()) trainImage->setText(QDir::toNativeSeparators(file));
    });
    connect(modelButton, &QPushButton::clicked, this, [this, modelPath]() {
        const QString file = QFileDialog::getSaveFileName(this, "选择模板保存位置", modelPath->text(), "HALCON 形状模板 (*.shm);;所有文件 (*.*)");
        if (!file.isEmpty()) modelPath->setText(QDir::toNativeSeparators(file));
    });

    auto* splitter = new QSplitter(Qt::Horizontal, page);
    splitter->setHandleWidth(5);

    // 左：参数区
    auto* leftScroll = new QScrollArea(splitter);
    leftScroll->setObjectName("leftPanel");
    leftScroll->setWidgetResizable(true);
    leftScroll->setHorizontalScrollBarPolicy(Qt::ScrollBarAlwaysOff);
    leftScroll->setFrameShape(QFrame::NoFrame);
    leftScroll->setMinimumWidth(260);
    auto* leftContent = new QWidget;
    leftContent->setObjectName("leftContent");
    auto* leftLayout = new QVBoxLayout(leftContent);
    leftLayout->setContentsMargins(10, 10, 0, 10);
    leftLayout->setSpacing(8);

    auto* preCard = createCard("1. 图像预处理参数");
    auto* preGrid = createParamGrid(preCard, 4);
    addParamRow(preGrid, 0, "灰度阈值下限 (MinGray):", createNumber(0, 0, 255, 0));
    addParamRow(preGrid, 1, "灰度阈值上限 (MaxGray):", createNumber(100, 0, 255, 0));
    addParamRow(preGrid, 2, "开运算半径 (Opening):", createNumber(15, 0, 500, 1));
    addParamRow(preGrid, 3, "闭运算半径 (Closing):", createNumber(3.5, 0, 500, 1));
    leftLayout->addWidget(preCard);

    auto* regionCard = createCard("2. 区域筛选参数 (connection + select_shape)");
    auto* regionGrid = createParamGrid(regionCard, 4);
    addParamRow(regionGrid, 0, "宽度下限 (WidthMin):", createNumber(0, 0, 1000000000, 0));
    addParamRow(regionGrid, 1, "宽度上限 (WidthMax):", createNumber(0, 0, 1000000000, 0));
    addParamRow(regionGrid, 2, "面积下限 (AreaMin):", createNumber(0, 0, 1000000000, 0));
    addParamRow(regionGrid, 3, "面积上限 (AreaMax):", createNumber(0, 0, 1000000000, 0));
    leftLayout->addWidget(regionCard);

    auto* modelCard = createCard("3. 形状模板创建参数 (create_scaled_shape_model)");
    auto* modelGrid = createParamGrid(modelCard, 7);
    addParamRow(modelGrid, 0, "金字塔层数 (NumLevels):", createNumber(7, 1, 20, 0));
    addParamRow(modelGrid, 1, "起始角度 (AngleStart °):", createNumber(0, -360, 360, 1));
    addParamRow(modelGrid, 2, "角度范围 (AngleExtent °):", createNumber(360, 1, 360, 1));
    addParamRow(modelGrid, 3, "最小尺度 (ScaleMin):", createNumber(0.93, 0.01, 10, 3));
    addParamRow(modelGrid, 4, "最大尺度 (ScaleMax):", createNumber(1.07, 0.01, 10, 3));
    auto* metricCombo = new QComboBox(modelCard);
    metricCombo->addItems({ "use_polarity", "ignore_color_polarity", "ignore_local_polarity" });
    addParamRow(modelGrid, 5, "极性模式 (Metric):", metricCombo);
    addParamRow(modelGrid, 6, "最小对比度 (MinContrast):", createNumber(2, 0, 255, 0));
    leftLayout->addWidget(modelCard);

    auto* actionCard = createCard("4. 创建执行控制");
    auto* actionGrid = new QGridLayout(actionCard->content());
    actionGrid->setContentsMargins(10, 2, 10, 6);
    actionGrid->setSpacing(6);
    auto* stepButton = createSmallButton("单步执行");
    stepButton->setObjectName("primaryButton");
    auto* resetButton = createSmallButton("重置步骤");
    auto* runAllButton = createSmallButton("连续执行全部步骤");
    runAllButton->setObjectName("primaryButton");
    createProgressLabel_ = new QLabel("步骤进度: 0/0");
    createProgressLabel_->setObjectName("fieldLabel");
    actionGrid->addWidget(stepButton, 0, 0);
    actionGrid->addWidget(resetButton, 0, 1);
    actionGrid->addWidget(runAllButton, 1, 0, 1, 2);
    actionGrid->addWidget(createProgressLabel_, 2, 0, 1, 2);
    leftLayout->addStretch(1);
    leftScroll->setWidget(leftContent);

    // 中：标题 + 画布
    auto* center = new QWidget(splitter);
    center->setObjectName("centerPanel");
    auto* centerLayout = new QVBoxLayout(center);
    centerLayout->setContentsMargins(4, 4, 4, 4);
    centerLayout->setSpacing(6);
    createCanvas_ = new CanvasWidget(center);
    centerLayout->addWidget(createCanvas_, 1);

    // 右：步骤 + 日志
    auto* right = new QWidget(splitter);
    right->setObjectName("rightPanel");
    right->setMinimumWidth(320);
    auto* rightLayout = new QVBoxLayout(right);
    rightLayout->setContentsMargins(2, 6, 2, 2);
    rightLayout->setSpacing(4);

    auto* stepsCard = createCard("创建步骤 (单步调试)");
    auto* stepsLayout = new QVBoxLayout(stepsCard->content());
    stepsLayout->setContentsMargins(6, 2, 6, 4);
    createStepList_ = new QListWidget(stepsCard);
    stepsLayout->addWidget(createStepList_);

    rightLayout->addWidget(actionCard);
    rightLayout->addWidget(stepsCard, 1);

    splitter->addWidget(leftScroll);
    splitter->addWidget(center);
    splitter->addWidget(right);
    splitter->setStretchFactor(0, 0);
    splitter->setStretchFactor(1, 1);
    splitter->setStretchFactor(2, 0);
    splitter->setSizes({ 378, 700, 380 });
    root->addWidget(splitter, 1);

    // 画布事件
    connect(createCanvas_, &CanvasWidget::pixelInfoChanged, this, [this](int row, int col, int gray, bool valid) {
        if (!pixelLabel_) return;
        pixelLabel_->setText(valid ? QString("像素值: %1 | Row: %2 Col: %3").arg(gray).arg(row).arg(col)
                                   : QString("像素值: -- | Row: -- Col: --"));
    });
    connect(createCanvas_, &CanvasWidget::roiSelected, this, [this](const QRectF& rect) {
        createRoiRow1_ = rect.top();
        createRoiCol1_ = rect.left();
        createRoiRow2_ = rect.bottom();
        createRoiCol2_ = rect.right();
        createCanvas_->setRoiMode(false);
        statusLabel_->setText(QString("已框选区域 Row %1..%2 Col %3..%4，再次点击 [单步执行] 继续。")
            .arg(createRoiRow1_, 0, 'f', 1).arg(createRoiRow2_, 0, 'f', 1).arg(createRoiCol1_, 0, 'f', 1).arg(createRoiCol2_, 0, 'f', 1));
    });

    // 执行控制
    connect(stepButton, &QPushButton::clicked, this, [this]() { runCreateSteps(1); });
    connect(runAllButton, &QPushButton::clicked, this, [this]() { runCreateSteps(1000); });
    connect(resetButton, &QPushButton::clicked, this, [this]() { resetCreateSession("已重置创建模板步骤。"); });

    return page;
}

// 创建“图像整理”页（改名、解压、拷贝）。
QWidget* halconmatching::createOrganizerPage()
{
    auto* page = new QWidget;
    auto* layout = new QVBoxLayout(page);
    layout->setContentsMargins(0, 0, 0, 0);
    layout->setSpacing(0);

    // 路径与选项区
    auto* pathPanel = new QWidget;
    pathPanel->setObjectName("pathPanel");
    auto* pathLayout = new QVBoxLayout(pathPanel);
    pathLayout->setContentsMargins(10, 8, 10, 8);
    pathLayout->setSpacing(6);

    auto* pathGrid = new QGridLayout;
    pathGrid->setHorizontalSpacing(8);
    pathGrid->setVerticalSpacing(6);
    pathGrid->addWidget(new QLabel("源目录:"), 0, 0);
    organizerSrcEdit_ = new QLineEdit;
    organizerSrcEdit_->setPlaceholderText("装着各机台过漏检数据的根目录（也可直接放 zip 包）");
    pathGrid->addWidget(organizerSrcEdit_, 0, 1);
    auto* srcButton = createSmallButton("选择目录...");
    pathGrid->addWidget(srcButton, 0, 2);
    pathGrid->addWidget(new QLabel("存放路径:"), 1, 0);
    organizerDstEdit_ = new QLineEdit;
    organizerDstEdit_->setPlaceholderText("整理后的输出目录");
    pathGrid->addWidget(organizerDstEdit_, 1, 1);
    auto* dstButton = createSmallButton("选择目录...");
    pathGrid->addWidget(dstButton, 1, 2);
    pathLayout->addLayout(pathGrid);

    auto* optionRow = new QHBoxLayout;
    optionRow->setSpacing(10);
    optionRow->addWidget(new QLabel("方式:"));
    organizerModeCombo_ = new QComboBox;
    organizerModeCombo_->addItems({ "复制（保留源文件）", "移动（整理后删源文件）" });
    optionRow->addWidget(organizerModeCombo_);
    optionRow->addWidget(new QLabel("归类:"));
    organizerGroupCombo_ = new QComboBox;
    organizerGroupCombo_->addItems({ "仅按类型", "类型/日期班次", "类型/机台" });
    optionRow->addWidget(organizerGroupCombo_);
    organizerProductCheck_ = new QCheckBox("分类文件夹带项目名");
    optionRow->addWidget(organizerProductCheck_);
    organizerRenameInnerCheck_ = new QCheckBox("也改 photo 内原图名");
    optionRow->addWidget(organizerRenameInnerCheck_);
    optionRow->addStretch(1);
    auto* scanButton = createSmallButton("① 扫描预览");
    scanButton->setObjectName("primaryButton");
    auto* runButton = createSmallButton("② 开始整理");
    optionRow->addWidget(scanButton);
    optionRow->addWidget(runButton);
    pathLayout->addLayout(optionRow);
    layout->addWidget(pathPanel);

    organizerStatusLabel_ = new QLabel("先选源目录和存放路径，再点「扫描预览」。");
    organizerStatusLabel_->setObjectName("fieldLabel");
    organizerStatusLabel_->setContentsMargins(10, 6, 10, 6);
    layout->addWidget(organizerStatusLabel_);

    organizerTable_ = new QTableWidget(0, 6);
    organizerTable_->setHorizontalHeaderLabels({ "类型", "机台", "归入分类", "来源路径", "新名称", "状态" });
    organizerTable_->horizontalHeader()->setSectionResizeMode(QHeaderView::Interactive);
    organizerTable_->horizontalHeader()->setSectionResizeMode(3, QHeaderView::Stretch);
    organizerTable_->horizontalHeader()->resizeSection(0, 110);
    organizerTable_->horizontalHeader()->resizeSection(1, 60);
    organizerTable_->horizontalHeader()->resizeSection(2, 160);
    organizerTable_->horizontalHeader()->resizeSection(4, 300);
    organizerTable_->horizontalHeader()->resizeSection(5, 200);
    organizerTable_->verticalHeader()->setVisible(false);
    organizerTable_->setEditTriggers(QAbstractItemView::NoEditTriggers);
    organizerTable_->setAlternatingRowColors(true);
    organizerTable_->setSelectionBehavior(QAbstractItemView::SelectRows);
    layout->addWidget(organizerTable_, 1);

    connect(srcButton, &QPushButton::clicked, this, [this]() {
        QString start = QDir::fromNativeSeparators(organizerSrcEdit_->text().trimmed());
        if (!QFileInfo(start).isDir()) start = "D:/Govion";
        const QString dir = QFileDialog::getExistingDirectory(this, "选择源目录", start);
        if (dir.isEmpty()) return;
        organizerSrcEdit_->setText(QDir::toNativeSeparators(dir));
        saveOrganizerConfig();
    });
    connect(dstButton, &QPushButton::clicked, this, [this]() {
        QString start = QDir::fromNativeSeparators(organizerDstEdit_->text().trimmed());
        if (!QFileInfo(start).isDir()) start = "D:/temp";
        const QString dir = QFileDialog::getExistingDirectory(this, "选择存放路径", start);
        if (dir.isEmpty()) return;
        organizerDstEdit_->setText(QDir::toNativeSeparators(dir));
        saveOrganizerConfig();
    });
    connect(scanButton, &QPushButton::clicked, this, [this]() { scanOrganizer(); });
    connect(runButton, &QPushButton::clicked, this, [this]() { runOrganizer(); });

    return page;
}

// 读取整理选项。
OrganizeOptions halconmatching::organizerOptions() const
{
    OrganizeOptions options;
    const QStringList groupModes = { "type", "type_date", "type_machine" };
    options.groupMode = groupModes.value(organizerGroupCombo_->currentIndex(), "type");
    options.withProduct = organizerProductCheck_->isChecked();
    options.renameInner = organizerRenameInnerCheck_->isChecked();
    return options;
}

// 扫描整理计划并填入预览表。
bool halconmatching::scanOrganizer()
{
    const QString src = QDir::fromNativeSeparators(organizerSrcEdit_->text().trimmed());
    const QString dst = QDir::fromNativeSeparators(organizerDstEdit_->text().trimmed());
    if (src.isEmpty() || !QFileInfo::exists(src))
    {
        QMessageBox::warning(this, "提示", "源目录不存在，请重新选择。");
        return false;
    }
    if (dst.isEmpty())
    {
        QMessageBox::warning(this, "提示", "请先选择存放路径。");
        return false;
    }
    const QString srcAbs = QDir(src).absolutePath();
    const QString dstAbs = QDir(dst).absolutePath();
    if (dstAbs == srcAbs || dstAbs.startsWith(srcAbs + "/", Qt::CaseInsensitive)
        || srcAbs.startsWith(dstAbs + "/", Qt::CaseInsensitive))
    {
        QMessageBox::warning(this, "提示", "存放路径不能放在源目录里面，也不能是源目录的上级。");
        return false;
    }

    organizerStatusLabel_->setText("正在扫描...");
    QApplication::setOverrideCursor(Qt::WaitCursor);
    QApplication::processEvents();
    QStringList warnings;
    organizerItems_ = ImageOrganizer::buildPlan(src, dst, organizerOptions(), warnings);
    QApplication::restoreOverrideCursor();

    organizerTable_->setUpdatesEnabled(false);
    organizerTable_->setRowCount(organizerItems_.size());
    for (int row = 0; row < organizerItems_.size(); ++row)
    {
        const OrganizeItem& item = organizerItems_[row];
        organizerTable_->setItem(row, 0, new QTableWidgetItem(item.kind));
        organizerTable_->setItem(row, 1, new QTableWidgetItem(item.machine.isEmpty() ? QString() : item.machine + "#"));
        organizerTable_->setItem(row, 2, new QTableWidgetItem(item.category));
        auto* srcItem = new QTableWidgetItem(QDir::toNativeSeparators(item.srcRel));
        srcItem->setToolTip(QDir::toNativeSeparators(item.src));
        organizerTable_->setItem(row, 3, srcItem);
        auto* dstItem = new QTableWidgetItem(QFileInfo(item.dst).fileName());
        dstItem->setToolTip(QDir::toNativeSeparators(item.dst));
        organizerTable_->setItem(row, 4, dstItem);
        organizerTable_->setItem(row, 5, new QTableWidgetItem(item.status));
    }
    organizerTable_->setUpdatesEnabled(true);

    if (!warnings.isEmpty())
    {
        QMessageBox::warning(this, "提示", warnings.join("\n"));
    }
    if (organizerItems_.isEmpty())
    {
        organizerStatusLabel_->setText("没有可整理的内容。");
        return false;
    }
    organizerStatusLabel_->setText(ImageOrganizer::summarize(organizerItems_).replace("\n", "；"));
    saveOrganizerConfig();
    return true;
}

// 执行整理计划。
void halconmatching::runOrganizer()
{
    if (organizerItems_.isEmpty())
    {
        if (!scanOrganizer())
        {
            return;
        }
    }
    const bool moveMode = organizerModeCombo_->currentIndex() == 1;
    const QString dst = QDir::fromNativeSeparators(organizerDstEdit_->text().trimmed());
    const QString modeText = moveMode ? "移动（源文件将被删除）" : "复制（源文件保留）";
    const QString confirmText = ImageOrganizer::summarize(organizerItems_)
        + QString("\n\n方式: %1\n存放路径: %2\n\n确认开始？")
              .arg(modeText, QDir::toNativeSeparators(dst));
    if (QMessageBox::question(this, "确认整理", confirmText) != QMessageBox::Yes)
    {
        return;
    }

    const QString mode = moveMode ? "move" : "copy";
    const OrganizeResult result = ImageOrganizer::executePlan(
        organizerItems_, dst, mode,
        [this](int idx, int total, const OrganizeItem& item, const QString& outcome) {
            organizerStatusLabel_->setText(QString("整理中 %1/%2: %3 %4")
                .arg(idx).arg(total).arg(QFileInfo(item.dst).fileName(), outcome));
            QApplication::processEvents();
        });
    organizerStatusLabel_->setText(QString("完成: 成功 %1 项，跳过 %2 项，失败 %3 项。")
        .arg(result.done).arg(result.skipped).arg(result.failed));
    organizerItems_.clear();
    organizerTable_->setRowCount(0);
    ImageOrganizer::cleanupStaging();
    saveOrganizerConfig();
}

// 保存整理页配置。
void halconmatching::saveOrganizerConfig()
{
    auto sections = readToml(settingsPath());
    auto& organizer = sections["organizer"];
    organizer["src"] = organizerSrcEdit_->text();
    organizer["dst"] = organizerDstEdit_->text();
    organizer["mode"] = QString::number(organizerModeCombo_->currentIndex());
    organizer["group"] = QString::number(organizerGroupCombo_->currentIndex());
    organizer["with_product"] = organizerProductCheck_->isChecked() ? "1" : "0";
    organizer["rename_inner"] = organizerRenameInnerCheck_->isChecked() ? "1" : "0";
    writeToml(settingsPath(), sections);
}

// ------------------- 图片列表 -------------------

// 递归扫描目录并刷新关键词与测试图片列表。
void halconmatching::refreshImageList(const QString& directory)
{
    if (!testImageTable_) return;

    allTestImagePaths_.clear();
    // 空路径不能交给 QDirIterator：它会从盘符根目录开始递归遍历整个磁盘
    if (directory.trimmed().isEmpty())
    {
        fillImageTable();
        return;
    }

    // 按当前模板的匹配文件名过滤
    QStringList directories;
    QStringList keywords;
    directories << directory;
    const QString matchFileName = modelMatchKeyword(currentModel_);
    keywords << (matchFileName.isEmpty() ? QString("全部") : matchFileName);

    const QStringList filters = { "*.jpg", "*.jpeg", "*.png", "*.bmp", "*.tif", "*.tiff" };
    for (int di = 0; di < directories.size(); ++di)
    {
        const QString& dirPath = directories[di];
        const QString& keyword = keywords[di];
        QDir dir(dirPath);
        if (!dir.exists())
        {
            appendTestLog("目录不存在：" + dirPath);
            continue;
        }
        const QString rootPath = QDir(dirPath).absolutePath();
        QDirIterator it(dirPath, filters, QDir::Files, QDirIterator::Subdirectories);
        while (it.hasNext())
        {
            const QString file = it.next();
            // 只取子目录里的图片：根目录下的图片是对照图，不参与匹配
            if (QFileInfo(file).absolutePath().compare(rootPath, Qt::CaseInsensitive) == 0)
            {
                continue;
            }
            // 按模板项设置的测试文件名过滤
            if (!keyword.isEmpty() && keyword != "全部" && QFileInfo(file).fileName() != keyword)
            {
                continue;
            }
            allTestImagePaths_ << QDir::toNativeSeparators(file);
        }
    }
    allTestImagePaths_.removeDuplicates();
    allTestImagePaths_.sort(Qt::CaseInsensitive);

    fillImageTable();
    appendTestLog(QString("已扫描目录：%1 张图片").arg(allTestImagePaths_.size()));
}

// 把扫描到的图片填入结果表。
void halconmatching::fillImageTable()
{
    if (!testImageTable_) return;

    const QStringList& matched = allTestImagePaths_;
    rowPreviews_.clear();
    testImageTable_->setUpdatesEnabled(false);
    testImageTable_->setRowCount(matched.size());
    for (int row = 0; row < matched.size(); ++row)
    {
        const QString& path = matched[row];
        auto* indexItem = new QTableWidgetItem(QString::number(row + 1));
        indexItem->setData(Qt::UserRole, path);
        indexItem->setToolTip(QDir::fromNativeSeparators(path));
        testImageTable_->setItem(row, 0, indexItem);

        auto* nameItem = new QTableWidgetItem(productNameFromPath(path));
        nameItem->setToolTip(QDir::fromNativeSeparators(path));
        testImageTable_->setItem(row, 1, nameItem);

        auto* resultItem = new QTableWidgetItem("-");
        resultItem->setTextAlignment(Qt::AlignCenter);
        testImageTable_->setItem(row, 2, resultItem);

        auto* scoreItem = new QTableWidgetItem("-");
        scoreItem->setTextAlignment(Qt::AlignRight | Qt::AlignVCenter);
        testImageTable_->setItem(row, 3, scoreItem);

        auto* scaleItem = new QTableWidgetItem("-");
        scaleItem->setTextAlignment(Qt::AlignRight | Qt::AlignVCenter);
        testImageTable_->setItem(row, 4, scaleItem);

        auto* elapsedItem = new QTableWidgetItem("-");
        elapsedItem->setTextAlignment(Qt::AlignRight | Qt::AlignVCenter);
        testImageTable_->setItem(row, 5, elapsedItem);
    }
    testImageTable_->setUpdatesEnabled(true);
}

// 读取某个模板的模板文件路径。
QString halconmatching::modelShmPath(int modelIndex) const
{
    const auto sections = readToml(settingsPath());
    return sections.value(QString("model%1.test").arg(modelIndex)).value("模板文件 (.shm):");
}

// 读取某个模板的匹配文件名（批量关键词）。
QString halconmatching::modelMatchKeyword(int modelIndex) const
{
    const auto sections = readToml(settingsPath());
    return sections.value(QString("model%1.test").arg(modelIndex)).value("批量关键词:");
}

// 打开指定测试图片并执行第 1 步。
void halconmatching::openTestImage(const QString& path)
{
    if (busy_) return;
    currentTestImagePath_ = path;
    const int row = findImageRow(path);
    if (row >= 0 && testImageTable_)
    {
        testImageTable_->setCurrentCell(row, 0);
    }
    resetTestSession(false, "已选择测试图片: " + QFileInfo(path).fileName() + "，正在加载图像...");
    runTestSteps(1);
}

// ------------------- 参数持久化 -------------------

// 设置文件路径（与 exe 同目录）。
QString halconmatching::settingsPath() const
{
    return QCoreApplication::applicationDirPath() + "/halcon_matching_settings.toml";
}

// 收集页面中的参数控件。
void halconmatching::collectParams(QWidget* page, QMap<QString, QWidget*>& out)
{
    const QList<QGridLayout*> grids = page->findChildren<QGridLayout*>();
    for (auto* grid : grids)
    {
        for (int row = 0; row < grid->rowCount(); ++row)
        {
            QLayoutItem* labelItem = grid->itemAtPosition(row, 0);
            QLayoutItem* editorItem = grid->itemAtPosition(row, 1);
            if (!labelItem || !editorItem)
            {
                continue;
            }

            auto* label = qobject_cast<QLabel*>(labelItem->widget());
            QWidget* editor = editorItem->widget();
            if (label && editor)
            {
                out[label->text()] = editor;
            }
        }
    }
}

// 从原 WinForms 项目的 ini 导入设置（仅首次运行，本地 ini 不存在时）。
void halconmatching::importLegacySettings(const QString& path)
{
    QFile file(path);
    if (!file.open(QIODevice::ReadOnly | QIODevice::Text))
    {
        return;
    }

    QMap<QString, QString> values;
    while (!file.atEnd())
    {
        const QString line = QString::fromUtf8(file.readLine()).trimmed();
        if (line.isEmpty() || line.startsWith(';') || line.startsWith('#'))
        {
            continue;
        }
        const int eq = line.indexOf('=');
        if (eq <= 0)
        {
            continue;
        }
        values[line.left(eq).trimmed()] = line.mid(eq + 1).trimmed();
    }
    file.close();

    auto sections = readToml(settingsPath());

    // 每个型号的配置：原 ini 键名后缀为型号编号 1..5
    for (int i = 1; i <= 5; ++i)
    {
        const int model = i - 1;
        const QString suffix = QString::number(i);
        QMap<QString, QString>& testSection = sections[QString("model%1.test").arg(model)];
        QMap<QString, QString>& createSection = sections[QString("model%1.create").arg(model)];
        auto setTest = [&](const QString& label, const QString& legacyKey) {
            if (values.contains(legacyKey)) testSection[label] = values.value(legacyKey);
        };
        auto setCreate = [&](const QString& label, const QString& legacyKey) {
            if (values.contains(legacyKey)) createSection[label] = values.value(legacyKey);
        };

        if (values.contains("ModelName" + suffix))
        {
            sections[QString("model%1").arg(model)]["name"] = values.value("ModelName" + suffix);
        }

        setTest("测试图片目录:", "TestImageDir" + suffix);
        setTest("灰度阈值下限 (MinGray):", "ModelTestThreshMin" + suffix);
        setTest("灰度阈值上限 (MaxGray):", "ModelTestThreshMax" + suffix);
        setTest("开运算半径 (Opening):", "ModelTestOpenRadius" + suffix);
        setTest("闭运算半径 (Closing):", "ModelTestCloseRadius" + suffix);
        setTest("缩放倍数 (Mult):", "ModelTestScaleImageMult" + suffix);
        setTest("偏移量 (Add):", "ModelTestScaleImageAdd" + suffix);
        setTest("起始角度 (AngleStart °):", "ModelFindAngleStart" + suffix);
        setTest("角度范围 (AngleExtent °):", "ModelFindAngleExtent" + suffix);
        setTest("最小尺度 (ScaleMin):", "ModelFindScaleMin" + suffix);
        setTest("最大尺度 (ScaleMax):", "ModelFindScaleMax" + suffix);
        setTest("最小匹配分数 (MinScore):", "ModelFindMinScore" + suffix);
        setTest("最大匹配个数 (NumMatches):", "ModelFindNumMatches" + suffix);
        setTest("最大重叠 (MaxOverlap):", "ModelFindMaxOverlap" + suffix);
        if (values.contains("ModelFindNumLevels" + suffix))
        {
            testSection["金字塔层数上限 (NumLevels):"] = values.value("ModelFindNumLevels" + suffix).split(',').value(0).trimmed();
        }
        setTest("搜索贪婪度 (Greediness):", "ModelFindGreediness" + suffix);

        setCreate("灰度阈值下限 (MinGray):", "ModelCreateThreshMin" + suffix);
        setCreate("灰度阈值上限 (MaxGray):", "ModelCreateThreshMax" + suffix);
        setCreate("开运算半径 (Opening):", "ModelCreateOpenRadius" + suffix);
        setCreate("闭运算半径 (Closing):", "ModelCreateCloseRadius" + suffix);
        setCreate("金字塔层数 (NumLevels):", "ModelCreateNumLevels" + suffix);
        setCreate("起始角度 (AngleStart °):", "ModelCreateAngleStart" + suffix);
        setCreate("角度范围 (AngleExtent °):", "ModelCreateAngleExtent" + suffix);
        setCreate("最小尺度 (ScaleMin):", "ModelCreateScaleMin" + suffix);
        setCreate("最大尺度 (ScaleMax):", "ModelCreateScaleMax" + suffix);
        setCreate("极性模式 (Metric):", "ModelCreateMetric" + suffix);
    }

    // 全局路径与当前型号
    const int currentModel = qBound(0, values.value("ModelId", "1").toInt() - 1, 4);
    QMap<QString, QString>& currentTest = sections[QString("model%1.test").arg(currentModel)];
    QMap<QString, QString>& currentCreate = sections[QString("model%1.create").arg(currentModel)];
    auto setGlobal = [&](const QString& label, const QString& legacyKey) {
        if (!values.contains(legacyKey)) return;
        currentTest[label] = values.value(legacyKey);
        currentCreate[label] = values.value(legacyKey);
    };
    setGlobal("模板文件 (.shm):", "ModelPath");
    setGlobal("模板保存路径:", "ModelPath");
    setGlobal("建模基准图像:", "TrainImagePath");
    if (values.contains("ImageDir")) currentTest["测试图片目录:"] = values.value("ImageDir");

    // 主题
    if (values.contains("Theme") && !sections["app"].contains("theme"))
    {
        sections["app"]["theme"] = values.value("Theme").compare("Light", Qt::CaseInsensitive) == 0 ? "light" : "dark";
    }

    writeToml(settingsPath(), sections);


}

// 判断是否是原 WinForms 项目的旧格式 ini。
bool halconmatching::isLegacyIni(const QString& path) const
{
    QFile file(path);
    if (!file.open(QIODevice::ReadOnly | QIODevice::Text))
    {
        return false;
    }
    const QString text = QString::fromUtf8(file.readAll());
    file.close();
    return text.contains("ModelName1=") || (text.contains("ModelId=") && text.contains("ModelPath="));
}

// 初始化设置。
void halconmatching::initSettings()
{
    // 配置迁移：没有 toml 时，从同目录的 ini（旧格式/可读格式）导入
    const QString iniPath = QCoreApplication::applicationDirPath() + "/halcon_matching_settings.ini";
    if (!QFile::exists(settingsPath()))
    {
        QStringList legacyCandidates;
        legacyCandidates << iniPath
                         << QStringLiteral("D:/Govion_code/source/repors/halcon-matching-gui/out/build/halcon_matching_settings.ini");
        bool imported = false;
        for (const QString& candidate : legacyCandidates)
        {
            if (QFile::exists(candidate) && isLegacyIni(candidate))
            {
                importLegacySettings(candidate);
                imported = true;
                break;
            }
        }

        // 可读 ini 或旧 QSettings 转义格式
        if (!imported && QFile::exists(iniPath))
        {
            QFile rawFile(iniPath);
            if (rawFile.open(QIODevice::ReadOnly | QIODevice::Text))
            {
                const QString raw = QString::fromUtf8(rawFile.readAll());
                rawFile.close();
                if (raw.contains("[model]"))
                {
                    QSettings old(iniPath, QSettings::IniFormat);
                    QMap<QString, QMap<QString, QString>> migrated;
                    const QStringList keys = old.allKeys();
                    for (const QString& key : keys)
                    {
                        const QStringList parts = key.split('/');
                        if (parts.size() >= 2 && parts[0] == "app")
                        {
                            migrated["app"][parts.mid(1).join("/")] = old.value(key).toString();
                        }
                        else if (parts.size() >= 3 && parts[0] == "model")
                        {
                            if (parts.size() == 3 && parts[2] == "name")
                            {
                                migrated[QString("model%1").arg(parts[1])]["name"] = old.value(key).toString();
                            }
                            else if (parts.size() >= 4)
                            {
                                migrated[QString("model%1.%2").arg(parts[1], parts[2])][parts.mid(3).join("/")] = old.value(key).toString();
                            }
                        }
                    }
                    writeToml(settingsPath(), migrated);
                }
                else
                {
                    const auto sections = readToml(iniPath);
                    if (!sections.isEmpty())
                    {
                        writeToml(settingsPath(), sections);
                    }
                }
            }
        }
    }

    collectParams(testPage_, testParams_);
    collectParams(createPage_, createParams_);

    // 参数变化后延迟保存，避免拖动数值时频繁写文件
    saveTimer_ = new QTimer(this);
    saveTimer_->setSingleShot(true);
    saveTimer_->setInterval(300);
    connect(saveTimer_, &QTimer::timeout, this, [this]() { saveModelSettings(currentModel_); });

    const QList<QMap<QString, QWidget*>*> allParams = { &testParams_, &createParams_ };
    for (auto* params : allParams)
    {
        for (auto it = params->constBegin(); it != params->constEnd(); ++it)
        {
            QWidget* w = it.value();
            if (auto* box = qobject_cast<QDoubleSpinBox*>(w))
            {
                connect(box, QOverload<double>::of(&QDoubleSpinBox::valueChanged), this, [this](double) {
                    if (!loadingSettings_) saveTimer_->start();
                });
            }
            else if (auto* combo = qobject_cast<QComboBox*>(w))
            {
                connect(combo, QOverload<int>::of(&QComboBox::currentIndexChanged), this, [this](int) {
                    if (!loadingSettings_) saveTimer_->start();
                });
            }
            else if (auto* edit = qobject_cast<QLineEdit*>(w))
            {
                connect(edit, &QLineEdit::textChanged, this, [this](const QString&) {
                    if (!loadingSettings_) saveTimer_->start();
                });
            }
        }
    }

    connect(titleBar_, &TitleBar::modelChanged, this, [this](int index) {
        if (loadingSettings_) return;
        if (index == currentModel_) return;
        saveModelSettings(currentModel_);
        currentModel_ = index;
        loadModelSettings(index);
        resetTestSession(false, QString());
        resetCreateSession(QString());
        refreshImageList(paramText("测试图片目录:"));
    });

    const auto sections = readToml(settingsPath());
    templateNames_.clear();
    for (int i = 0; i < modelProfiles().size(); ++i)
    {
        const QString name = sections.value(QString("model%1").arg(i)).value("name");
        templateNames_ << (name.isEmpty() ? defaultModelName(i) : name);
    }
    refreshTitleBarItems();

    // 主题以配置为准（迁移或导入后可能变化）
    const ThemePalette savedTheme = themeById(sections.value("app").value("theme", theme_.id));
    if (savedTheme.id != theme_.id)
    {
        applyTheme(savedTheme);
    }

    loadModelSettings(currentModel_);
    resetTestSession(false, QString());
    resetCreateSession(QString());
    // 图像整理页配置
    const auto organizerSection = sections.value("organizer");
    organizerSrcEdit_->setText(organizerSection.value("src", "D:/Govion"));
    organizerDstEdit_->setText(organizerSection.value("dst", "D:/temp"));
    organizerModeCombo_->setCurrentIndex(qBound(0, organizerSection.value("mode").toInt(), 1));
    organizerGroupCombo_->setCurrentIndex(qBound(0, organizerSection.value("group").toInt(), 2));
    organizerProductCheck_->setChecked(organizerSection.value("with_product") == "1");
    organizerRenameInnerCheck_->setChecked(organizerSection.value("rename_inner") == "1");

    // 延迟扫描目录：先显示窗口，再在事件循环里填充列表
    QTimer::singleShot(0, this, [this]() { refreshImageList(paramText("测试图片目录:")); });
}

// 保存型号参数。
void halconmatching::saveModelSettings(int modelIndex)
{
    if (modelIndex < 0 || loadingSettings_)
    {
        return;
    }

    auto sections = readToml(settingsPath());
    sections[QString("model%1").arg(modelIndex)]["name"] = templateNames_.value(modelIndex);
    saveParams(sections[QString("model%1.test").arg(modelIndex)], testParams_);
    saveParams(sections[QString("model%1.create").arg(modelIndex)], createParams_);
    writeToml(settingsPath(), sections);
}

// 加载型号参数。
void halconmatching::loadModelSettings(int modelIndex)
{
    loadingSettings_ = true;
    const auto sections = readToml(settingsPath());
    QMap<QString, QVariant> testDefaults;
    QMap<QString, QVariant> createDefaults;
    buildModelDefaults(modelIndex, testDefaults, createDefaults);
    loadParams(sections.value(QString("model%1.test").arg(modelIndex)), testParams_, testDefaults);
    loadParams(sections.value(QString("model%1.create").arg(modelIndex)), createParams_, createDefaults);
    testRoiRow1_ = 0; testRoiCol1_ = 0; testRoiRow2_ = 20000; testRoiCol2_ = 20000;
    createRoiRow1_ = 0; createRoiCol1_ = 0; createRoiRow2_ = 20000; createRoiCol2_ = 20000;
    loadingSettings_ = false;
}

// 把参数控件写入配置段。
void halconmatching::saveParams(QMap<QString, QString>& section, const QMap<QString, QWidget*>& params)
{
    for (auto it = params.constBegin(); it != params.constEnd(); ++it)
    {
        if (auto* box = qobject_cast<QDoubleSpinBox*>(it.value()))
        {
            section[it.key()] = QString::number(box->value(), 'g', 12);
        }
        else if (auto* combo = qobject_cast<QComboBox*>(it.value()))
        {
            section[it.key()] = combo->currentText();
        }
        else if (auto* edit = qobject_cast<QLineEdit*>(it.value()))
        {
            section[it.key()] = edit->text();
        }
    }
}

// 从配置段恢复参数控件。
void halconmatching::loadParams(const QMap<QString, QString>& section, const QMap<QString, QWidget*>& params,
                                const QMap<QString, QVariant>& defaults)
{
    for (auto it = params.constBegin(); it != params.constEnd(); ++it)
    {
        const QString key = it.key();
        QVariant value;
        if (section.contains(key))
        {
            value = section.value(key);
        }
        else if (defaults.contains(key))
        {
            value = defaults.value(key);
        }
        else
        {
            continue;
        }

        if (auto* box = qobject_cast<QDoubleSpinBox*>(it.value()))
        {
            box->setValue(value.toDouble());
        }
        else if (auto* combo = qobject_cast<QComboBox*>(it.value()))
        {
            int index = combo->findText(value.toString());
            if (index < 0)
            {
                bool numeric = false;
                const int oldIndex = value.toString().toInt(&numeric);
                if (numeric && oldIndex >= 0 && oldIndex < combo->count()) index = oldIndex;
            }
            if (index >= 0) combo->setCurrentIndex(index);
        }
        else if (auto* edit = qobject_cast<QLineEdit*>(it.value()))
        {
            edit->setText(value.toString());
        }
    }
}

// 重新填充标题栏下拉项（模板列表）。
void halconmatching::refreshTitleBarItems()
{
    if (!titleBar_) return;
    titleBar_->setSelectorLabel("模板");
    titleBar_->setItems(templateNames_);
    titleBar_->setCurrentIndexSilently(currentModel_);
}

// 型号默认名称。
QString halconmatching::defaultModelName(int modelIndex) const
{
    if (modelIndex < 0 || modelIndex >= modelProfiles().size()) return QString();
    const ModelProfile& profile = modelProfiles()[modelIndex];
    return QString("%1 - %2").arg(profile.id, profile.displayName);
}

// 构建型号默认参数（来自 ModelProfile）。
void halconmatching::buildModelDefaults(int modelIndex, QMap<QString, QVariant>& testDefaults,
                                        QMap<QString, QVariant>& createDefaults) const
{
    if (modelIndex < 0 || modelIndex >= modelProfiles().size()) return;
    const ModelProfile& mp = modelProfiles()[modelIndex];

    const QString kImageDir = "测试图片目录:";
    const QString kMinGray = "灰度阈值下限 (MinGray):";
    const QString kMaxGray = "灰度阈值上限 (MaxGray):";
    const QString kOpen = "开运算半径 (Opening):";
    const QString kClose = "闭运算半径 (Closing):";
    const QString kWidthMin = "宽度下限 (WidthMin):";
    const QString kWidthMax = "宽度上限 (WidthMax):";
    const QString kAreaMin = "面积下限 (AreaMin):";
    const QString kAreaMax = "面积上限 (AreaMax):";
    const QString kMult = "缩放倍数 (Mult):";
    const QString kAdd = "偏移量 (Add):";
    const QString kAngleStart = "起始角度 (AngleStart °):";
    const QString kAngleExtent = "角度范围 (AngleExtent °):";
    const QString kScaleMin = "最小尺度 (ScaleMin):";
    const QString kScaleMax = "最大尺度 (ScaleMax):";
    const QString kMinScore = "最小匹配分数 (MinScore):";
    const QString kNumMatches = "最大匹配个数 (NumMatches):";
    const QString kMaxOverlap = "最大重叠 (MaxOverlap):";
    const QString kNumLevels = "金字塔层数上限 (NumLevels):";
    const QString kGreediness = "搜索贪婪度 (Greediness):";
    const QString kTrainImage = "建模基准图像:";
    const QString kSavePath = "模板保存路径:";
    const QString kCreateLevels = "金字塔层数 (NumLevels):";
    const QString kMetric = "极性模式 (Metric):";
    const QString kMinContrast = "最小对比度 (MinContrast):";

    // 测试页
    testDefaults[kImageDir] = mp.testImageDir;
    testDefaults[kMinGray] = mp.testThreshMin;
    testDefaults[kMaxGray] = mp.testThreshMax;
    testDefaults[kOpen] = mp.testOpenRadius;
    testDefaults[kClose] = mp.testCloseRadius;
    testDefaults[kWidthMin] = mp.selectWidthMin;
    testDefaults[kWidthMax] = mp.selectWidthMax;
    testDefaults[kAreaMin] = mp.selectAreaMin;
    testDefaults[kAreaMax] = mp.selectAreaMax;
    testDefaults[kMult] = mp.scaleImageMult > 0 ? mp.scaleImageMult : 1;
    testDefaults[kAdd] = mp.scaleImageMult > 0 ? mp.scaleImageAdd : 0;
    testDefaults[kAngleStart] = mp.findAngleStartDeg;
    testDefaults[kAngleExtent] = mp.findAngleExtentDeg;
    testDefaults[kScaleMin] = mp.findScaleMin;
    testDefaults[kScaleMax] = mp.findScaleMax;
    testDefaults[kMinScore] = mp.findMinScore;
    testDefaults[kNumMatches] = mp.findNumMatches;
    testDefaults[kMaxOverlap] = mp.findMaxOverlap;
    testDefaults[kNumLevels] = mp.findNumLevels.split(',').value(0).trimmed().toInt();
    testDefaults[kGreediness] = mp.findGreediness;

    // 创建页
    createDefaults[kTrainImage] = mp.trainImagePath;
    createDefaults[kSavePath] = mp.modelPath;
    createDefaults[kMinGray] = mp.createThreshMin;
    createDefaults[kMaxGray] = mp.createThreshMax;
    createDefaults[kOpen] = mp.createOpenRadius;
    createDefaults[kClose] = mp.createCloseRadius;
    createDefaults[kWidthMin] = mp.selectWidthMin;
    createDefaults[kWidthMax] = mp.selectWidthMax;
    createDefaults[kAreaMin] = mp.selectAreaMin;
    createDefaults[kAreaMax] = mp.selectAreaMax;
    createDefaults[kCreateLevels] = mp.modelNumLevels;
    createDefaults[kAngleStart] = mp.modelAngleStartDeg;
    createDefaults[kAngleExtent] = mp.modelAngleExtentDeg;
    createDefaults[kScaleMin] = mp.modelScaleMin;
    createDefaults[kScaleMax] = mp.modelScaleMax;
    const QStringList metrics = { "use_polarity", "ignore_color_polarity", "ignore_local_polarity" };
    createDefaults[kMetric] = qMax(0, metrics.indexOf(mp.modelMetric));
    createDefaults[kMinContrast] = mp.modelMinContrast;
}

// 从参数表读取数值。
double halconmatching::paramValueIn(const QMap<QString, QWidget*>& params, const QString& label, double fallback) const
{
    auto it = params.constFind(label);
    if (it != params.constEnd())
    {
        if (auto* box = qobject_cast<QDoubleSpinBox*>(it.value()))
        {
            return box->value();
        }
    }
    return fallback;
}

// 从参数表读取文本。
QString halconmatching::paramTextIn(const QMap<QString, QWidget*>& params, const QString& label) const
{
    auto it = params.constFind(label);
    if (it != params.constEnd())
    {
        if (auto* edit = qobject_cast<QLineEdit*>(it.value())) return edit->text();
        if (auto* combo = qobject_cast<QComboBox*>(it.value())) return combo->currentText();
    }
    return QString();
}

// 读取测试页参数数值。
double halconmatching::paramValue(const QString& label, double fallback) const
{
    return paramValueIn(testParams_, label, fallback);
}

// 读取测试页参数文本。
QString halconmatching::paramText(const QString& label) const
{
    return paramTextIn(testParams_, label);
}

// ------------------- 测试流程 -------------------

// 从界面读取测试参数。
TestParams halconmatching::readTestParams() const
{
    TestParams p;
    // 没有选中行时默认使用第一张图片
    int currentRow = testImageTable_ ? testImageTable_->currentRow() : -1;
    if (currentRow < 0 && testImageTable_ && testImageTable_->rowCount() > 0)
    {
        currentRow = 0;
    }
    if (testImageTable_ && currentRow >= 0 && testImageTable_->item(currentRow, 0))
    {
        p.imagePath = testImageTable_->item(currentRow, 0)->data(Qt::UserRole).toString();
    }
    else
    {
        p.imagePath = currentTestImagePath_;
    }
    const int profileIndex = qBound(0, currentModel_, modelProfiles().size() - 1);
    p.modelPath = QDir::fromNativeSeparators(modelShmPath(profileIndex));
    p.profileId = modelProfiles()[profileIndex].id;
    p.threshMin = paramValue("灰度阈值下限 (MinGray):", 0);
    p.threshMax = paramValue("灰度阈值上限 (MaxGray):", 100);
    p.openRadius = paramValue("开运算半径 (Opening):", 15);
    p.closeRadius = paramValue("闭运算半径 (Closing):", 5);
    p.selectWidthMin = paramValue("宽度下限 (WidthMin):", 0);
    p.selectWidthMax = paramValue("宽度上限 (WidthMax):", 0);
    p.selectAreaMin = paramValue("面积下限 (AreaMin):", 0);
    p.selectAreaMax = paramValue("面积上限 (AreaMax):", 0);
    p.scaleImageMult = paramValue("缩放倍数 (Mult):", 1);
    p.scaleImageAdd = paramValue("偏移量 (Add):", 0);
    p.row1 = testRoiRow1_;
    p.col1 = testRoiCol1_;
    p.row2 = testRoiRow2_;
    p.col2 = testRoiCol2_;
    p.angleStartDeg = paramValue("起始角度 (AngleStart °):", 0);
    p.angleExtentDeg = paramValue("角度范围 (AngleExtent °):", 90);
    p.scaleMin = paramValue("最小尺度 (ScaleMin):", 0.93);
    p.scaleMax = paramValue("最大尺度 (ScaleMax):", 1.07);
    p.minScore = paramValue("最小匹配分数 (MinScore):", 0.2);
    p.numMatches = static_cast<int>(paramValue("最大匹配个数 (NumMatches):", 1));
    p.maxOverlap = paramValue("最大重叠 (MaxOverlap):", 0.5);
    p.numLevelsUpper = static_cast<int>(paramValue("金字塔层数上限 (NumLevels):", 7));
    p.greediness = paramValue("搜索贪婪度 (Greediness):", 0.75);
    return p;
}

// 填充步骤列表。
void halconmatching::fillStepList(QListWidget* list, const QStringList& names)
{
    if (!list) return;
    list->clear();
    for (int i = 0; i < names.size(); ++i)
    {
        list->addItem(QString("[ ] %1. %2").arg(i + 1).arg(names[i]));
    }
}

// 更新步骤状态标记。
void halconmatching::markStep(QListWidget* list, const QStringList& names, int step, const QString& tag, qint64 elapsedMs)
{
    if (!list || step < 0 || step >= list->count()) return;
    QString text = QString("%1 %2. %3").arg(tag).arg(step + 1).arg(names.value(step));
    if (elapsedMs >= 0) text += QString("  [%1 ms]").arg(elapsedMs);
    list->item(step)->setText(text);
    list->setCurrentRow(step);
}

// 追加测试日志。
void halconmatching::appendTestLog(const QString& text)
{
    if (!logView_) return;
    logView_->appendPlainText(QString("[%1] [测试] %2").arg(QTime::currentTime().toString("HH:mm:ss"), text));
}

// 清空结果列并丢弃预览图。
void halconmatching::clearResults()
{
    rowPreviews_.clear();
    if (!testImageTable_) return;
    for (int row = 0; row < testImageTable_->rowCount(); ++row)
    {
        for (int col = 2; col <= 4; ++col)
        {
            if (auto* item = testImageTable_->item(row, col))
            {
                item->setText("-");
            }
        }
    }
}

// 在图片结果表中查找指定图片的行。
int halconmatching::findImageRow(const QString& imagePath) const
{
    if (!testImageTable_) return -1;
    const QString normalized = QDir::fromNativeSeparators(imagePath);
    for (int row = 0; row < testImageTable_->rowCount(); ++row)
    {
        auto* item = testImageTable_->item(row, 0);
        if (item && QDir::fromNativeSeparators(item->data(Qt::UserRole).toString()) == normalized)
        {
            return row;
        }
    }
    return -1;
}

// 更新图片结果表中的一行。
void halconmatching::updateImageRow(const QString& imagePath, const QString& result, const QString& score,
                                    const QString& scale, const QString& elapsed, const QImage& preview)
{
    const int row = findImageRow(imagePath);
    if (row < 0) return;
    if (auto* item = testImageTable_->item(row, 2))
    {
        item->setText(result);
        item->setForeground(result == QString("成功") ? theme_.textSecondary : theme_.danger);
    }
    if (auto* item = testImageTable_->item(row, 3)) item->setText(score);
    if (auto* item = testImageTable_->item(row, 4)) item->setText(scale);
    if (auto* item = testImageTable_->item(row, 5)) item->setText(elapsed);
    if (!preview.isNull())
    {
        // 原图大小直接存，全部保留（图片很多时占用内存较大）
        rowPreviews_[QDir::fromNativeSeparators(imagePath)] = preview;
    }
}

// 从图片路径得到产品名称（photo 目录取上一级）。
QString halconmatching::productNameFromPath(const QString& imagePath)
{
    QDir dir = QFileInfo(imagePath).dir();
    QString name = dir.dirName();
    if (name.compare("photo", Qt::CaseInsensitive) == 0)
    {
        dir.cdUp();
        name = dir.dirName();
    }
    return name;
}

// 重置测试会话。
void halconmatching::resetTestSession(bool clearResultTable, const QString& logMessage)
{
    testSession_ = TestSession();
    testRoiSelecting_ = false;
    if (testCanvas_)
    {
        testCanvas_->setRoiMode(false);
        testCanvas_->clearImage();
    }
    const QStringList stepNames = HalconPipeline::testStepNames(currentProfile());
    fillStepList(testStepList_, stepNames);
    if (testProgressLabel_) testProgressLabel_->setText(QString("步骤进度: 0/%1").arg(stepNames.size()));
    if (clearResultTable) clearResults();
    if (!logMessage.isEmpty()) appendTestLog(logMessage);
}

// 执行测试步骤。
void halconmatching::runTestSteps(int count)
{
    if (busy_) return;

    const ModelProfile& profile = currentProfile();
    TestParams p = readTestParams();
    if (p.imagePath.isEmpty())
    {
        QMessageBox::information(this, "提示", "请先选择测试图片。");
        return;
    }

    const QStringList stepNames = HalconPipeline::testStepNames(profile);
    const int roiIndex = HalconPipeline::testRoiStepIndex(profile);
    const QString sig = p.signature();

    if (!testSession_.signature.isEmpty() && testSession_.signature != sig)
    {
        if (testSession_.completedSteps <= roiIndex && testSession_.baseSignature == p.signatureWithoutRoi())
        {
            testSession_.signature = sig;
        }
        else
        {
            resetTestSession(true, "测试图片、模板、型号或参数已变化，自动重置步骤。");
        }
    }
    if (testSession_.signature.isEmpty())
    {
        testSession_.signature = sig;
        testSession_.baseSignature = p.signatureWithoutRoi();
        fillStepList(testStepList_, stepNames);
    }
    if (testSession_.completedSteps >= stepNames.size())
    {
        resetTestSession(true, QString());
        testSession_.signature = sig;
        testSession_.baseSignature = p.signatureWithoutRoi();
        fillStepList(testStepList_, stepNames);
    }

    // 框选步骤：第一次点击进入等待框选，第二次点击继续
    if (roiIndex >= 0 && count == 1 && testSession_.completedSteps == roiIndex && !testRoiSelecting_)
    {
        testRoiSelecting_ = true;
        markStep(testStepList_, stepNames, roiIndex, "[>]");
        statusLabel_->setText(QString("步骤 %1/%2 框选区域：请在图像上拖动青色框选区域，完成后再次点击 [单步执行]。")
            .arg(roiIndex + 1).arg(stepNames.size()));
        testCanvas_->setRoiMode(true);
        return;
    }

    busy_ = true;
    updateButtonsEnabled();
    QElapsedTimer totalTimer;
    totalTimer.start();
    bool matchFailed = false;

    try
    {
        int ran = 0;
        while (ran < count && testSession_.completedSteps < stepNames.size())
        {
            const int step = testSession_.completedSteps;
            markStep(testStepList_, stepNames, step, "[>]");
            const QString running = QString("正在执行步骤 %1/%2: %3").arg(step + 1).arg(stepNames.size()).arg(stepNames[step]);
            statusLabel_->setText("状态: 测试 - " + running);
            QElapsedTimer stepTimer;
            stepTimer.start();
            const bool buildPreview = count == 1 || step == stepNames.size() - 1;
            StepResult r = HalconPipeline::executeTestStep(testSession_, step, p, profile, buildPreview);
            const qint64 ms = stepTimer.elapsed();
            testSession_.totalElapsedMs += ms;
            testSession_.completedSteps = step + 1;
            markStep(testStepList_, stepNames, step, "[OK]", ms);
            if (roiIndex >= 0 && step == roiIndex)
            {
                testRoiSelecting_ = false;
                testCanvas_->setRoiMode(false);
            }
            if (!r.preview.isNull() && (count == 1 || step == stepNames.size() - 1))
            {
                testCanvas_->setImage(r.preview);
            }
            appendTestLog(QString("%1  (本步耗时: %2 ms)").arg(r.log).arg(ms));
            if (testProgressLabel_)
            {
                testProgressLabel_->setText(QString("步骤进度: %1/%2").arg(testSession_.completedSteps).arg(stepNames.size()));
            }

            if (step == stepNames.size() - 1)
            {
                if (r.matches.isEmpty())
                {
                    matchFailed = true;
                    updateImageRow(p.imagePath, "失败", "-", "-", QString::number(testSession_.totalElapsedMs), r.preview);
                    appendTestLog("[匹配失败] 未找到满足条件的匹配目标。");
                }
                else
                {
                    updateImageRow(p.imagePath, "成功", QString::number(r.matches.first().score, 'f', 4),
                                   QString::number(r.matches.first().scale, 'f', 4),
                                   QString::number(testSession_.totalElapsedMs), r.preview);
                }
            }

            statusLabel_->setText(QString("状态: 测试已完成步骤 %1/%2，本步耗时: %3 ms")
                .arg(testSession_.completedSteps).arg(stepNames.size()).arg(ms));
            ran++;
            QApplication::processEvents();
        }

        appendTestLog(QString("当前测试图执行结束，总耗时: %1 ms").arg(totalTimer.elapsed()));
        if (matchFailed)
        {
            statusLabel_->setText("状态: 匹配失败 - 未找到满足条件的匹配目标。");
            QMessageBox::warning(this, "匹配失败",
                "匹配失败：未找到满足条件的匹配目标。\r\n请检查型号参数、阈值、模板、MinScore、角度范围或框选区域参数。");
        }
        else if (testSession_.completedSteps >= stepNames.size())
        {
            statusLabel_->setText(QString("状态: 当前测试图全部步骤完成，总耗时: %1 ms").arg(totalTimer.elapsed()));
        }
    }
    catch (const std::exception& ex)
    {
        const int failedStep = testSession_.completedSteps;
        if (failedStep < stepNames.size())
        {
            markStep(testStepList_, stepNames, failedStep, "[!]");
        }
        const QString msg = QString("步骤 %1 执行失败: %2").arg(failedStep + 1).arg(QString::fromUtf8(ex.what()));
        statusLabel_->setText("状态: 测试失败 - " + msg);
        appendTestLog("[错误] " + msg);
    }

    busy_ = false;
    updateButtonsEnabled();
}

// 批量匹配目录中的所有图片。
void halconmatching::runBatchMatch()
{
    if (busy_ || !testImageTable_) return;
    if (testImageTable_->rowCount() == 0)
    {
        QMessageBox::warning(this, "提示", "测试图片目录中没有找到图片文件。");
        return;
    }

    resetTestSession(true, QString());
    clearResults();

    QPushButton* stopButton = nullptr;
    for (auto* b : findChildren<QPushButton*>())
    {
        if (b->text() == "停止批量") stopButton = b;
    }

    busy_ = true;
    batchRunning_ = true;
    batchStop_ = false;
    updateButtonsEnabled();

    appendTestLog(QString("开始批量匹配，共 %1 张图片").arg(testImageTable_->rowCount()));

    int okCount = 0;
    int failCount = 0;

    for (int i = 0; i < testImageTable_->rowCount(); ++i)
    {
        QApplication::processEvents();
        if (batchStop_)
        {
            appendTestLog("收到停止请求，正在停止批量匹配...");
            break;
        }

        const QString file = testImageTable_->item(i, 0)->data(Qt::UserRole).toString();
        currentTestImagePath_ = file;
        testImageTable_->setCurrentCell(i, 0);
        statusLabel_->setText(QString("状态: 批量匹配 (%1/%2): %3").arg(i + 1).arg(testImageTable_->rowCount()).arg(QFileInfo(file).fileName()));
        if (testProgressLabel_)
        {
            testProgressLabel_->setText(QString("批量进度: %1/%2").arg(i + 1).arg(testImageTable_->rowCount()));
        }
        QApplication::processEvents();
        TestParams p = readTestParams();
        p.imagePath = file;

        // 按图片选择对应的模板项与型号
        const ModelProfile& profile = currentProfile();
        const QStringList stepNames = HalconPipeline::testStepNames(profile);

        QElapsedTimer sw;
        sw.start();
        TestSession session;
        session.signature = p.signature();
        session.baseSignature = p.signatureWithoutRoi();
        try
        {
            StepResult last;
            for (int st = 0; st < stepNames.size(); ++st)
            {
                last = HalconPipeline::executeTestStep(session, st, p, profile, st == stepNames.size() - 1);
            }
            for (int st = 0; st < stepNames.size(); ++st) markStep(testStepList_, stepNames, st, "[OK]");
            if (testProgressLabel_) testProgressLabel_->setText(QString("步骤进度: %1/%1").arg(stepNames.size()));
            if (!last.preview.isNull()) testCanvas_->setImage(last.preview);

            const QString fileName = QFileInfo(file).fileName();
            if (last.matches.isEmpty())
            {
                failCount++;
                updateImageRow(file, "失败", "-", "-", QString::number(sw.elapsed()), last.preview);
                appendTestLog(QString("[%1/%2] %3 -> [匹配失败] 未找到满足条件的匹配目标，耗时: %4 ms")
                    .arg(i + 1).arg(testImageTable_->rowCount()).arg(fileName).arg(sw.elapsed()));
            }
            else
            {
                okCount++;
                updateImageRow(file, "成功", QString::number(last.matches.first().score, 'f', 4),
                               QString::number(last.matches.first().scale, 'f', 4), QString::number(sw.elapsed()), last.preview);
                appendTestLog(QString("[%1/%2] %3 -> 匹配数: %4，耗时: %5 ms，最高分: %6")
                    .arg(i + 1).arg(testImageTable_->rowCount()).arg(fileName).arg(last.matches.size())
                    .arg(sw.elapsed()).arg(last.matches.first().score, 0, 'f', 4));
            }
        }
        catch (const std::exception& ex)
        {
            failCount++;
            updateImageRow(file, "异常", "-", "-", "-");
            appendTestLog(QString("[错误] %1 匹配失败: %2").arg(QFileInfo(file).fileName(), QString::fromUtf8(ex.what())));
        }
    }

    if (batchStop_) appendTestLog("批量匹配已手动停止。");
    appendTestLog(QString("批量匹配结束: 成功 %1 张，失败 %2 张。").arg(okCount).arg(failCount));
    statusLabel_->setText(QString("状态: 批量匹配结束 (成功 %1, 失败 %2)").arg(okCount).arg(failCount));

    batchRunning_ = false;
    busy_ = false;
    updateButtonsEnabled();
}

// ------------------- 创建模板流程 -------------------

// 从界面读取创建参数。
CreateParams halconmatching::readCreateParams() const
{
    CreateParams p;
    p.trainImagePath = QDir::fromNativeSeparators(paramTextIn(createParams_, "建模基准图像:").trimmed());
    p.modelPath = QDir::fromNativeSeparators(paramTextIn(createParams_, "模板保存路径:").trimmed());
    p.threshMin = paramValueIn(createParams_, "灰度阈值下限 (MinGray):", 0);
    p.threshMax = paramValueIn(createParams_, "灰度阈值上限 (MaxGray):", 100);
    p.openRadius = paramValueIn(createParams_, "开运算半径 (Opening):", 15);
    p.closeRadius = paramValueIn(createParams_, "闭运算半径 (Closing):", 3.5);
    p.selectWidthMin = paramValueIn(createParams_, "宽度下限 (WidthMin):", 0);
    p.selectWidthMax = paramValueIn(createParams_, "宽度上限 (WidthMax):", 0);
    p.selectAreaMin = paramValueIn(createParams_, "面积下限 (AreaMin):", 0);
    p.selectAreaMax = paramValueIn(createParams_, "面积上限 (AreaMax):", 0);
    p.row1 = createRoiRow1_;
    p.col1 = createRoiCol1_;
    p.row2 = createRoiRow2_;
    p.col2 = createRoiCol2_;
    p.modelNumLevels = static_cast<int>(paramValueIn(createParams_, "金字塔层数 (NumLevels):", 7));
    p.modelAngleStartDeg = paramValueIn(createParams_, "起始角度 (AngleStart °):", 0);
    p.modelAngleExtentDeg = paramValueIn(createParams_, "角度范围 (AngleExtent °):", 360);
    p.modelScaleMin = paramValueIn(createParams_, "最小尺度 (ScaleMin):", 0.93);
    p.modelScaleMax = paramValueIn(createParams_, "最大尺度 (ScaleMax):", 1.07);
    p.modelMetric = paramTextIn(createParams_, "极性模式 (Metric):");
    if (p.modelMetric.isEmpty()) p.modelMetric = "use_polarity";
    p.modelMinContrast = static_cast<int>(paramValueIn(createParams_, "最小对比度 (MinContrast):", 2));
    return p;
}

// 追加创建日志。
void halconmatching::appendCreateLog(const QString& text)
{
    if (!logView_) return;
    logView_->appendPlainText(QString("[%1] [创建] %2").arg(QTime::currentTime().toString("HH:mm:ss"), text));
}

// 重置创建会话。
void halconmatching::resetCreateSession(const QString& logMessage)
{
    createSession_ = CreateSession();
    createRoiSelecting_ = false;
    if (createCanvas_)
    {
        createCanvas_->setRoiMode(false);
        createCanvas_->clearImage();
    }
    const QStringList stepNames = HalconPipeline::createStepNames(currentProfile());
    fillStepList(createStepList_, stepNames);
    if (createProgressLabel_) createProgressLabel_->setText(QString("步骤进度: 0/%1").arg(stepNames.size()));
    if (!logMessage.isEmpty()) appendCreateLog(logMessage);
}

// 执行创建步骤。
void halconmatching::runCreateSteps(int count)
{
    if (busy_) return;

    const ModelProfile& profile = currentProfile();
    CreateParams p = readCreateParams();
    const QStringList stepNames = HalconPipeline::createStepNames(profile);
    const int roiIndex = HalconPipeline::createRoiStepIndex(profile);
    const QString sig = p.signature();

    if (!createSession_.signature.isEmpty() && createSession_.signature != sig)
    {
        if (createSession_.completedSteps <= roiIndex && createSession_.baseSignature == p.signatureWithoutRoi())
        {
            createSession_.signature = sig;
        }
        else
        {
            resetCreateSession("创建参数、型号或路径已变化，自动重置步骤。");
        }
    }
    if (createSession_.signature.isEmpty())
    {
        createSession_.signature = sig;
        createSession_.baseSignature = p.signatureWithoutRoi();
        fillStepList(createStepList_, stepNames);
    }
    if (createSession_.completedSteps >= stepNames.size())
    {
        resetCreateSession(QString());
        createSession_.signature = sig;
        createSession_.baseSignature = p.signatureWithoutRoi();
        fillStepList(createStepList_, stepNames);
    }

    // 框选步骤：第一次点击进入等待框选，第二次点击继续
    if (count == 1 && createSession_.completedSteps == roiIndex && !createRoiSelecting_)
    {
        createRoiSelecting_ = true;
        markStep(createStepList_, stepNames, roiIndex, "[>]");
        statusLabel_->setText(QString("步骤 %1/%2 框选区域：请在图像上拖动青色框选区域，完成后再次点击 [单步执行]。")
            .arg(roiIndex + 1).arg(stepNames.size()));
        createCanvas_->setRoiMode(true);
        return;
    }

    busy_ = true;
    updateButtonsEnabled();
    QElapsedTimer totalTimer;
    totalTimer.start();

    try
    {
        int ran = 0;
        while (ran < count && createSession_.completedSteps < stepNames.size())
        {
            const int step = createSession_.completedSteps;
            markStep(createStepList_, stepNames, step, "[>]");
            const QString running = QString("正在执行步骤 %1/%2: %3").arg(step + 1).arg(stepNames.size()).arg(stepNames[step]);
            statusLabel_->setText("状态: 创建模板 - " + running);

            QElapsedTimer stepTimer;
            stepTimer.start();
            StepResult r = HalconPipeline::executeCreateStep(createSession_, step, p, profile);
            const qint64 ms = stepTimer.elapsed();
            createSession_.completedSteps = step + 1;
            markStep(createStepList_, stepNames, step, "[OK]", ms);
            if (step == roiIndex)
            {
                createRoiSelecting_ = false;
                createCanvas_->setRoiMode(false);
            }
            if (!r.preview.isNull()) createCanvas_->setImage(r.preview);
            appendCreateLog(QString("%1  (本步耗时: %2 ms)").arg(r.log).arg(ms));
            if (createProgressLabel_)
            {
                createProgressLabel_->setText(QString("步骤进度: %1/%2").arg(createSession_.completedSteps).arg(stepNames.size()));
            }
            statusLabel_->setText(QString("状态: 创建模板已完成步骤 %1/%2，本步耗时: %3 ms")
                .arg(createSession_.completedSteps).arg(stepNames.size()).arg(ms));
            ran++;
            QApplication::processEvents();
        }

        appendCreateLog(QString("创建模板执行结束，总耗时: %1 ms").arg(totalTimer.elapsed()));
        if (createSession_.completedSteps >= stepNames.size())
        {
            statusLabel_->setText(QString("状态: 创建模板流程全部完成，模板文件已保存。总耗时: %1 ms").arg(totalTimer.elapsed()));
            appendCreateLog(QString("创建模板全部步骤完成，总耗时: %1 ms").arg(totalTimer.elapsed()));
        }
    }
    catch (const std::exception& ex)
    {
        const int failedStep = createSession_.completedSteps;
        if (failedStep < stepNames.size())
        {
            markStep(createStepList_, stepNames, failedStep, "[!]");
        }
        const QString msg = QString("步骤 %1 执行失败: %2").arg(failedStep + 1).arg(QString::fromUtf8(ex.what()));
        appendCreateLog("[错误] " + msg);
        statusLabel_->setText("状态: 创建模板失败 - " + msg);
    }

    busy_ = false;
    updateButtonsEnabled();
}
