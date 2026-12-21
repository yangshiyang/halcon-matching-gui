#pragma once

#include <QString>
#include <QVector>

// 一个模板项：基于某个型号，可覆盖模板文件、测试目录和测试文件名。
struct TemplateEntry
{
    int modelIndex = 0;
    QString shmPath;
    QString testDir;
    QString keyword = "全部";
};

// 一个模板配置：名称 + 多个模板项（对现有型号的堆叠）。
struct TemplateConfig
{
    QString name;
    QVector<TemplateEntry> entries;
};
