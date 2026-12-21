#pragma once

#include <QtGui>

// 运行日志语法高亮：时间戳、来源标签、成功/失败、耗时与分数。
class LogHighlighter : public QSyntaxHighlighter
{
public:
    explicit LogHighlighter(QTextDocument* document);

protected:
    // 对一行文本应用高亮规则。
    void highlightBlock(const QString& text) override;

private:
    struct Rule
    {
        QRegularExpression pattern;
        QTextCharFormat format;
    };

    QVector<Rule> rules_;
};
