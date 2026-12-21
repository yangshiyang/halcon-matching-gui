#pragma once

#include <QColor>
#include <QString>
#include <QVector>

class QWidget;

// 一套界面的全部配色，对应原 WinForms 项目的 ThemePalette。
struct ThemePalette
{
    QString id;          // 主题标识（主题文件名，不含扩展名）
    QString displayName; // 显示名称
    bool dark = true;
    QColor windowBackground;
    QColor surface;
    QColor surfaceAlt;
    QColor surfaceElevated;
    QColor navBackground;
    QColor border;
    QColor borderSubtle;
    QColor textPrimary;
    QColor textSecondary;
    QColor textMuted;
    QColor accent;
    QColor accentHover;
    QColor accentText;
    QColor selectionBackground;
    QColor selectionText;
    QColor inputBackground;
    QColor inputFocused;
    QColor gridLine;
    QColor gridHeader;
    QColor altRow;
    QColor logBackground;
    QColor errorBackground;
    QColor danger;
};

// 把 TOML 中的颜色写入调色板（未知键忽略）。
void applyThemeColor(ThemePalette& theme, const QString& key, const QString& value);

// 让窗口的标题栏跟随深浅主题（Windows）。
void applyTitleBarTheme(QWidget* widget, bool dark);

// 内置深色主题。
ThemePalette darkTheme();
// 内置浅色主题。
ThemePalette lightTheme();
