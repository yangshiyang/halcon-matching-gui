#include "pch.h"
#include "settingsdialog.h"

// 构造设置窗口。
SettingsDialog::SettingsDialog(const QVector<ThemePalette>& themes, const QString& currentThemeId,
                               QVector<TemplateConfig>* templateConfigs, const QStringList& modelNames,
                               const QStringList& modelShmPaths, QWidget* parent)
    : QDialog(parent)
    , themes_(themes)
    , currentThemeId_(currentThemeId)
    , templateConfigs_(templateConfigs)
    , modelNames_(modelNames)
    , modelShmPaths_(modelShmPaths)
    , categories_(nullptr)
    , pages_(nullptr)
    , themeCombo_(nullptr)
    , configList_(nullptr)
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
    categories_->addItem("测试配置");
    categories_->addItem("关于");

    pages_ = new QStackedWidget(this);
    pages_->addWidget(createAppearancePage());
    pages_->addWidget(createModelRenamePage());
    pages_->addWidget(createTemplateConfigPage());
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

// 创建“模板配置”页：5 个模板的名称与模板文件。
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
        auto* valueLabel = new QLabel;
        valueLabel->setObjectName("settingTitle");
        valueLabel->setAlignment(Qt::AlignLeft | Qt::AlignVCenter);
        const QString shm = i < modelShmPaths_.size() ? QFileInfo(modelShmPaths_[i]).fileName() : QString();
        valueLabel->setText(shm.isEmpty() ? "未设置" : shm);
        valueLabel->setToolTip(modelShmPaths_.value(i));

        auto* editButton = new QPushButton("修改");
        editButton->setObjectName("smallButton");
        editButton->setCursor(Qt::PointingHandCursor);

        // 别名显示在右侧
        auto* aliasLabel = new QLabel(modelNames_.value(i));
        aliasLabel->setObjectName("settingDescription");

        connect(editButton, &QPushButton::clicked, this, [this, i, valueLabel, aliasLabel]() {
            editModelConfig(i);
            const QString shm = i < modelShmPaths_.size() ? QFileInfo(modelShmPaths_[i]).fileName() : QString();
            valueLabel->setText(shm.isEmpty() ? "未设置" : shm);
            valueLabel->setToolTip(modelShmPaths_.value(i));
            aliasLabel->setText(modelNames_.value(i));
        });

        // 左侧模板文件名，右侧修改按钮
        auto* row = new QWidget;
        row->setObjectName("settingsRow");
        auto* rowLayout = new QHBoxLayout(row);
        rowLayout->setContentsMargins(0, 14, 0, 14);
        rowLayout->addWidget(valueLabel);
        rowLayout->addStretch(1);
        rowLayout->addWidget(aliasLabel);
        rowLayout->addWidget(editButton);
        layout->addWidget(row);
    }

    layout->addStretch(1);
    return page;
}

// 编辑某个模板的名称与模板文件。
void SettingsDialog::editModelConfig(int index)
{
    if (index < 0 || index >= modelNames_.size()) return;

    QDialog dialog(this);
    dialog.setWindowTitle(QString("模板 %1").arg(index + 1));
    dialog.setWindowFlag(Qt::WindowContextHelpButtonHint, false);
    applyTitleBarTheme(&dialog, isDarkTheme());
    dialog.setMinimumWidth(620);
    auto* layout = new QVBoxLayout(&dialog);

    auto* shmRow = new QHBoxLayout;
    shmRow->addWidget(new QLabel("模板文件 (.shm):"));
    auto* shmEdit = new QLineEdit(index < modelShmPaths_.size() ? modelShmPaths_[index] : QString());
    shmRow->addWidget(shmEdit, 1);
    auto* browseButton = new QPushButton("浏览...");
    shmRow->addWidget(browseButton);
    layout->addLayout(shmRow);

    auto* nameRow = new QHBoxLayout;
    nameRow->addWidget(new QLabel("别名/中文名:"));
    auto* nameEdit = new QLineEdit(modelNames_.value(index));
    nameRow->addWidget(nameEdit, 1);
    layout->addLayout(nameRow);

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
    if (index < modelShmPaths_.size()) modelShmPaths_[index] = shm;
    if (!name.isEmpty()) modelNames_[index] = name;
    emit modelConfigChanged(index, name, shm);
}

// 创建“测试配置”页。
QWidget* SettingsDialog::createTemplateConfigPage()
{
    auto* page = new QWidget;
    auto* layout = new QVBoxLayout(page);
    layout->setContentsMargins(28, 24, 28, 24);
    layout->setSpacing(10);

    auto* title = new QLabel("测试配置");
    title->setObjectName("settingsPageTitle");
    layout->addWidget(title);

    auto* hint = new QLabel("一个配置可以组合多个模板：每项选择模板、测试目录和测试文件名。批量测试时按文件名选择对应模板。");
    hint->setObjectName("settingDescription");
    hint->setWordWrap(true);
    layout->addWidget(hint);

    configList_ = new QListWidget;
    layout->addWidget(configList_, 1);

    auto* buttons = new QHBoxLayout;
    auto* addButton = new QPushButton("新建");
    auto* editButton = new QPushButton("编辑");
    auto* deleteButton = new QPushButton("删除");
    for (auto* b : { addButton, editButton, deleteButton })
    {
        b->setObjectName("smallButton");
        b->setCursor(Qt::PointingHandCursor);
        buttons->addWidget(b);
    }
    buttons->addStretch(1);
    layout->addLayout(buttons);

    connect(addButton, &QPushButton::clicked, this, &SettingsDialog::createConfig);
    connect(editButton, &QPushButton::clicked, this, [this]() { editConfig(configList_->currentRow()); });
    connect(deleteButton, &QPushButton::clicked, this, [this]() { deleteConfig(configList_->currentRow()); });
    connect(configList_, &QListWidget::itemDoubleClicked, this, [this](QListWidgetItem*) { editConfig(configList_->currentRow()); });

    refreshConfigList();
    return page;
}

// 刷新配置列表。
void SettingsDialog::refreshConfigList()
{
    if (!configList_ || !templateConfigs_) return;
    const int current = configList_->currentRow();
    configList_->clear();
    for (const TemplateConfig& config : *templateConfigs_)
    {
        auto* item = new QListWidgetItem(config.name, configList_);
        item->setToolTip(config.name);
    }
    if (!templateConfigs_->isEmpty())
    {
        configList_->setCurrentRow(qBound(0, current, templateConfigs_->size() - 1));
    }
}

// 新建配置。
void SettingsDialog::createConfig()
{
    TemplateConfig config;
    config.name = QString("配置 %1").arg(templateConfigs_->size() + 1);
    TemplateEntry entry;
    entry.modelIndex = 0;
    config.entries << entry;

    if (editConfigDialog(config))
    {
        templateConfigs_->append(config);
        refreshConfigList();
        emit templateConfigsChanged();
    }
}

// 编辑配置。
void SettingsDialog::editConfig(int index)
{
    if (!templateConfigs_ || index < 0 || index >= templateConfigs_->size()) return;
    TemplateConfig config = templateConfigs_->at(index);
    if (editConfigDialog(config))
    {
        (*templateConfigs_)[index] = config;
        refreshConfigList();
        emit templateConfigsChanged();
    }
}

// 删除配置。
void SettingsDialog::deleteConfig(int index)
{
    if (!templateConfigs_ || index < 0 || index >= templateConfigs_->size()) return;
    if (QMessageBox::question(this, "删除配置", QString("确定删除模板配置「%1」？").arg(templateConfigs_->at(index).name)) != QMessageBox::Yes) return;
    templateConfigs_->removeAt(index);
    refreshConfigList();
    emit templateConfigsChanged();
}

// 配置编辑对话框。
bool SettingsDialog::editConfigDialog(TemplateConfig& config)
{
    QDialog dialog(this);
    dialog.setWindowTitle("模板配置");
    dialog.setWindowFlag(Qt::WindowContextHelpButtonHint, false);
    applyTitleBarTheme(&dialog, isDarkTheme());
    dialog.resize(820, 480);

    auto* layout = new QVBoxLayout(&dialog);
    auto* nameRow = new QHBoxLayout;
    nameRow->addWidget(new QLabel("配置名称:"));
    auto* nameEdit = new QLineEdit(config.name);
    nameRow->addWidget(nameEdit, 1);
    layout->addLayout(nameRow);

    auto* table = new QTableWidget(0, 3, &dialog);
    table->setHorizontalHeaderLabels({ "模板", "测试目录", "测试文件名" });
    table->horizontalHeader()->setSectionResizeMode(QHeaderView::Stretch);
    table->horizontalHeader()->setSectionResizeMode(0, QHeaderView::ResizeToContents);
    table->verticalHeader()->setVisible(false);
    layout->addWidget(table, 1);

    auto addRow = [&](const TemplateEntry& entry) {
        const int row = table->rowCount();
        table->insertRow(row);
        auto* modelCombo = new QComboBox;
        modelCombo->addItems(modelNames_);
        modelCombo->setCurrentIndex(qBound(0, entry.modelIndex, modelNames_.size() - 1));
        table->setCellWidget(row, 0, modelCombo);
        table->setItem(row, 1, new QTableWidgetItem(entry.testDir));
        table->setItem(row, 2, new QTableWidgetItem(entry.keyword.isEmpty() ? "全部" : entry.keyword));
    };
    for (const TemplateEntry& entry : config.entries)
    {
        addRow(entry);
    }

    auto* rowButtons = new QHBoxLayout;
    auto* addRowButton = new QPushButton("添加模板");
    auto* removeRowButton = new QPushButton("删除选中");
    auto* browseDirButton = new QPushButton("选择测试目录...");
    for (auto* b : { addRowButton, removeRowButton, browseDirButton })
    {
        b->setObjectName("smallButton");
        b->setCursor(Qt::PointingHandCursor);
        rowButtons->addWidget(b);
    }
    rowButtons->addStretch(1);
    layout->addLayout(rowButtons);

    connect(addRowButton, &QPushButton::clicked, &dialog, [&]() { addRow(TemplateEntry()); });
    connect(removeRowButton, &QPushButton::clicked, &dialog, [&]() {
        const int row = table->currentRow();
        if (row >= 0) table->removeRow(row);
    });
    connect(browseDirButton, &QPushButton::clicked, &dialog, [&]() {
        const int row = table->currentRow();
        if (row < 0) return;
        const QString dir = QFileDialog::getExistingDirectory(&dialog, "选择测试目录", table->item(row, 1) ? table->item(row, 1)->text() : QString());
        if (!dir.isEmpty()) table->setItem(row, 1, new QTableWidgetItem(QDir::toNativeSeparators(dir)));
    });

    auto* okButtons = new QHBoxLayout;
    okButtons->addStretch(1);
    auto* okButton = new QPushButton("确定");
    auto* cancelButton = new QPushButton("取消");
    okButton->setObjectName("primaryButton");
    cancelButton->setObjectName("smallButton");
    okButtons->addWidget(okButton);
    okButtons->addWidget(cancelButton);
    layout->addLayout(okButtons);
    connect(okButton, &QPushButton::clicked, &dialog, &QDialog::accept);
    connect(cancelButton, &QPushButton::clicked, &dialog, &QDialog::reject);

    if (dialog.exec() != QDialog::Accepted)
    {
        return false;
    }

    config.name = nameEdit->text().trimmed();
    if (config.name.isEmpty()) config.name = "未命名配置";
    config.entries.clear();
    for (int row = 0; row < table->rowCount(); ++row)
    {
        TemplateEntry entry;
        auto* combo = qobject_cast<QComboBox*>(table->cellWidget(row, 0));
        entry.modelIndex = combo ? combo->currentIndex() : 0;
        // 模板文件统一在“模板配置”里按模板设置
        entry.shmPath = QString();
        entry.testDir = table->item(row, 1) ? table->item(row, 1)->text().trimmed() : QString();
        entry.keyword = table->item(row, 2) && !table->item(row, 2)->text().trimmed().isEmpty() ? table->item(row, 2)->text().trimmed() : "全部";
        config.entries << entry;
    }
    return true;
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
