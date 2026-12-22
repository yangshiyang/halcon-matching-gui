#pragma once

#include <QtCore/QString>
#include <QtCore/QStringList>
#include <QtCore/QVector>

#include <functional>

// 整理选项。
struct OrganizeOptions
{
    QString groupMode = "type"; // type | type_date | type_machine
    bool withProduct = false;
    bool renameInner = false;
};

// 整理计划中的一项。
struct OrganizeItem
{
    QString kind;      // SN原图文件夹 / 结果图
    QString machine;   // 机台号（数字，显示时加 #）
    QString category;  // 归入分类（如 焊道漏检）
    QString sn;        // SN 码
    QString src;       // 完整源路径
    QString srcRel;    // 相对源目录的路径
    QString dst;       // 完整目标路径
    QString status;    // 状态说明
    bool renameInner = false;
};

// 执行结果。
struct OrganizeResult
{
    int done = 0;
    int skipped = 0;
    int failed = 0;
    QString logPath;
};

// 过漏检图像整理：扫描、生成计划、执行。
class ImageOrganizer
{
public:
    // 生成整理计划（不移动文件）。
    static QVector<OrganizeItem> buildPlan(const QString& srcRoot, const QString& dstRoot,
                                           const OrganizeOptions& options, QStringList& warnings);
    // 汇总计划内容（多行）。
    static QString summarize(const QVector<OrganizeItem>& items);
    // 执行整理计划；mode 为 copy 或 move。
    static OrganizeResult executePlan(const QVector<OrganizeItem>& items, const QString& dstRoot,
                                      const QString& mode,
                                      const std::function<void(int, int, const OrganizeItem&, const QString&)>& progress);
    // 清理 zip 解压的暂存目录。
    static void cleanupStaging();
};
