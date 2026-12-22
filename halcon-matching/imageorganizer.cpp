#include "pch.h"
#include "imageorganizer.h"

#include <QProcess>
#include <QRegularExpression>

namespace
{
// 机台数据文件夹的解析结果。
struct DataInfo
{
    bool valid = false;
    QString machine;  // 机台号
    QString project;  // 项目名称
    QString station;  // 工位
    QString kind;     // 漏检/过检/点检缺陷
    QString category; // 工位+类型
    QString code;     // 产品型号
    QString date;     // 日期
    QString shift;    // 班次
};

const QSet<QString> kSkipFiles = { "thumbs.db", "desktop.ini", ".ds_store" };
const QSet<QString> kPhotoDirs = { "photo", "photos" };
const QSet<QString> kImageExts = { ".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff", ".webp" };

// 判断是否为要跳过的杂项文件。
bool isSkipFile(const QString& name)
{
    return kSkipFiles.contains(name.toLower());
}

// 解析机台数据文件夹名，如 65#铆压顶盖-焊道漏检图-29265-1218夜班、极简-焊道漏检-1218。
DataInfo parseDataFolder(const QString& name)
{
    DataInfo info;
    QString text = name.trimmed();

    // 机台号可能在名称开头（如 65#），也可能完全没有
    static const QRegularExpression machineRe(QStringLiteral("^(\\d+)#"));
    const QRegularExpressionMatch machineMatch = machineRe.match(text);
    if (machineMatch.hasMatch())
    {
        info.machine = machineMatch.captured(1);
        text = text.mid(machineMatch.capturedLength());
    }

    // 必须带过检/漏检/点检缺陷关键字，否则不是过漏检数据
    QString kind;
    int kindPos = -1;
    for (const QString& suffix : { QString("点检缺陷"), QString("漏检"), QString("过检") })
    {
        const int pos = text.indexOf(suffix);
        if (pos >= 0 && (kindPos < 0 || pos < kindPos))
        {
            kindPos = pos;
            kind = suffix;
        }
    }
    if (kind.isEmpty())
    {
        return info;
    }

    info.valid = true;
    info.kind = kind;

    // 关键字前面的部分：项目名 + 工位，如 极简-焊道
    const QString head = text.left(kindPos);
    const QStringList parts = head.split(QRegularExpression(QStringLiteral("[-_]")), Qt::SkipEmptyParts);
    info.project = parts.value(0);
    QString station = parts.value(parts.size() - 1);
    if (station.endsWith("图"))
    {
        station.chop(1);
    }
    info.station = station;
    info.category = station.isEmpty() ? kind : station + kind;

    // 关键字后面的日期与班次，如 -29265-1218夜班
    const QString tail = text.mid(kindPos + kind.size());
    static const QRegularExpression dateRe(QStringLiteral("(\\d{4})(白班|夜班)?$"));
    const QRegularExpressionMatch dateMatch = dateRe.match(tail);
    if (dateMatch.hasMatch())
    {
        info.date = dateMatch.captured(1);
        info.shift = dateMatch.captured(2);
    }
    return info;
}

// 在一个根目录下查找所有机台数据文件夹（遇到机台文件夹后不再深入）。
QStringList findDataFolders(const QString& root)
{
    QStringList found;
    if (parseDataFolder(QFileInfo(root).fileName()).valid)
    {
        found << root;
        return found;
    }

    QDirIterator it(root, QDir::Dirs | QDir::NoDotAndDotDot, QDirIterator::Subdirectories);
    while (it.hasNext())
    {
        const QString dir = it.next();
        if (parseDataFolder(QFileInfo(dir).fileName()).valid)
        {
            found << dir;
        }
    }
    found.sort();
    return found;
}

// 从目录内名称里找机台号（如 焊道61#1218白班），只找到一个时才算数。
QString machineFromTree(const QString& folder, QStringList& warnings)
{
    QSet<QString> machines;
    static const QRegularExpression re(QStringLiteral("(\\d+)#"));
    QDirIterator it(folder, QDir::Dirs | QDir::Files | QDir::NoDotAndDotDot, QDirIterator::Subdirectories);
    while (it.hasNext())
    {
        const QString entry = it.next();
        const QRegularExpressionMatch m = re.match(QFileInfo(entry).fileName());
        if (m.hasMatch())
        {
            machines.insert(m.captured(1));
        }
    }
    if (machines.size() == 1)
    {
        return *machines.constBegin();
    }
    if (machines.size() > 1)
    {
        QStringList names = machines.values();
        names.sort();
        warnings << QString("同一批数据里有多个机台号（%1），未加机台号后缀: %2")
                        .arg(names.join("/"), QDir::toNativeSeparators(folder));
    }
    return QString();
}

// 在名称中 SN 码后加 -机台号；已加过的不重复加。
QString addMachineAfterSn(const QString& name, const QString& sn, const QString& machine)
{
    if (sn.isEmpty() || machine.isEmpty())
    {
        return name;
    }
    const QString tagged = sn + "-" + machine;
    if (name.contains(tagged))
    {
        return name;
    }
    if (name.contains(sn))
    {
        QString result = name;
        result.replace(result.indexOf(sn), sn.size(), tagged);
        return result;
    }
    return name;
}

// SN 文件夹内部（photo 原图）默认不改名。
QString renamedInnerComponent(const QString& name, const QString& sn, const QString& machine,
                              bool renameInner, bool isFile)
{
    if (!renameInner)
    {
        return name;
    }
    QString renamed = addMachineAfterSn(name, sn, machine);
    if (renamed == name && isFile)
    {
        if (!name.startsWith(sn + "-" + machine))
        {
            renamed = sn + "-" + machine + "_" + name;
        }
    }
    return renamed;
}

// 计算目录树签名：相对路径 -> 大小。
QMap<QString, qint64> treeSignature(const QString& srcDir, const QString& sn, const QString& machine, bool renameInner)
{
    QMap<QString, qint64> signature;
    QDirIterator it(srcDir, QDir::Files | QDir::NoDotAndDotDot, QDirIterator::Subdirectories);
    while (it.hasNext())
    {
        const QString file = it.next();
        if (isSkipFile(QFileInfo(file).fileName()))
        {
            continue;
        }
        QString rel = QDir(srcDir).relativeFilePath(file);
        if (!sn.isEmpty())
        {
            QStringList parts = rel.split('/');
            for (int i = 0; i < parts.size(); ++i)
            {
                parts[i] = renamedInnerComponent(parts[i], sn, machine, renameInner, i == parts.size() - 1);
            }
            rel = parts.join('/');
        }
        signature[rel] = QFileInfo(file).size();
    }
    return signature;
}

// 目标重名时自动加 _2、_3。
QString uniqueDst(const QString& dst, const QSet<QString>& planned)
{
    if (!planned.contains(dst) && !QFileInfo::exists(dst))
    {
        return dst;
    }
    const QFileInfo info(dst);
    const QString parent = info.absolutePath();
    QString stem = info.completeBaseName();
    QString ext = info.suffix().isEmpty() ? QString() : "." + info.suffix();
    if (!info.suffix().isEmpty() && !kImageExts.contains(ext.toLower()) && !info.fileName().contains('.'))
    {
        stem = info.fileName();
        ext.clear();
    }
    for (int i = 2;; ++i)
    {
        const QString candidate = QDir(parent).filePath(QString("%1_%2%3").arg(stem).arg(i).arg(ext));
        if (!planned.contains(candidate) && !QFileInfo::exists(candidate))
        {
            return candidate;
        }
    }
}

// 计算分类目录。
QString categoryDir(const QString& dstRoot, const DataInfo& info, const QString& groupMode, bool withProduct)
{
    QString category = info.category;
    if (withProduct)
    {
        category = info.project + "-" + category;
    }
    if (groupMode == "type_date")
    {
        return QDir(dstRoot).filePath(category + "/" + info.date + info.shift);
    }
    if (groupMode == "type_machine")
    {
        return QDir(dstRoot).filePath(category + "/" + info.machine + "#");
    }
    return QDir(dstRoot).filePath(category);
}

// 判断路径是否在目录内。
bool isWithin(const QString& path, const QString& parent)
{
    const QString p = QDir::cleanPath(QFileInfo(path).absoluteFilePath());
    const QString q = QDir::cleanPath(QFileInfo(parent).absoluteFilePath());
    return p == q || p.startsWith(q + "/", Qt::CaseInsensitive);
}

// 判断是否像 SN 码（字母数字和连字符，含数字，至少 10 位）。
bool isSnLike(const QString& name)
{
    static const QRegularExpression re(QStringLiteral("^[A-Za-z0-9]{2,}(?:-[A-Za-z0-9]+)+$"));
    if (!re.match(name).hasMatch() || name.size() < 10)
    {
        return false;
    }
    for (const QChar c : name)
    {
        if (c.isDigit())
        {
            return true;
        }
    }
    return false;
}

// 在机台数据文件夹里递归查找 SN 原图文件夹（以 photo 目录为标志）。
QMap<QString, QString> discoverSnUnits(const QString& folder, QStringList& warnings)
{
    QMap<QString, QString> units;
    QDirIterator it(folder, QDir::Dirs | QDir::NoDotAndDotDot, QDirIterator::Subdirectories);
    while (it.hasNext())
    {
        const QString dir = it.next();
        const QString name = QFileInfo(dir).fileName();
        if (kPhotoDirs.contains(name.toLower()))
        {
            const QString parent = QFileInfo(dir).absolutePath();
            if (QDir::cleanPath(parent) == QDir::cleanPath(folder))
            {
                warnings << QString("photo 直接在机台文件夹下、无 SN 上一级，已跳过: %1").arg(dir);
            }
            else
            {
                units.insert(parent, QFileInfo(parent).fileName());
            }
        }
        else if (isSnLike(name))
        {
            units.insert(dir, name);
        }
    }

    // 嵌套时只保留最深层
    QMap<QString, QString> kept;
    QStringList paths = units.keys();
    std::sort(paths.begin(), paths.end(), [](const QString& a, const QString& b) {
        return a.count('/') > b.count('/');
    });
    for (const QString& path : paths)
    {
        bool nested = false;
        for (auto k = kept.constBegin(); k != kept.constEnd(); ++k)
        {
            if (k.key() != path && isWithin(k.key(), path))
            {
                nested = true;
                break;
            }
        }
        if (!nested)
        {
            kept.insert(path, units.value(path));
        }
    }
    return kept;
}

// 暂存目录根路径。
QString stagingRoot()
{
    return QDir::tempPath() + "/halcon_organizer_staging";
}

// 解压 zip 到暂存目录，返回解压目录（失败返回空）。
QString extractZip(const QString& zipPath, QStringList& warnings)
{
    const QString stem = QFileInfo(zipPath).completeBaseName();
    const QString staging = stagingRoot() + "/" + stem;
    QDir(staging).removeRecursively();
    QDir().mkpath(staging);

    QProcess process;
    process.setProgram("tar");
    process.setArguments({ "-xf", QDir::toNativeSeparators(zipPath), "-C", QDir::toNativeSeparators(staging) });
    process.start();
    if (!process.waitForFinished(600000) || process.exitCode() != 0)
    {
        warnings << QString("解压失败 %1: %2").arg(QFileInfo(zipPath).fileName(),
                                                    QString::fromLocal8Bit(process.readAllStandardError()).trimmed());
        return QString();
    }
    return staging;
}

// 复制文件（目标已存在相同大小时跳过）。
bool copyFileSafe(const QString& src, const QString& dst, QString& error)
{
    if (QFileInfo::exists(dst))
    {
        if (QFileInfo(dst).size() == QFileInfo(src).size())
        {
            return true;
        }
        QFile::remove(dst);
    }
    QDir().mkpath(QFileInfo(dst).absolutePath());
    if (!QFile::copy(src, dst))
    {
        error = "复制失败: " + dst;
        return false;
    }
    return true;
}

// 复制整个目录树（可改名内部组件）。
bool copyTree(const QString& srcDir, const QString& dstDir, const QString& sn, const QString& machine,
              bool renameInner, QString& error)
{
    QDirIterator it(srcDir, QDir::Files | QDir::NoDotAndDotDot, QDirIterator::Subdirectories);
    while (it.hasNext())
    {
        const QString file = it.next();
        if (isSkipFile(QFileInfo(file).fileName()))
        {
            continue;
        }
        QStringList parts = QDir(srcDir).relativeFilePath(file).split('/');
        for (int i = 0; i < parts.size(); ++i)
        {
            parts[i] = renamedInnerComponent(parts[i], sn, machine, renameInner, i == parts.size() - 1);
        }
        const QString target = QDir(dstDir).filePath(parts.join('/'));
        if (!copyFileSafe(file, target, error))
        {
            return false;
        }
    }
    return true;
}
} // namespace

// 生成整理计划。
QVector<OrganizeItem> ImageOrganizer::buildPlan(const QString& srcRoot, const QString& dstRoot,
                                                const OrganizeOptions& options, QStringList& warnings)
{
    QVector<OrganizeItem> items;
    const QString srcAbs = QDir(srcRoot).absolutePath();
    const QString dstAbs = QDir(dstRoot).absolutePath();
    QSet<QString> planned;

    struct PlannedSn
    {
        QString baseDst;
        QMap<QString, qint64> sig;
        QString finalDst;
    };
    struct PlannedFile
    {
        QString baseDst;
        qint64 size;
        QString finalDst;
    };
    QVector<PlannedSn> plannedSn;
    QVector<PlannedFile> plannedFiles;

    struct FolderRoot
    {
        QString zipPath;
        QString root;
        QString folder;
    };
    QVector<FolderRoot> folderRoots;

    // 已在磁盘上的机台文件夹
    for (const QString& folder : findDataFolders(srcAbs))
    {
        folderRoots << FolderRoot{ QString(), srcAbs, folder };
    }

    // 源目录里的 zip 包（只认文件名符合过漏检格式的）
    QStringList zips;
    QDirIterator zipIt(srcAbs, { "*.zip" }, QDir::Files, QDirIterator::Subdirectories);
    while (zipIt.hasNext())
    {
        zips << zipIt.next();
    }
    zips.sort();
    for (const QString& zip : zips)
    {
        const QString sibling = QFileInfo(zip).absolutePath() + "/" + QFileInfo(zip).completeBaseName();
        if (QFileInfo(sibling).isDir())
        {
            warnings << QString("跳过压缩包（同名文件夹已解压）: %1").arg(QFileInfo(zip).fileName());
            continue;
        }
        if (!parseDataFolder(QFileInfo(zip).completeBaseName()).valid)
        {
            warnings << QString("跳过（不是过漏检包）: %1").arg(QFileInfo(zip).fileName());
            continue;
        }
        const QString staging = extractZip(zip, warnings);
        if (staging.isEmpty())
        {
            continue;
        }

        // 包里没套机台文件夹时按 zip 名补一层
        QStringList found = findDataFolders(staging);
        if (found.isEmpty())
        {
            const QString wrapper = staging + "/" + QFileInfo(zip).completeBaseName();
            QDir().mkpath(wrapper);
            const QStringList entries = QDir(staging).entryList(QDir::Files | QDir::Dirs | QDir::NoDotAndDotDot);
            for (const QString& entry : entries)
            {
                const QString from = staging + "/" + entry;
                if (QDir::cleanPath(from) == QDir::cleanPath(wrapper))
                {
                    continue;
                }
                QDir().rename(from, wrapper + "/" + entry);
            }
            found = findDataFolders(staging);
        }
        for (const QString& folder : found)
        {
            folderRoots << FolderRoot{ zip, staging, folder };
        }
    }

    if (folderRoots.isEmpty())
    {
        warnings << "源目录下没找到形如「61#铆压顶盖_焊道漏检图-29265-1218」的文件夹或同名 zip 包。";
        return items;
    }

    auto relativeSource = [&](const FolderRoot& fr, const QString& path) {
        return fr.zipPath.isEmpty()
            ? QDir(srcAbs).relativeFilePath(path)
            : QFileInfo(fr.zipPath).fileName() + "/" + QDir(fr.root).relativeFilePath(path);
    };

    for (const FolderRoot& fr : folderRoots)
    {
        const DataInfo info = parseDataFolder(QFileInfo(fr.folder).fileName());
        const QString machine = info.machine.isEmpty() ? machineFromTree(fr.folder, warnings) : info.machine;
        const QString catDir = categoryDir(dstAbs, info, options.groupMode, options.withProduct);

        const QMap<QString, QString> units = discoverSnUnits(fr.folder, warnings);
        const QStringList unitPaths = units.keys();
        QStringList snNames = units.values();
        snNames.removeDuplicates();
        std::sort(snNames.begin(), snNames.end(), [](const QString& a, const QString& b) { return a.size() > b.size(); });

        // 1) SN 原图文件夹
        for (const QString& src : unitPaths)
        {
            const QString sn = units.value(src);
            const QString baseDst = catDir + "/" + addMachineAfterSn(sn, sn, machine);
            const QMap<QString, qint64> sig = treeSignature(src, sn, machine, options.renameInner);

            QString dst = baseDst;
            QString status = "待处理";
            QString duplicate;
            for (const PlannedSn& p : plannedSn)
            {
                if (p.baseDst == baseDst && p.sig == sig)
                {
                    duplicate = p.finalDst;
                    break;
                }
            }
            if (!duplicate.isEmpty())
            {
                dst = duplicate;
                status = "已存在相同内容，跳过（与前面一项重复）";
            }
            else if (QFileInfo(dst).isDir() && sig == treeSignature(dst, QString(), QString(), false))
            {
                status = "已存在相同内容，跳过";
            }
            else
            {
                const QString newDst = uniqueDst(dst, planned);
                if (newDst != dst)
                {
                    status = "目标重名，自动改名";
                    dst = newDst;
                }
            }
            planned.insert(dst);
            plannedSn.append(PlannedSn{ baseDst, sig, dst });

            OrganizeItem item;
            item.kind = "SN原图文件夹";
            item.machine = machine;
            item.category = info.category;
            item.sn = sn;
            item.src = src;
            item.srcRel = relativeSource(fr, src);
            item.dst = dst;
            item.status = status;
            item.renameInner = options.renameInner;
            items << item;
        }

        // 2) 结果图：SN 文件夹之外的所有文件
        QStringList resultFiles;
        QDirIterator fileIt(fr.folder, QDir::Files | QDir::NoDotAndDotDot, QDirIterator::Subdirectories);
        while (fileIt.hasNext())
        {
            const QString file = fileIt.next();
            if (isSkipFile(QFileInfo(file).fileName()))
            {
                continue;
            }
            bool insideUnit = false;
            for (const QString& unit : unitPaths)
            {
                if (isWithin(file, unit))
                {
                    insideUnit = true;
                    break;
                }
            }
            if (!insideUnit)
            {
                resultFiles << file;
            }
        }
        std::sort(resultFiles.begin(), resultFiles.end());

        for (const QString& src : resultFiles)
        {
            const QString fn = QFileInfo(src).fileName();
            QString sn;
            for (const QString& candidate : snNames)
            {
                if (fn.startsWith(candidate))
                {
                    sn = candidate;
                    break;
                }
            }
            if (sn.isEmpty())
            {
                sn = fn.section('_', 0, 0).section('.', 0, 0);
            }

            QString newName = addMachineAfterSn(fn, sn, machine);
            if (newName == fn)
            {
                const QString stem = QFileInfo(fn).completeBaseName();
                const QString ext = QFileInfo(fn).suffix().isEmpty() ? QString() : "." + QFileInfo(fn).suffix();
                if (!stem.endsWith("-" + machine))
                {
                    newName = stem + "-" + machine + ext;
                }
            }

            const QString baseDst = catDir + "/" + newName;
            const qint64 size = QFileInfo(src).size();
            QString dst = baseDst;
            QString status = "待处理";
            QString duplicate;
            for (const PlannedFile& p : plannedFiles)
            {
                if (p.baseDst == baseDst && p.size == size)
                {
                    duplicate = p.finalDst;
                    break;
                }
            }
            if (!duplicate.isEmpty())
            {
                dst = duplicate;
                status = "已存在相同内容，跳过（与前面一项重复）";
            }
            else if (QFileInfo::exists(dst) && QFileInfo(dst).size() == size)
            {
                status = "已存在相同内容，跳过";
            }
            else
            {
                const QString newDst = uniqueDst(dst, planned);
                if (newDst != dst)
                {
                    status = "目标重名，自动改名";
                    dst = newDst;
                }
            }
            planned.insert(dst);
            plannedFiles.append(PlannedFile{ baseDst, size, dst });

            OrganizeItem item;
            item.kind = "结果图";
            item.machine = machine;
            item.category = info.category;
            item.sn = sn;
            item.src = src;
            item.srcRel = relativeSource(fr, src);
            item.dst = dst;
            item.status = status;
            items << item;
        }
    }

    return items;
}

// 汇总计划内容。
QString ImageOrganizer::summarize(const QVector<OrganizeItem>& items)
{
    int snCount = 0;
    int fileCount = 0;
    int skipCount = 0;
    QMap<QString, int> categories;
    for (const OrganizeItem& item : items)
    {
        if (item.kind == "SN原图文件夹") snCount++;
        else fileCount++;
        if (item.status.contains("跳过")) skipCount++;
        categories[item.category]++;
    }

    QStringList lines;
    for (auto it = categories.constBegin(); it != categories.constEnd(); ++it)
    {
        lines << QString("%1: %2 项").arg(it.key()).arg(it.value());
    }
    lines << QString("共 %1 项（SN 文件夹 %2，结果图 %3）").arg(items.size()).arg(snCount).arg(fileCount);
    if (skipCount > 0)
    {
        lines << QString("其中 %1 项已存在，将跳过").arg(skipCount);
    }
    return lines.join("\n");
}

// 执行整理计划。
OrganizeResult ImageOrganizer::executePlan(const QVector<OrganizeItem>& items, const QString& dstRoot,
                                           const QString& mode,
                                           const std::function<void(int, int, const OrganizeItem&, const QString&)>& progress)
{
    OrganizeResult result;
    QDir().mkpath(dstRoot);
    result.logPath = QDir(dstRoot).filePath("整理日志_" + QDateTime::currentDateTime().toString("yyyyMMdd_HHmmss") + ".csv");

    QFile log(result.logPath);
    QTextStream out;
    if (log.open(QIODevice::WriteOnly | QIODevice::Text))
    {
        out.setDevice(&log);
        out.setCodec("UTF-8");
        out << "类型,机台,分类,源路径,目标路径,结果\n";
    }

    auto csv = [](const QString& value) {
        QString v = value;
        v.replace('"', "\"\"");
        return "\"" + v + "\"";
    };

    const bool moveMode = mode == "move";
    for (int i = 0; i < items.size(); ++i)
    {
        const OrganizeItem& item = items[i];
        QString outcome;
        if (item.status.contains("跳过"))
        {
            result.skipped++;
            outcome = "跳过";
        }
        else
        {
            QString error;
            bool ok = false;
            if (item.kind == "SN原图文件夹")
            {
                ok = copyTree(item.src, item.dst, item.sn, item.machine, item.renameInner, error);
            }
            else
            {
                ok = copyFileSafe(item.src, item.dst, error);
            }

            if (ok)
            {
                result.done++;
                outcome = "成功";
                if (moveMode)
                {
                    // 复制成功后再删源
                    if (item.kind == "SN原图文件夹") QDir(item.src).removeRecursively();
                    else QFile::remove(item.src);
                    outcome = "已移动";
                }
            }
            else
            {
                result.failed++;
                outcome = error.isEmpty() ? "失败" : error;
            }
        }

        if (log.isOpen())
        {
            out << csv(item.kind) << "," << csv(item.machine) << "," << csv(item.category) << ","
                << csv(item.src) << "," << csv(item.dst) << "," << csv(outcome) << "\n";
        }
        if (progress)
        {
            progress(i + 1, items.size(), item, outcome);
        }
    }

    log.close();
    return result;
}

// 清理暂存目录。
void ImageOrganizer::cleanupStaging()
{
    QDir(stagingRoot()).removeRecursively();
}
