#include "pch.h"
#include "theme.h"

#include <windows.h>
#include <dwmapi.h>

#pragma comment(lib, "dwmapi.lib")

namespace
{
// TOML 字符串转义。
QString escapeToml(const QString& value)
{
    QString out;
    for (const QChar c : value)
    {
        if (c == '\\') out += "\\\\";
        else if (c == '"') out += "\\\"";
        else if (c == '\n') out += "\\n";
        else out += c;
    }
    return out;
}

// 颜色转 #RRGGBB。
QString colorText(const QColor& color)
{
    return color.name(QColor::HexRgb);
}

} // namespace

// 把 TOML 中的颜色写入调色板。
void applyThemeColor(ThemePalette& t, const QString& key, const QString& value)
{
    const QColor color(value);
    if (!color.isValid()) return;
    if (key == "windowBackground") t.windowBackground = color;
    else if (key == "surface") t.surface = color;
    else if (key == "surfaceAlt") t.surfaceAlt = color;
    else if (key == "surfaceElevated") t.surfaceElevated = color;
    else if (key == "navBackground") t.navBackground = color;
    else if (key == "border") t.border = color;
    else if (key == "borderSubtle") t.borderSubtle = color;
    else if (key == "textPrimary") t.textPrimary = color;
    else if (key == "textSecondary") t.textSecondary = color;
    else if (key == "textMuted") t.textMuted = color;
    else if (key == "accent") t.accent = color;
    else if (key == "accentHover") t.accentHover = color;
    else if (key == "accentText") t.accentText = color;
    else if (key == "selectionBackground") t.selectionBackground = color;
    else if (key == "selectionText") t.selectionText = color;
    else if (key == "inputBackground") t.inputBackground = color;
    else if (key == "inputFocused") t.inputFocused = color;
    else if (key == "gridLine") t.gridLine = color;
    else if (key == "gridHeader") t.gridHeader = color;
    else if (key == "altRow") t.altRow = color;
    else if (key == "logBackground") t.logBackground = color;
    else if (key == "errorBackground") t.errorBackground = color;
    else if (key == "danger") t.danger = color;
}

// 让窗口的标题栏跟随深浅主题（Windows 10 20H1+ 用属性 20，旧版本用 19）。
void applyTitleBarTheme(QWidget* widget, bool dark)
{
    if (!widget)
    {
        return;
    }
    const HWND hwnd = reinterpret_cast<HWND>(widget->winId());
    const BOOL value = dark ? TRUE : FALSE;
    if (FAILED(::DwmSetWindowAttribute(hwnd, 20, &value, sizeof(value))))
    {
        ::DwmSetWindowAttribute(hwnd, 19, &value, sizeof(value));
    }
}

// 内置深色主题。
ThemePalette darkTheme()
{
    ThemePalette t;
    t.id = "dark";
    t.displayName = "深色";
    t.dark = true;
    t.windowBackground = QColor(30, 30, 30);
    t.surface = QColor(37, 37, 38);
    t.surfaceAlt = QColor(45, 45, 48);
    t.surfaceElevated = QColor(42, 42, 44);
    t.navBackground = QColor(24, 24, 24);
    t.border = QColor(63, 63, 70);
    t.borderSubtle = QColor(51, 51, 55);
    t.textPrimary = QColor(255, 255, 255);
    t.textSecondary = QColor(255, 255, 255);
    t.textMuted = QColor(255, 255, 255);
    t.accent = QColor(77, 139, 245);
    t.accentHover = QColor(106, 160, 255);
    t.accentText = QColor(Qt::white);
    t.selectionBackground = QColor(47, 59, 77);
    t.selectionText = QColor(147, 197, 253);
    t.inputBackground = QColor(45, 45, 48);
    t.inputFocused = QColor(51, 51, 56);
    t.gridLine = QColor(56, 56, 59);
    t.gridHeader = QColor(42, 42, 44);
    t.altRow = QColor(35, 35, 36);
    t.logBackground = QColor(30, 30, 30);
    t.errorBackground = QColor(59, 31, 34);
    t.danger = QColor(248, 113, 113);
    return t;
}

// 内置浅色主题。
ThemePalette lightTheme()
{
    ThemePalette t;
    t.id = "light";
    t.displayName = "浅色";
    t.dark = false;
    t.windowBackground = QColor(244, 248, 254);
    t.surface = QColor(Qt::white);
    t.surfaceAlt = QColor(243, 247, 253);
    t.surfaceElevated = QColor(247, 250, 255);
    t.navBackground = QColor(15, 31, 53);
    t.border = QColor(227, 236, 248);
    t.borderSubtle = QColor(232, 240, 250);
    t.textPrimary = QColor(0, 0, 0);
    t.textSecondary = QColor(0, 0, 0);
    t.textMuted = QColor(0, 0, 0);
    t.accent = QColor(47, 128, 237);
    t.accentHover = QColor(234, 244, 255);
    t.accentText = QColor(Qt::white);
    t.selectionBackground = QColor(234, 244, 255);
    t.selectionText = QColor(30, 64, 175);
    t.inputBackground = QColor(243, 247, 253);
    t.inputFocused = QColor(Qt::white);
    t.gridLine = QColor(232, 240, 250);
    t.gridHeader = QColor(247, 250, 255);
    t.altRow = QColor(249, 251, 255);
    t.logBackground = QColor(247, 250, 255);
    t.errorBackground = QColor(254, 226, 226);
    t.danger = QColor(220, 38, 38);
    return t;
}
