#pragma once

#include <QtWidgets>

#include "theme.h"

// 设置窗口：左侧分类，右侧内容（可随功能增长扩展）。
class SettingsDialog : public QDialog
{
    Q_OBJECT

public:
    SettingsDialog(const QVector<ThemePalette>& themes, const QString& currentThemeId,
                   const QStringList& modelNames,
                   const QStringList& modelShmPaths, const QStringList& modelMatchFileNames,
                   QWidget* parent = nullptr);

signals:
    // 用户选择了主题（即时预览）。
    void themeSelected(const QString& id);
    // 某个模板的目录、匹配文件名或名称被修改。
    void modelConfigChanged(int index, const QString& name, const QString& shmPath, const QString& matchFileName);

private:
    // 创建“外观”页。
    QWidget* createAppearancePage();
    // 创建“模板配置”页（每个模板的模板文件与匹配文件名）。
    QWidget* createModelRenamePage();
    // 创建“关于”页。
    QWidget* createAboutPage();
    // 创建一行设置项（标题 + 说明 + 右侧控件）。
    QWidget* createSettingRow(const QString& title, const QString& description, QWidget* control);
    // 主题预览图标。
    static QIcon themeIcon(const ThemePalette& theme);
    // 编辑某个模板的中文名、模板文件与匹配文件名。
    void editModelConfig(int index);
    // 当前主题是否为深色。
    bool isDarkTheme() const;

    QVector<ThemePalette> themes_;
    QString currentThemeId_;
    QStringList modelNames_;
    QStringList modelShmPaths_;
    QStringList modelMatchFileNames_;
    QListWidget* categories_;
    QStackedWidget* pages_;
    QComboBox* themeCombo_;
};
