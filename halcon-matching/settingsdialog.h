#pragma once

#include <QtWidgets>

#include "templateconfig.h"
#include "theme.h"

// 设置窗口：左侧分类，右侧内容（可随功能增长扩展）。
class SettingsDialog : public QDialog
{
    Q_OBJECT

public:
    SettingsDialog(const QVector<ThemePalette>& themes, const QString& currentThemeId,
                   QVector<TemplateConfig>* templateConfigs, const QStringList& modelNames,
                   const QStringList& modelShmPaths, QWidget* parent = nullptr);

signals:
    // 用户选择了主题（即时预览）。
    void themeSelected(const QString& id);
    // 模板配置有改动（需要保存）。
    void templateConfigsChanged();
    // 某个模板的名称或模板文件被修改。
    void modelConfigChanged(int index, const QString& name, const QString& shmPath);

private:
    // 创建“外观”页。
    QWidget* createAppearancePage();
    // 创建“模板配置”页（5 个模板改名）。
    QWidget* createModelRenamePage();
    // 创建“测试配置”页。
    QWidget* createTemplateConfigPage();
    // 创建“关于”页。
    QWidget* createAboutPage();
    // 创建一行设置项（标题 + 说明 + 右侧控件）。
    QWidget* createSettingRow(const QString& title, const QString& description, QWidget* control);
    // 主题预览图标。
    static QIcon themeIcon(const ThemePalette& theme);
    // 刷新配置列表。
    void refreshConfigList();
    // 新建配置。
    void createConfig();
    // 编辑指定配置。
    void editConfig(int index);
    // 删除指定配置。
    void deleteConfig(int index);
    // 打开配置编辑对话框，返回是否保存。
    bool editConfigDialog(TemplateConfig& config);
    // 编辑某个模板的名称与模板文件。
    void editModelConfig(int index);
    // 当前主题是否为深色。
    bool isDarkTheme() const;

    QVector<ThemePalette> themes_;
    QString currentThemeId_;
    QVector<TemplateConfig>* templateConfigs_;
    QStringList modelNames_;
    QStringList modelShmPaths_;
    QListWidget* categories_;
    QStackedWidget* pages_;
    QComboBox* themeCombo_;
    QListWidget* configList_;
};
