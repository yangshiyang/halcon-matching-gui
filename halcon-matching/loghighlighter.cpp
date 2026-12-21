#include "pch.h"
#include "loghighlighter.h"

// 构造并定义高亮规则。
LogHighlighter::LogHighlighter(QTextDocument* document)
    : QSyntaxHighlighter(document)
{
    auto addRule = [this](const QString& pattern, const QColor& color, bool bold = false) {
        Rule rule;
        rule.pattern = QRegularExpression(pattern);
        rule.format.setForeground(color);
        if (bold) rule.format.setFontWeight(QFont::Bold);
        rules_.append(rule);
    };

    // 时间戳
    addRule(QStringLiteral("\\[\\d{2}:\\d{2}:\\d{2}\\]"), QColor(120, 120, 128));
    // 来源标签
    addRule(QStringLiteral("\\[测试\\]"), QColor(96, 165, 250));
    addRule(QStringLiteral("\\[创建\\]"), QColor(192, 132, 252));
    // 成功
    addRule(QStringLiteral("\\[OK\\]"), QColor(74, 222, 128), true);
    addRule(QStringLiteral("成功"), QColor(74, 222, 128));
    addRule(QStringLiteral("完成"), QColor(74, 222, 128));
    addRule(QStringLiteral("最高分: [\\d.]+"), QColor(74, 222, 128));
    // 失败 / 错误
    addRule(QStringLiteral("\\[!\\]"), QColor(248, 113, 113), true);
    addRule(QStringLiteral("\\[错误\\]"), QColor(248, 113, 113), true);
    addRule(QStringLiteral("\\[匹配失败\\]"), QColor(248, 113, 113), true);
    addRule(QStringLiteral("失败"), QColor(248, 113, 113));
    addRule(QStringLiteral("异常"), QColor(248, 113, 113));
    addRule(QStringLiteral("错误 #\\d+"), QColor(248, 113, 113));
    // 耗时
    addRule(QStringLiteral("[\\d.]+ ms"), QColor(251, 191, 36));
    // 执行中的步骤
    addRule(QStringLiteral("\\[>\\]"), QColor(96, 165, 250), true);
}

// 对一行文本应用高亮规则。
void LogHighlighter::highlightBlock(const QString& text)
{
    for (const Rule& rule : rules_)
    {
        auto it = rule.pattern.globalMatch(text);
        while (it.hasNext())
        {
            const QRegularExpressionMatch match = it.next();
            setFormat(match.capturedStart(), match.capturedLength(), rule.format);
        }
    }
}
