#include "pch.h"
#include "settingsdialog.h"

// 构造设置窗口。
SettingsDialog::SettingsDialog(const QVector<ThemePalette>& themes, const QString& currentThemeId,
                               const QStringList& modelNames,
                               const QStringList& modelShmPaths, const QStringList& modelMatchFileNames,
                               QWidget* parent)
    : QDialog(parent)
    , themes_(themes)
    , currentThemeId_(currentThemeId)
    , modelNames_(modelNames)
    , modelShmPaths_(modelShmPaths)
    , modelMatchFileNames_(modelMatchFileNames)
    , categories_(nullptr)
    , pages_(nullptr)
    , themeCombo_(nullptr)
{
    setWindowTitle("设置");
    setWindowFlag(Qt::WindowContextHelpButtonHint, false);
    resize(920, 620);
    applyTitleBarTheme(this, isDarkTheme());

    auto* root = new QHBoxLayout(this);
    root->setContentsMargins(0, 0, 0, 0);
    root->setSpacing(0);

    categories_ = new QListWidget(this);
    categories_->setObjectName("settingsCategories");
    categories_->setFixedWidth(220);
    categories_->addItem("外观");
    categories_->addItem("模板配置");
    categories_->addItem("关于");

    pages_ = new QStackedWidget(this);
    pages_->addWidget(createAppearancePage());
    pages_->addWidget(createModelRenamePage());
    pages_->addWidget(createAboutPage());

    root->addWidget(categories_);
    root->addWidget(pages_, 1);

    connect(categories_, &QListWidget::currentRowChanged, pages_, &QStackedWidget::setCurrentIndex);
    categories_->setCurrentRow(0);
}

// 当前主题是否为深色。
bool SettingsDialog::isDarkTheme() const
{
    for (const ThemePalette& theme : themes_)
    {
        if (theme.id == currentThemeId_)
        {
            return theme.dark;
        }
    }
    return true;
}

// 主题预览图标。
QIcon SettingsDialog::themeIcon(const ThemePalette& theme)
{
    QPixmap pixmap(48, 22);
    pixmap.fill(theme.windowBackground);
    QPainter painter(&pixmap);
    painter.fillRect(2, 2, 44, 18, theme.surface);
    painter.fillRect(6, 6, 9, 10, theme.accent);
    painter.fillRect(19, 7, 22, 2, theme.textPrimary);
    painter.fillRect(19, 12, 15, 2, theme.textPrimary);
    painter.end();
    return QIcon(pixmap);
}

// 创建一行设置项。
QWidget* SettingsDialog::createSettingRow(const QString& title, const QString& description, QWidget* control)
{
    auto* row = new QWidget;
    row->setObjectName("settingsRow");
    auto* layout = new QHBoxLayout(row);
    layout->setContentsMargins(0, 14, 0, 14);
    layout->setSpacing(16);

    auto* textLayout = new QVBoxLayout;
    textLayout->setSpacing(4);
    auto* titleLabel = new QLabel(title);
    titleLabel->setObjectName("settingTitle");
    auto* descLabel = new QLabel(description);
    descLabel->setObjectName("settingDescription");
    descLabel->setWordWrap(true);
    textLayout->addWidget(titleLabel);
    textLayout->addWidget(descLabel);

    layout->addLayout(textLayout, 1);
    if (control)
    {
        control->setMinimumWidth(220);
        layout->addWidget(control, 0, Qt::AlignVCenter);
    }
    return row;
}

// 创建“外观”页。
QWidget* SettingsDialog::createAppearancePage()
{
    auto* page = new QWidget;
    auto* layout = new QVBoxLayout(page);
    layout->setContentsMargins(28, 24, 28, 24);
    layout->setSpacing(12);

    auto* title = new QLabel("外观");
    title->setObjectName("settingsPageTitle");
    layout->addWidget(title);

    themeCombo_ = new QComboBox;
    for (const ThemePalette& theme : themes_)
    {
        themeCombo_->addItem(themeIcon(theme), theme.displayName, theme.id);
    }
    const int current = themeCombo_->findData(currentThemeId_);
    themeCombo_->setCurrentIndex(current >= 0 ? current : 0);
    connect(themeCombo_, QOverload<int>::of(&QComboBox::currentIndexChanged), this, [this](int index) {
        currentThemeId_ = themeCombo_->itemData(index).toString();
        emit themeSelected(currentThemeId_);
    });

    layout->addWidget(createSettingRow(
        "主题",
        "选择界面配色方案。主题文件位于 exe 同目录的 themes 文件夹，新增一个 .toml 文件即可增加主题。",
        themeCombo_));

    layout->addStretch(1);
    return page;
}

// 创建“模板配置”页：每个模板的模板文件与匹配文件名。
QWidget* SettingsDialog::createModelRenamePage()
{
    auto* page = new QWidget;
    auto* layout = new QVBoxLayout(page);
    layout->setContentsMargins(28, 24, 28, 24);
    layout->setSpacing(6);

    auto* title = new QLabel("模板配置");
    title->setObjectName("settingsPageTitle");
    layout->addWidget(title);

    for (int i = 0; i < modelNames_.size(); ++i)
    {
        // 左侧：中文名 + 模板文件 + 匹配文件名，右侧修改按钮
        auto* nameLabel = new QLabel(modelNames_.value(i));
        nameLabel->setObjectName("settingTitle");
        auto* dirLabel = new QLabel;
        dirLabel->setObjectName("settingDescription");
        auto* matchLabel = new QLabel;
        matchLabel->setObjectName("settingDescription");

        auto updateLabels = [this, i, dirLabel, matchLabel]() {
            const QString path = modelShmPaths_.value(i);
            const QString fileName = path.isEmpty() ? QString() : QFileInfo(path).fileName();
            dirLabel->setText("模板文件: " + (fileName.isEmpty() ? QString("未设置") : fileName));
            dirLabel->setToolTip(QDir::toNativeSeparators(path));
            const QString match = modelMatchFileNames_.value(i);
            matchLabel->setText("匹配文件名: " + (match.isEmpty() ? QString("全部") : match));
            matchLabel->setToolTip(match);
        };
        updateLabels();

        auto* editButton = new QPushButton("修改");
        editButton->setObjectName("smallButton");
        editButton->setCursor(Qt::PointingHandCursor);
        connect(editButton, &QPushButton::clicked, this, [this, i, updateLabels]() {
            editModelConfig(i);
            updateLabels();
        });

        auto* textLayout = new QVBoxLayout;
        textLayout->setSpacing(4);
        textLayout->addWidget(nameLabel);
        textLayout->addWidget(dirLabel);
        textLayout->addWidget(matchLabel);

        auto* row = new QWidget;
        row->setObjectName("settingsRow");
        auto* rowLayout = new QHBoxLayout(row);
        rowLayout->setContentsMargins(0, 14, 0, 14);
        rowLayout->addLayout(textLayout, 1);
        rowLayout->addWidget(editButton, 0, Qt::AlignVCenter);
        layout->addWidget(row);
    }

    layout->addStretch(1);
    return page;
}

// 编辑某个模板的中文名、模板文件与匹配文件名。
void SettingsDialog::editModelConfig(int index)
{
    if (index < 0 || index >= modelNames_.size()) return;

    QDialog dialog(this);
    dialog.setWindowTitle("模板配置");
    dialog.setWindowFlag(Qt::WindowContextHelpButtonHint, false);
    applyTitleBarTheme(&dialog, isDarkTheme());
    dialog.setMinimumWidth(620);
    auto* layout = new QVBoxLayout(&dialog);

    // 中文名
    auto* nameRow = new QHBoxLayout;
    nameRow->addWidget(new QLabel("中文名:"));
    auto* nameEdit = new QLineEdit(modelNames_.value(index));
    nameRow->addWidget(nameEdit, 1);
    layout->addLayout(nameRow);

    // 模板文件（.shm）
    auto* shmRow = new QHBoxLayout;
    shmRow->addWidget(new QLabel("模板文件:"));
    auto* shmEdit = new QLineEdit(index < modelShmPaths_.size() ? modelShmPaths_[index] : QString());
    shmRow->addWidget(shmEdit, 1);
    auto* browseButton = new QPushButton("浏览...");
    shmRow->addWidget(browseButton);
    layout->addLayout(shmRow);

    // 匹配文件名（四类，已有自定义值时保留）
    auto* matchRow = new QHBoxLayout;
    matchRow->addWidget(new QLabel("匹配文件名:"));
    auto* matchCombo = new QComboBox;
    matchCombo->addItems({ "全部", "Main.IMAGE_ID_Line1.jpg", "Main.IMAGE_ID_Line2.jpg", "Main.IMAGE_ID_Line3.jpg" });
    const QString matchValue = modelMatchFileNames_.value(index);
    if (!matchValue.isEmpty() && matchCombo->findText(matchValue) < 0)
    {
        matchCombo->addItem(matchValue);
    }
    matchCombo->setCurrentText(matchValue.isEmpty() ? "全部" : matchValue);
    matchRow->addWidget(matchCombo, 1);
    layout->addLayout(matchRow);

    auto* buttons = new QHBoxLayout;
    buttons->addStretch(1);
    auto* okButton = new QPushButton("确定");
    auto* cancelButton = new QPushButton("取消");
    okButton->setObjectName("primaryButton");
    cancelButton->setObjectName("smallButton");
    buttons->addWidget(okButton);
    buttons->addWidget(cancelButton);
    layout->addLayout(buttons);

    connect(browseButton, &QPushButton::clicked, &dialog, [&dialog, shmEdit]() {
        const QString file = QFileDialog::getOpenFileName(&dialog, "选择模板文件", shmEdit->text(), "HALCON 模板 (*.shm);;所有文件 (*.*)");
        if (!file.isEmpty()) shmEdit->setText(QDir::toNativeSeparators(file));
    });
    connect(okButton, &QPushButton::clicked, &dialog, &QDialog::accept);
    connect(cancelButton, &QPushButton::clicked, &dialog, &QDialog::reject);

    if (dialog.exec() != QDialog::Accepted) return;

    const QString name = nameEdit->text().trimmed();
    const QString shm = shmEdit->text().trimmed();
    const QString matchFileName = matchCombo->currentText().trimmed();
    if (index < modelShmPaths_.size()) modelShmPaths_[index] = shm;
    if (index < modelMatchFileNames_.size()) modelMatchFileNames_[index] = matchFileName;
    if (!name.isEmpty()) modelNames_[index] = name;
    emit modelConfigChanged(index, name, shm, matchFileName);
}

// 创建“关于”页。
QWidget* SettingsDialog::createAboutPage()
{
    auto* page = new QWidget;
    auto* layout = new QVBoxLayout(page);
    layout->setContentsMargins(28, 24, 28, 24);
    layout->setSpacing(10);

    auto* title = new QLabel("关于");
    title->setObjectName("settingsPageTitle");
    layout->addWidget(title);

    layout->addWidget(createSettingRow("halcon-matching", "基于 Qt Widgets 与 HALCON 20.11 的形状模板匹配调试工具。", nullptr));
    layout->addWidget(createSettingRow("配置文件", "halcon_matching_settings.toml（exe 同目录）", nullptr));
    layout->addWidget(createSettingRow("主题目录", "themes（exe 同目录，可添加自定义主题）", nullptr));
    layout->addStretch(1);
    return page;
}
