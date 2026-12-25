#include "pch.h"
#include "pipeline.h"

#include <cmath>
#include <cstring>
#include <stdexcept>

using namespace HalconCpp;

namespace
{
const double kPi = 3.14159265358979323846;

// 角度转弧度。
double toRad(double deg) { return deg * kPi / 180.0; }
// 弧度转角度。
double toDeg(double rad) { return rad * 180.0 / kPi; }

// 数值格式化（用于签名）。
QString fmt(double value) { return QString::number(value, 'g', 12); }

// 字符串列表转 HTuple。
HTuple buildTuple(const QStringList& values)
{
    HTuple t;
    for (const QString& v : values) t = t.TupleConcat(HTuple(v.toUtf8().constData()));
    return t;
}

// 数值列表转 HTuple。
HTuple buildTuple(const QVector<double>& values)
{
    HTuple t;
    for (double v : values) t = t.TupleConcat(HTuple(v));
    return t;
}

// 区域筛选特征是否启用（下限和上限都为 0 表示该特征不参与筛选）。
bool isSelectFeatureEnabled(double minValue, double maxValue)
{
    return minValue != 0.0 || maxValue != 0.0;
}

// 校验并追加单个区域筛选条件。
void appendSelectCondition(const char* feature, double minValue, double maxValue,
                           HTuple& features, HTuple& mins, HTuple& maxs, QStringList& desc)
{
    if (!isSelectFeatureEnabled(minValue, maxValue)) return;
    if (minValue < 0.0 || maxValue < 0.0 || maxValue < minValue)
    {
        throw std::runtime_error(QString("%1筛选范围无效：下限=%2，上限=%3，必须满足 0 <= 下限 <= 上限。")
            .arg(QString::fromLatin1(feature)).arg(minValue).arg(maxValue).toStdString());
    }
    const QString name = QString::fromLatin1(feature);
    features = features.TupleConcat(HTuple(feature));
    mins = mins.TupleConcat(HTuple(minValue));
    maxs = maxs.TupleConcat(HTuple(maxValue));
    desc << QString("%1=%2..%3").arg(name).arg(minValue).arg(maxValue);
}

// 构建区域筛选参数：宽度与面积；未启用的特征不参与 select_shape。
void buildSelectShapeArgs(double widthMin, double widthMax, double areaMin, double areaMax,
                          HTuple& features, HTuple& mins, HTuple& maxs, QStringList& desc)
{
    features = HTuple();
    mins = HTuple();
    maxs = HTuple();
    desc.clear();
    appendSelectCondition("width", widthMin, widthMax, features, mins, maxs, desc);
    appendSelectCondition("area", areaMin, areaMax, features, mins, maxs, desc);
}

// 解析层数参数 "7,1"，用上层数替换第一项。
HTuple parseNumLevels(const QString& text, int upperLimit)
{
    QStringList parts = text.split(',', Qt::SkipEmptyParts);
    HTuple t;
    t = t.TupleConcat(HTuple(upperLimit));
    for (int i = 1; i < parts.size(); ++i)
    {
        bool ok = false;
        int v = parts[i].trimmed().toInt(&ok);
        if (ok) t = t.TupleConcat(HTuple(v));
    }
    return t;
}

// 统计对象数量。
int countObj(const HObject& obj)
{
    if (!obj.IsInitialized()) return 0;
    HTuple count;
    CountObj(obj, &count);
    return count.Length() > 0 ? count[0].I() : 0;
}

// 区域转掩码图。
QImage regionMaskImage(const HObject& region, const HTuple& width, const HTuple& height)
{
    const int w = width.Length() > 0 ? width[0].I() : 0;
    const int h = height.Length() > 0 ? height[0].I() : 0;
    if (w <= 0 || h <= 0) throw std::runtime_error("图像尺寸无效，无法生成区域掩码图。");
    if (!region.IsInitialized() || countObj(region) == 0)
    {
        QImage black(w, h, QImage::Format_Grayscale8);
        black.fill(0);
        return black;
    }
    HObject bin;
    RegionToBin(region, &bin, 255, 0, width, height);
    return HalconPipeline::hObjectToQImage(bin);
}

// 区域生成二值图（区域为空时返回全黑图）。
HObject binImageFromRegion(const HObject& region, const HObject& referenceImage, const HTuple& width, const HTuple& height)
{
    if (!region.IsInitialized() || countObj(region) == 0)
    {
        HObject bin;
        GenImageProto(referenceImage, &bin, 0);
        return bin;
    }
    HObject bin;
    RegionToBin(region, &bin, 255, 0, width, height);
    return bin;
}

// XLD 轮廓转折线。
QVector<QPolygonF> extractXldPolylines(const HObject& contours)
{
    QVector<QPolygonF> result;
    if (!contours.IsInitialized()) return result;
    HTuple count;
    CountObj(contours, &count);
    for (int i = 1; i <= count[0].I(); ++i)
    {
        HObject single;
        SelectObj(contours, &single, i);
        HTuple rows, cols;
        GetContourXld(single, &rows, &cols);
        if (rows.Length() >= 2)
        {
            QPolygonF poly;
            poly.reserve(rows.Length());
            for (int k = 0; k < rows.Length(); ++k)
            {
                poly << QPointF(cols[k].D(), rows[k].D());
            }
            result << poly;
        }
    }
    return result;
}

// 在图像上绘制轮廓、ROI 与匹配结果。
QImage drawOverlays(QImage base, const QVector<QPolygonF>& contours, bool hasRoi, const QRectF& roi,
                    const QVector<MatchItem>& matches, QColor color, bool dashed = false, double widthFactor = 1.0)
{
    if (base.format() != QImage::Format_RGB888 && base.format() != QImage::Format_ARGB32)
    {
        base = base.convertToFormat(QImage::Format_RGB32);
    }
    QPainter painter(&base);
    painter.setRenderHint(QPainter::Antialiasing, true);
    const double penWidth = qMax(1.0, qMin(base.width(), base.height()) / 900.0);

    if (hasRoi)
    {
        QPen roiPen(QColor(56, 189, 248), penWidth * 1.2);
        roiPen.setStyle(Qt::DashLine);
        painter.setPen(roiPen);
        painter.setBrush(Qt::NoBrush);
        painter.drawRect(roi);
    }

    if (!contours.isEmpty())
    {
        QPen contourPen(color, qMax(0.8, penWidth * widthFactor));
        if (dashed) contourPen.setStyle(Qt::DashLine);
        painter.setPen(contourPen);
        painter.setBrush(Qt::NoBrush);
        for (const QPolygonF& poly : contours)
        {
            if (poly.size() >= 2) painter.drawPolyline(poly);
        }
    }

    if (!matches.isEmpty())
    {
        // 标注按图像尺寸放大，缩略显示时依然可读
        const double crossSize = qMax(12.0, qMin(base.width(), base.height()) / 40.0);
        const int fontSize = qBound(16, static_cast<int>(qMin(base.width(), base.height()) / 40.0), 64);
        QPen crossPen(color, qMax(1.0, penWidth * 1.5));
        painter.setPen(crossPen);
        QFont font("Microsoft YaHei UI", fontSize, QFont::Normal);
        painter.setFont(font);
        for (const MatchItem& m : matches)
        {
            const double cx = m.col;
            const double cy = m.row;
            painter.drawLine(QPointF(cx - crossSize, cy), QPointF(cx + crossSize, cy));
            painter.drawLine(QPointF(cx, cy - crossSize), QPointF(cx, cy + crossSize));

            const QString label = QString("Score: %1 | (%2, %3) | %4°")
                .arg(m.score, 0, 'f', 4).arg(m.row, 0, 'f', 1).arg(m.col, 0, 'f', 1).arg(m.angleDeg, 0, 'f', 2);
            QFontMetricsF metrics(font);
            const QSizeF sz = metrics.size(Qt::TextSingleLine, label);
            double lx = qMin(cx + 14.0, qMax(2.0, base.width() - sz.width() - 20.0));
            double ly = cy + 14.0;
            if (ly + sz.height() + 10.0 > base.height()) ly = qMax(2.0, cy - sz.height() - 20.0);
            painter.fillRect(QRectF(lx, ly, sz.width() + 10.0, sz.height() + 6.0), QColor(0, 0, 0, 190));
            painter.setPen(color);
            painter.drawText(QPointF(lx + 5.0, ly + sz.height()), label);
            painter.setPen(crossPen);
        }
    }
    painter.end();
    return base;
}

// 按预处理方式取灰度/通道。
void preprocessImage(const HObject& image, const QString& mode,
                     HObject& image1, HObject& image2, HObject& image3)
{
    HTuple channels;
    CountChannels(image, &channels);
    const int cc = channels.Length() > 0 ? channels[0].I() : 0;

    if (cc >= 3 && mode == "gray")
    {
        Rgb1ToGray(image, &image1);
    }
    else if (cc >= 3)
    {
        Decompose3(image, &image1, &image2, &image3);
    }
    else
    {
        CopyObj(image, &image1, 1, 1);
    }
}

// 测试步骤类型。
enum TestStepKind
{
    TReadPreprocess, TScaleImage, TThreshold, TSelectShape, TRoiSelect,
    TCloseRegion, TOpenRegion, TFillUp, TRegionToBin, TReadModel, TFindModel, TAffine, TSummary
};

// 创建步骤类型。
enum CreateStepKind
{
    CReadPreprocess, CThreshold, CSelectShape, CRoiSelect, CCloseRegion,
    COpenRegion, CFillUp, CRegionToBin, CReduceDomain, CCreateModel
};

struct StepDef
{
    int kind;
    QString name;
};

// 测试步骤计划。
QVector<StepDef> testPlan(const ModelProfile& mp)
{
    QVector<StepDef> plan;
    if (mp.directMatchOriginal)
    {
        plan.append({ TReadPreprocess, QString("读取测试图 (read_image，直接匹配原图)") });
        if (mp.scaleImageMult > 0)
        {
            plan.append({ TScaleImage, QString("缩放图像 (scale_image)") });
        }
        plan.append({ TReadModel, QString("读取形状模板并提取轮廓 (read_shape_model + get_shape_model_contours)") });
        plan.append({ TFindModel, QString("形状匹配定位 (find_scaled_shape_model)") });
        plan.append({ TAffine, QString("仿射变换匹配轮廓 (hom_mat2d_* + affine_trans_contour_xld)") });
        plan.append({ TSummary, QString("汇总显示与结果输出") });
        return plan;
    }

    plan.append({ TReadPreprocess, QString("读取测试图并预处理 (read_image + %1)").arg(mp.preprocess == "gray" ? "rgb1_to_gray" : "decompose3") });
    plan.append({ TThreshold, QString("阈值分割 (threshold)") });
    plan.append({ TSelectShape, QString("区域筛选 (connection + select_shape)") });
    plan.append({ TRoiSelect, QString("框选区域筛选 (gen_rectangle1 + intersection)") });
    plan.append({ TCloseRegion, mp.closeMode == "circle" ? QString("闭运算 (closing_circle)") : QString("闭运算 (closing_rectangle1)") });
    if (mp.hasOpening)
    {
        plan.append({ TOpenRegion, mp.openMode == "circle" ? QString("开运算 (opening_circle)") : QString("开运算 (opening_rectangle1)") });
    }
    if (mp.fillUpTest)
    {
        plan.append({ TFillUp, QString("区域填充 (fill_up)") });
    }
    plan.append({ TRegionToBin, QString("生成二值图 (region_to_bin)") });
    plan.append({ TReadModel, QString("读取形状模板并提取轮廓 (read_shape_model + get_shape_model_contours)") });
    plan.append({ TFindModel, QString("形状匹配定位 (find_scaled_shape_model)") });
    plan.append({ TAffine, QString("仿射变换匹配轮廓 (hom_mat2d_* + affine_trans_contour_xld)") });
    plan.append({ TSummary, QString("汇总显示与结果输出") });
    return plan;
}

// 创建步骤计划。
QVector<StepDef> createPlan(const ModelProfile& mp)
{
    QVector<StepDef> plan;
    plan.append({ CReadPreprocess, QString("读取建模图像并预处理 (read_image + %1)").arg(mp.preprocess == "gray" ? "rgb1_to_gray" : "decompose3") });
    plan.append({ CThreshold, QString("阈值分割 (threshold)") });
    plan.append({ CSelectShape, QString("区域筛选 (connection + select_shape)") });
    plan.append({ CRoiSelect, QString("框选区域筛选 (gen_rectangle1 + intersection)") });
    plan.append({ CCloseRegion, mp.closeMode == "circle" ? QString("闭运算 (closing_circle)") : QString("闭运算 (closing_rectangle1)") });
    if (mp.hasOpening)
    {
        plan.append({ COpenRegion, mp.openMode == "circle" ? QString("开运算 (opening_circle)") : QString("开运算 (opening_rectangle1)") });
    }
    if (mp.fillUpCreate)
    {
        plan.append({ CFillUp, QString("区域填充 (fill_up)") });
    }
    plan.append({ CRegionToBin, QString("生成二值图 (region_to_bin)") });
    plan.append({ CReduceDomain, QString("裁剪模板域 (gen_rectangle1 + reduce_domain)") });
    plan.append({ CCreateModel, QString("创建可缩放形状模板并保存 (create_scaled_shape_model + write_shape_model)") });
    return plan;
}
} // namespace

// ------------------- 参数签名 -------------------

// 测试参数签名。
QString TestParams::signature() const
{
    return QStringList({ "T", imagePath, modelPath, profileId,
        fmt(threshMin), fmt(threshMax), fmt(openRadius), fmt(closeRadius),
        fmt(selectWidthMin), fmt(selectWidthMax), fmt(selectAreaMin), fmt(selectAreaMax),
        fmt(scaleImageMult), fmt(scaleImageAdd),
        fmt(row1), fmt(col1), fmt(row2), fmt(col2),
        fmt(angleStartDeg), fmt(angleExtentDeg), fmt(scaleMin), fmt(scaleMax),
        fmt(minScore), QString::number(numMatches), fmt(maxOverlap),
        QString::number(numLevelsUpper), fmt(greediness) }).join("|");
}

// 不含 ROI 的测试参数签名。
QString TestParams::signatureWithoutRoi() const
{
    return QStringList({ "TB", imagePath, modelPath, profileId,
        fmt(threshMin), fmt(threshMax), fmt(openRadius), fmt(closeRadius),
        fmt(selectWidthMin), fmt(selectWidthMax), fmt(selectAreaMin), fmt(selectAreaMax),
        fmt(scaleImageMult), fmt(scaleImageAdd),
        fmt(angleStartDeg), fmt(angleExtentDeg), fmt(scaleMin), fmt(scaleMax),
        fmt(minScore), QString::number(numMatches), fmt(maxOverlap),
        QString::number(numLevelsUpper), fmt(greediness) }).join("|");
}

// 创建参数签名。
QString CreateParams::signature() const
{
    return QStringList({ "C", trainImagePath, modelPath,
        fmt(threshMin), fmt(threshMax), fmt(openRadius), fmt(closeRadius),
        fmt(selectWidthMin), fmt(selectWidthMax), fmt(selectAreaMin), fmt(selectAreaMax),
        fmt(row1), fmt(col1), fmt(row2), fmt(col2),
        QString::number(modelNumLevels), fmt(modelAngleStartDeg), fmt(modelAngleExtentDeg),
        fmt(modelScaleMin), fmt(modelScaleMax), modelMetric,
        QString::number(modelMinContrast) }).join("|");
}

// 不含 ROI 的创建参数签名。
QString CreateParams::signatureWithoutRoi() const
{
    return QStringList({ "CB", trainImagePath, modelPath,
        fmt(threshMin), fmt(threshMax), fmt(openRadius), fmt(closeRadius),
        fmt(selectWidthMin), fmt(selectWidthMax), fmt(selectAreaMin), fmt(selectAreaMax),
        QString::number(modelNumLevels), fmt(modelAngleStartDeg), fmt(modelAngleExtentDeg),
        fmt(modelScaleMin), fmt(modelScaleMax), modelMetric,
        QString::number(modelMinContrast) }).join("|");
}

// ------------------- 步骤计划接口 -------------------

// 测试步骤名称。
QStringList HalconPipeline::testStepNames(const ModelProfile& profile)
{
    QStringList names;
    for (const StepDef& def : testPlan(profile)) names << def.name;
    return names;
}

// 测试框选步骤索引。
int HalconPipeline::testRoiStepIndex(const ModelProfile& profile)
{
    const QVector<StepDef> plan = testPlan(profile);
    for (int i = 0; i < plan.size(); ++i)
    {
        if (plan[i].kind == TRoiSelect) return i;
    }
    return -1;
}

// 创建步骤名称。
QStringList HalconPipeline::createStepNames(const ModelProfile& profile)
{
    QStringList names;
    for (const StepDef& def : createPlan(profile)) names << def.name;
    return names;
}

// 创建框选步骤索引。
int HalconPipeline::createRoiStepIndex(const ModelProfile& profile)
{
    const QVector<StepDef> plan = createPlan(profile);
    for (int i = 0; i < plan.size(); ++i)
    {
        if (plan[i].kind == CRoiSelect) return i;
    }
    return 2;
}

// 统计对象数量。
int HalconPipeline::countObjects(const HObject& obj)
{
    return countObj(obj);
}

// ------------------- 图像转换 -------------------

// HALCON 图像转 QImage。
QImage HalconPipeline::hObjectToQImage(const HObject& image)
{
    try
    {
        if (!image.IsInitialized()) return QImage();

        HTuple channels;
        CountChannels(image, &channels);
        const int cc = channels.Length() > 0 ? channels[0].I() : 0;
        if (cc <= 0) return QImage();

        // 非 byte 图像（int2/real 等）直接按字节读取会出现错位条纹，先转换
        HObject source = image;
        HTuple type;
        GetImageType(source, &type);
        if (type.Length() > 0 && type[0].S() != "byte")
        {
            ConvertImageType(source, &source, "byte");
        }

        if (cc == 1)
        {
            HTuple ptr, pixelType, w, h;
            GetImagePointer1(source, &ptr, &pixelType, &w, &h);
            const int width = w[0].I();
            const int height = h[0].I();
            const uchar* data = reinterpret_cast<const uchar*>(ptr[0].L());
            QImage img(width, height, QImage::Format_Grayscale8);
            if (img.bytesPerLine() == width)
            {
                // 没有行填充时一次拷贝
                std::memcpy(img.bits(), data, static_cast<size_t>(width) * height);
            }
            else
            {
                for (int y = 0; y < height; ++y)
                {
                    std::memcpy(img.scanLine(y), data + static_cast<size_t>(y) * width, static_cast<size_t>(width));
                }
            }
            return img;
        }

        HObject rgb = source;
        if (cc > 3)
        {
            HObject r, g, b;
            AccessChannel(source, &r, 1);
            AccessChannel(source, &g, 2);
            AccessChannel(source, &b, 3);
            Compose3(r, g, b, &rgb);
        }

        HTuple ptrR, ptrG, ptrB, pixelType, w, h;
        GetImagePointer3(rgb, &ptrR, &ptrG, &ptrB, &pixelType, &w, &h);
        const int width = w[0].I();
        const int height = h[0].I();
        const uchar* r = reinterpret_cast<const uchar*>(ptrR[0].L());
        const uchar* g = reinterpret_cast<const uchar*>(ptrG[0].L());
        const uchar* b = reinterpret_cast<const uchar*>(ptrB[0].L());

        QImage img(width, height, QImage::Format_RGB888);
        for (int y = 0; y < height; ++y)
        {
            uchar* line = img.scanLine(y);
            const int rowOffset = y * width;
            for (int x = 0; x < width; ++x)
            {
                const int idx = rowOffset + x;
                line[x * 3] = r[idx];
                line[x * 3 + 1] = g[idx];
                line[x * 3 + 2] = b[idx];
            }
        }
        return img;
    }
    catch (...)
    {
        return QImage();
    }
}


// ------------------- 测试步骤执行 -------------------

namespace
{
// 读取图像：HALCON 在 Windows 上通常按 UTF-8 解析文件名，失败再回退本地代码页。
void readImageSafe(const QString& path, HObject& image)
{
    try
    {
        ReadImage(&image, path.toUtf8().constData());
    }
    catch (const HException&)
    {
        ReadImage(&image, path.toLocal8Bit().constData());
    }
}

// 读取模板：同上。
void readShapeModelSafe(const QString& path, HTuple& modelID)
{
    try
    {
        ReadShapeModel(path.toUtf8().constData(), &modelID);
    }
    catch (const HException&)
    {
        ReadShapeModel(path.toLocal8Bit().constData(), &modelID);
    }
}

// 把 HALCON 异常转成可读错误。
QString hError(const HException& ex)
{
    return QString("HALCON 错误 #%1：%2").arg(ex.ErrorCode()).arg(QString::fromLocal8Bit(ex.ErrorMessage().Text()));
}
} // namespace

// 执行单个测试步骤。
StepResult HalconPipeline::executeTestStep(TestSession& s, int step, const TestParams& p,
                                           const ModelProfile& profile, bool buildPreview)
{
    const QVector<StepDef> plan = testPlan(profile);
    StepResult result;
    if (step < 0 || step >= plan.size())
    {
        throw std::runtime_error("未知的测试步骤。");
    }
    const StepDef def = plan[step];
    result.title = QString("步骤 %1/%2：%3").arg(step + 1).arg(plan.size()).arg(def.name);

    try
    {
        switch (def.kind)
        {
        case TReadPreprocess:
        {
            readImageSafe(p.imagePath, s.image);
            CountChannels(s.image, &s.channels);
            const int channelCount = s.channels.Length() > 0 ? s.channels[0].I() : 0;
            s.image1 = HObject();
            s.image2 = HObject();
            s.image3 = HObject();
            s.scaledImage = HObject();

            if (profile.directMatchOriginal)
            {
                GetImageSize(s.image, &s.width, &s.height);
                if (buildPreview) result.preview = hObjectToQImage(s.image);
                result.log = QString("读取测试图成功: %1；型号: %2；无预处理，直接匹配原图；类型: %3；尺寸: %4x%5。")
                    .arg(p.imagePath, profile.id, channelCount >= 3 ? "彩图(3通道)" : "灰度图(1通道)")
                    .arg(s.width[0].I()).arg(s.height[0].I());
                return result;
            }

            preprocessImage(s.image, profile.preprocess, s.image1, s.image2, s.image3);
            GetImageSize(s.image1, &s.width, &s.height);
            if (buildPreview) result.preview = hObjectToQImage(s.image);
            result.log = QString("读取测试图成功: %1；型号: %2；预处理: %3；类型: %4；尺寸: %5x%6；当前显示原图。")
                .arg(p.imagePath, profile.id,
                     profile.preprocess == "gray" ? "灰度化(rgb1_to_gray)" : "通道拆分(decompose3)",
                     channelCount >= 3 ? "彩图(3通道)" : "灰度图(1通道)")
                .arg(s.width[0].I()).arg(s.height[0].I());
            return result;
        }

        case TScaleImage:
        {
            HObject scaled;
            ScaleImage(s.image, &scaled, p.scaleImageMult, p.scaleImageAdd);
            s.scaledImage = scaled;
            if (buildPreview) result.preview = hObjectToQImage(s.scaledImage);
            result.log = QString("scale_image(Mult=%1, Add=%2) 完成，生成缩放图像 ImageScaled。").arg(p.scaleImageMult).arg(p.scaleImageAdd);
            return result;
        }

        case TThreshold:
        {
            Threshold(s.image1, &s.region, p.threshMin, p.threshMax);
            result.preview = regionMaskImage(s.region, s.width, s.height);
            result.log = QString("threshold(%1..%2) 完成，白色区域为阈值分割结果。").arg(p.threshMin).arg(p.threshMax);
            return result;
        }

        case TSelectShape:
        {
            Connection(s.region, &s.connected);
            HTuple features, mins, maxs;
            QStringList rangeDesc;
            buildSelectShapeArgs(p.selectWidthMin, p.selectWidthMax, p.selectAreaMin, p.selectAreaMax,
                                 features, mins, maxs, rangeDesc);
            if (features.Length() == 0)
            {
                s.selected = s.connected;
                result.preview = regionMaskImage(s.selected, s.width, s.height);
                result.log = QString("connection 完成；宽度/面积筛选值均为 0，未执行 select_shape，保留全部区域: %1。")
                    .arg(countObj(s.selected));
                return result;
            }
            SelectShape(s.connected, &s.selected, features, HTuple("and"), mins, maxs);
            result.preview = regionMaskImage(s.selected, s.width, s.height);
            result.log = QString("connection + select_shape([%1]) 完成，筛选后区域数量: %2。")
                .arg(rangeDesc.join(", ")).arg(countObj(s.selected));
            return result;
        }

        case TRoiSelect:
        {
            if (p.row2 <= p.row1 || p.col2 <= p.col1)
            {
                throw std::runtime_error("框选区域无效：必须满足 Row2 > Row1 且 Col2 > Col1。");
            }
            GenRectangle1(&s.roiRegion, p.row1, p.col1, p.row2, p.col2);
            HObject intersected;
            Intersection(s.selected, s.roiRegion, &intersected);
            s.selected = intersected;
            const int count = countObj(s.selected);
            result.preview = regionMaskImage(s.selected, s.width, s.height);
            result.log = QString("gen_rectangle1(Row %1..%2, Col %3..%4) + intersection 完成，框选内区域数量: %5%6")
                .arg(p.row1, 0, 'f', 1).arg(p.row2, 0, 'f', 1).arg(p.col1, 0, 'f', 1).arg(p.col2, 0, 'f', 1)
                .arg(count).arg(count == 0 ? "（警告：框选区域内没有满足条件的区域）" : "");
            return result;
        }

        case TCloseRegion:
        {
            HObject closed;
            if (profile.closeMode == "circle")
            {
                ClosingCircle(s.selected, &closed, p.closeRadius);
            }
            else
            {
                const int size = qMax(1, static_cast<int>(qRound(p.closeRadius)));
                ClosingRectangle1(s.selected, &closed, size, size);
            }
            s.selected = closed;
            result.preview = regionMaskImage(s.selected, s.width, s.height);
            result.log = QString("%1 完成，区域数量: %2。")
                .arg(profile.closeMode == "circle" ? QString("closing_circle(半径=%1)").arg(p.closeRadius)
                                                   : QString("closing_rectangle1(%1x%1)").arg(qMax(1, static_cast<int>(qRound(p.closeRadius)))))
                .arg(countObj(s.selected));
            return result;
        }

        case TOpenRegion:
        {
            HObject opened;
            if (profile.openMode == "circle")
            {
                OpeningCircle(s.selected, &opened, p.openRadius);
            }
            else
            {
                const int size = qMax(1, static_cast<int>(qRound(p.openRadius)));
                OpeningRectangle1(s.selected, &opened, size, size);
            }
            s.opening = opened;
            result.preview = regionMaskImage(s.opening, s.width, s.height);
            result.log = QString("%1 完成，区域数量: %2。")
                .arg(profile.openMode == "circle" ? QString("opening_circle(半径=%1)").arg(p.openRadius)
                                                  : QString("opening_rectangle1(%1x%1)").arg(qMax(1, static_cast<int>(qRound(p.openRadius)))))
                .arg(countObj(s.opening));
            s.selected = s.opening;
            s.opening = HObject();
            return result;
        }

        case TFillUp:
        {
            HObject filled;
            FillUp(s.selected, &filled);
            s.selected = filled;
            result.preview = regionMaskImage(s.selected, s.width, s.height);
            result.log = QString("fill_up 完成，区域数量: %1。").arg(countObj(s.selected));
            return result;
        }

        case TRegionToBin:
        {
            const int regionCount = countObj(s.selected);
            s.binImage = binImageFromRegion(s.selected, s.image1, s.width, s.height);
            result.preview = hObjectToQImage(s.binImage);
            result.log = QString("region_to_bin 完成，生成 BinImage (图像 %1x%2)。%3")
                .arg(s.width[0].I()).arg(s.height[0].I())
                .arg(regionCount == 0 ? "（警告：当前区域为空，BinImage 为全黑图）" : "");
            return result;
        }

        case TReadModel:
        {
            if (!QFile::exists(p.modelPath))
            {
                throw std::runtime_error(QString("模板文件不存在: %1，请先到 [创建模板] 界面生成模板。").arg(p.modelPath).toStdString());
            }
            readShapeModelSafe(p.modelPath, s.modelID);
            GetShapeModelContours(&s.modelContours, s.modelID, 1);
            if (buildPreview)
            {
                HTuple hm, hm2;
                HomMat2dIdentity(&hm);
                HomMat2dTranslate(hm, s.height[0].I() / 2.0, s.width[0].I() / 2.0, &hm2);
                HObject refContours;
                AffineTransContourXld(s.modelContours, &refContours, hm2);
                const QVector<QPolygonF> refPts = extractXldPolylines(refContours);
                result.preview = drawOverlays(hObjectToQImage(s.image), refPts, false, QRectF(), {}, QColor(0, 255, 0), true, 0.4);
                result.log = QString("已读取模板文件: %1，提取模型轮廓并平移到图像中心展示（绿色细虚线），共 %2 条轮廓。").arg(p.modelPath).arg(refPts.size());
            }
            else
            {
                result.log = QString("已读取模板文件: %1，共 %2 条模型轮廓。").arg(p.modelPath).arg(countObj(s.modelContours));
            }
            return result;
        }

        case TFindModel:
        {
            if (!s.modelContours.IsInitialized())
            {
                throw std::runtime_error("模型尚未读取，请先执行读取形状模板步骤。");
            }
            HObject src;
            if (profile.findSource == "bin")
            {
                src = s.binImage;
            }
            else if (profile.findSource == "image_scaled")
            {
                if (!s.scaledImage.IsInitialized())
                {
                    throw std::runtime_error("缩放图像尚未生成，请先执行缩放图像步骤。");
                }
                src = s.scaledImage;
            }
            else
            {
                src = s.image;
            }
            if (p.scaleMin <= 0 || p.scaleMax < p.scaleMin)
            {
                throw std::runtime_error(QString("匹配尺度范围无效：ScaleMin=%1，ScaleMax=%2，必须满足 0 < ScaleMin <= ScaleMax。").arg(p.scaleMin).arg(p.scaleMax).toStdString());
            }

            FindScaledShapeModel(src, s.modelID, HTuple(toRad(p.angleStartDeg)), HTuple(toRad(p.angleExtentDeg)),
                                 HTuple(p.scaleMin), HTuple(p.scaleMax), HTuple(p.minScore), HTuple(p.numMatches),
                                 HTuple(p.maxOverlap), HTuple(profile.findSubPixel.toUtf8().constData()),
                                 parseNumLevels(profile.findNumLevels, p.numLevelsUpper), HTuple(p.greediness),
                                 &s.rows, &s.columns, &s.angles, &s.scales, &s.scores);

            s.matches.clear();
            const int matchCount = s.scores.Length();
            for (int i = 0; i < matchCount; ++i)
            {
                MatchItem item;
                item.index = i + 1;
                item.row = s.rows[i].D();
                item.col = s.columns[i].D();
                item.angleRad = s.angles[i].D();
                item.angleDeg = toDeg(item.angleRad);
                item.score = s.scores[i].D();
                item.scale = (s.scales.Length() > i) ? s.scales[i].D() : 1.0;
                s.matches << item;
            }

            if (buildPreview)
            {
                const bool useBinBase = profile.findSource == "bin" && s.binImage.IsInitialized();
                const QImage base = hObjectToQImage(useBinBase ? s.binImage : s.image);
                result.preview = drawOverlays(base, {}, false, QRectF(), s.matches, QColor(0, 255, 0));
            }
            result.log = QString("find_scaled_shape_model 完成（型号 %1，搜索源: %2），匹配数量: %3%4")
                .arg(profile.id, profile.findSource).arg(s.matches.size())
                .arg(s.matches.isEmpty() ? "（警告：未找到满足 MinScore 的目标）" : "");
            return result;
        }

        case TAffine:
        {
            s.allContours.clear();
            for (int i = 0; i < s.matches.size(); ++i)
            {
                const double scale = (s.scales.Length() > i) ? s.scales[i].D() : 1.0;
                HTuple hm, hm2;
                HomMat2dIdentity(&hm);
                HomMat2dRotate(hm, s.angles[i], 0, 0, &hm2);
                HomMat2dScale(hm2, scale, scale, 0, 0, &hm);
                HomMat2dTranslate(hm, s.rows[i], s.columns[i], &hm2);
                HObject tc;
                AffineTransContourXld(s.modelContours, &tc, hm2);
                s.allContours += extractXldPolylines(tc);
            }
            if (buildPreview)
            {
                result.preview = drawOverlays(hObjectToQImage(s.image), s.allContours, false, QRectF(), {}, QColor(0, 255, 0));
            }
            result.log = QString("hom_mat2d_identity/rotate/scale/translate + affine_trans_contour_xld 完成，转换后轮廓折线数: %1").arg(s.allContours.size());
            return result;
        }

        case TSummary:
        {
            result.preview = drawOverlays(hObjectToQImage(s.image), s.allContours, false, QRectF(), s.matches, QColor(0, 255, 0));
            result.log = s.matches.isEmpty()
                ? QString("匹配失败：未找到满足条件的匹配目标。")
                : QString("测试流程完成：匹配目标 %1 个，绿色轮廓 %2 条。").arg(s.matches.size()).arg(s.allContours.size());
            result.matches = s.matches;
            result.completed = true;
            return result;
        }

        default:
            throw std::runtime_error("未知的测试步骤。");
        }
    }
    catch (const HException& ex)
    {
        throw std::runtime_error(hError(ex).toStdString());
    }
}

// ------------------- 创建步骤执行 -------------------

// 执行单个创建步骤。
StepResult HalconPipeline::executeCreateStep(CreateSession& s, int step, const CreateParams& p,
                                             const ModelProfile& profile)
{
    const QVector<StepDef> plan = createPlan(profile);
    StepResult result;
    if (step < 0 || step >= plan.size())
    {
        throw std::runtime_error("未知的创建步骤。");
    }
    const StepDef def = plan[step];
    result.title = QString("步骤 %1/%2：%3").arg(step + 1).arg(plan.size()).arg(def.name);

    try
    {
        switch (def.kind)
        {
        case CReadPreprocess:
        {
            readImageSafe(p.trainImagePath, s.image);
            HTuple chs;
            CountChannels(s.image, &chs);
            const int channelCount = chs.Length() > 0 ? chs[0].I() : 0;
            s.image1 = HObject();
            s.image2 = HObject();
            s.image3 = HObject();
            preprocessImage(s.image, profile.preprocess, s.image1, s.image2, s.image3);
            GetImageSize(s.image1, &s.width, &s.height);
            result.preview = hObjectToQImage(s.image);
            result.log = QString("读取建模图像成功: %1；型号: %2；预处理: %3；类型: %4；尺寸: %5x%6；当前显示原图。")
                .arg(p.trainImagePath, profile.id,
                     profile.preprocess == "gray" ? "灰度化(rgb1_to_gray)" : "通道拆分(decompose3)",
                     channelCount >= 3 ? "彩图(3通道)" : "灰度图(1通道)")
                .arg(s.width[0].I()).arg(s.height[0].I());
            return result;
        }

        case CThreshold:
        {
            Threshold(s.image1, &s.region, p.threshMin, p.threshMax);
            result.preview = regionMaskImage(s.region, s.width, s.height);
            result.log = QString("threshold(%1..%2) 完成，白色区域为阈值分割结果。").arg(p.threshMin).arg(p.threshMax);
            return result;
        }

        case CSelectShape:
        {
            Connection(s.region, &s.connected);
            HTuple features, mins, maxs;
            QStringList rangeDesc;
            buildSelectShapeArgs(p.selectWidthMin, p.selectWidthMax, p.selectAreaMin, p.selectAreaMax,
                                 features, mins, maxs, rangeDesc);
            if (features.Length() == 0)
            {
                s.selected = s.connected;
                result.preview = regionMaskImage(s.selected, s.width, s.height);
                result.log = QString("connection 完成；宽度/面积筛选值均为 0，未执行 select_shape，保留全部区域: %1。")
                    .arg(countObj(s.selected));
                return result;
            }
            SelectShape(s.connected, &s.selected, features, HTuple("and"), mins, maxs);
            result.preview = regionMaskImage(s.selected, s.width, s.height);
            result.log = QString("connection + select_shape([%1]) 完成，筛选后区域数量: %2。")
                .arg(rangeDesc.join(", ")).arg(countObj(s.selected));
            return result;
        }

        case CRoiSelect:
        {
            if (p.row2 <= p.row1 || p.col2 <= p.col1)
            {
                throw std::runtime_error("框选区域无效：必须满足 Row2 > Row1 且 Col2 > Col1。");
            }
            GenRectangle1(&s.roiRegion, p.row1, p.col1, p.row2, p.col2);
            HObject intersected;
            Intersection(s.selected, s.roiRegion, &intersected);
            s.selected = intersected;
            const int count = countObj(s.selected);
            result.preview = regionMaskImage(s.selected, s.width, s.height);
            result.log = QString("gen_rectangle1(Row %1..%2, Col %3..%4) + intersection 完成，框选内区域数量: %5%6")
                .arg(p.row1, 0, 'f', 1).arg(p.row2, 0, 'f', 1).arg(p.col1, 0, 'f', 1).arg(p.col2, 0, 'f', 1)
                .arg(count).arg(count == 0 ? "（警告：框选区域内没有满足条件的区域）" : "");
            return result;
        }

        case CCloseRegion:
        {
            HObject closed;
            if (profile.closeMode == "circle")
            {
                ClosingCircle(s.selected, &closed, p.closeRadius);
            }
            else
            {
                const int size = qMax(1, static_cast<int>(qRound(p.closeRadius)));
                ClosingRectangle1(s.selected, &closed, size, size);
            }
            s.closing = closed;
            result.preview = regionMaskImage(s.closing, s.width, s.height);
            result.log = QString("%1 完成，区域数量: %2。")
                .arg(profile.closeMode == "circle" ? QString("closing_circle(半径=%1)").arg(p.closeRadius)
                                                   : QString("closing_rectangle1(%1x%1)").arg(qMax(1, static_cast<int>(qRound(p.closeRadius)))))
                .arg(countObj(s.closing));
            s.selected = s.closing;
            s.closing = HObject();
            return result;
        }

        case COpenRegion:
        {
            HObject opened;
            if (profile.openMode == "circle")
            {
                OpeningCircle(s.selected, &opened, p.openRadius);
            }
            else
            {
                const int size = qMax(1, static_cast<int>(qRound(p.openRadius)));
                OpeningRectangle1(s.selected, &opened, size, size);
            }
            s.opening = opened;
            result.preview = regionMaskImage(s.opening, s.width, s.height);
            result.log = QString("%1 完成，区域数量: %2。")
                .arg(profile.openMode == "circle" ? QString("opening_circle(半径=%1)").arg(p.openRadius)
                                                  : QString("opening_rectangle1(%1x%1)").arg(qMax(1, static_cast<int>(qRound(p.openRadius)))))
                .arg(countObj(s.opening));
            s.selected = s.opening;
            s.opening = HObject();
            return result;
        }

        case CFillUp:
        {
            HObject filled;
            FillUp(s.selected, &filled);
            s.selected = filled;
            result.preview = regionMaskImage(s.selected, s.width, s.height);
            result.log = QString("fill_up 完成，区域数量: %1。").arg(countObj(s.selected));
            return result;
        }

        case CRegionToBin:
        {
            const int regionCount = countObj(s.selected);
            s.binImage = binImageFromRegion(s.selected, s.image1, s.width, s.height);
            result.preview = hObjectToQImage(s.binImage);
            result.log = QString("region_to_bin 完成，生成 BinImage (图像 %1x%2)。%3")
                .arg(s.width[0].I()).arg(s.height[0].I())
                .arg(regionCount == 0 ? "（警告：当前区域为空，BinImage 为全黑图）" : "");
            return result;
        }

        case CReduceDomain:
        {
            HObject fullRect;
            GenRectangle1(&fullRect, 0, 0, 2.0 * s.height[0].I(), 2.0 * s.width[0].I());
            s.modelRegion = fullRect;
            ReduceDomain(s.binImage, s.modelRegion, &s.templateImage);
            result.preview = hObjectToQImage(s.binImage);
            result.log = QString("gen_rectangle1(全幅) + reduce_domain 完成，生成模板域 TemplateImage。");
            return result;
        }

        case CCreateModel:
        {
            SetSystem("border_shape_models", "false");
            HTuple angleStep = profile.modelAngleStepAuto ? HTuple("auto") : HTuple(profile.modelAngleStepRad);
            HTuple scaleStep = profile.modelScaleStepAuto ? HTuple("auto") : HTuple(profile.modelScaleStep);
            HTuple optimization = profile.modelOptimizationAuto ? HTuple("auto") : buildTuple(profile.modelOptimization);

            if (p.modelScaleMin <= 0 || p.modelScaleMax < p.modelScaleMin)
            {
                throw std::runtime_error(QString("模板尺度范围无效：ScaleMin=%1，ScaleMax=%2，必须满足 0 < ScaleMin <= ScaleMax。").arg(p.modelScaleMin).arg(p.modelScaleMax).toStdString());
            }

            CreateScaledShapeModel(s.templateImage, HTuple(p.modelNumLevels),
                                   HTuple(toRad(p.modelAngleStartDeg)), HTuple(toRad(p.modelAngleExtentDeg)),
                                   angleStep, HTuple(p.modelScaleMin), HTuple(p.modelScaleMax), scaleStep,
                                   optimization, HTuple(p.modelMetric.toUtf8().constData()),
                                   buildTuple(profile.modelContrast), HTuple(p.modelMinContrast),
                                   &s.modelID);

            const QString modelDir = QFileInfo(p.modelPath).absolutePath();
            if (!modelDir.isEmpty() && !QDir(modelDir).exists())
            {
                QDir().mkpath(modelDir);
            }
            WriteShapeModel(s.modelID, p.modelPath.toUtf8().constData());

            GetShapeModelContours(&s.modelContours, s.modelID, 1);
            AreaCenter(s.modelRegion, &s.areaCenter, &s.refRow, &s.refCol);
            HomMat2dIdentity(&s.homMat2D);
            HTuple hm;
            HomMat2dTranslate(s.homMat2D, s.refRow, s.refCol, &hm);
            AffineTransContourXld(s.modelContours, &s.transContours, hm);
            const QVector<QPolygonF> points = extractXldPolylines(s.transContours);
            result.preview = drawOverlays(hObjectToQImage(s.binImage), points, false, QRectF(), {}, QColor(0, 255, 0));
            result.log = QString("create_scaled_shape_model + write_shape_model 完成（型号 %1）；模板已保存: %2；绿色为模板模型轮廓。").arg(profile.id, p.modelPath);
            result.completed = true;
            return result;
        }

        default:
            throw std::runtime_error("未知的创建步骤。");
        }
    }
    catch (const HException& ex)
    {
        throw std::runtime_error(hError(ex).toStdString());
    }
}
