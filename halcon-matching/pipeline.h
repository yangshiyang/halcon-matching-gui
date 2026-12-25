#pragma once

#include "modelprofile.h"

// 单个匹配结果。
struct MatchItem
{
    int index = 0;
    double row = 0;
    double col = 0;
    double angleRad = 0;
    double angleDeg = 0;
    double score = 0;
    double scale = 1;
};

// 单个步骤的执行结果。
struct StepResult
{
    QString title;
    QString log;
    QImage preview;
    QVector<MatchItem> matches;
    bool completed = false;
};

// 测试步骤输入参数。
struct TestParams
{
    QString imagePath;
    QString modelPath;
    QString profileId;
    double threshMin = 0, threshMax = 100;
    double openRadius = 15, closeRadius = 5;
    double selectWidthMin = 0, selectWidthMax = 0;
    double selectAreaMin = 0, selectAreaMax = 0;
    double scaleImageMult = 0, scaleImageAdd = 0;
    double row1 = 743.804, col1 = 634.732, row2 = 2215.710, col2 = 2408.170;
    double angleStartDeg = 0, angleExtentDeg = 90;
    double scaleMin = 0.93, scaleMax = 1.07;
    double minScore = 0.2;
    int numMatches = 1;
    double maxOverlap = 0.5;
    int numLevelsUpper = 7;
    double greediness = 0.75;

    // 全部参数的签名（用于判断是否需要重置步骤）。
    QString signature() const;
    // 不含 ROI 的签名。
    QString signatureWithoutRoi() const;
};

// 创建模板步骤输入参数。
struct CreateParams
{
    QString trainImagePath;
    QString modelPath;
    double threshMin = 0, threshMax = 100;
    double openRadius = 15, closeRadius = 5;
    double selectWidthMin = 0, selectWidthMax = 0;
    double selectAreaMin = 0, selectAreaMax = 0;
    double row1 = 0, col1 = 0, row2 = 20000, col2 = 20000;
    int modelNumLevels = 7;
    double modelAngleStartDeg = 0, modelAngleExtentDeg = 360;
    double modelScaleMin = 0.93, modelScaleMax = 1.07;
    QString modelMetric = "use_polarity";
    int modelMinContrast = 2;

    QString signature() const;
    QString signatureWithoutRoi() const;
};

// 测试会话状态（HALCON 对象引用计数自动管理）。
struct TestSession
{
    HalconCpp::HObject image, image1, image2, image3;
    HalconCpp::HObject region, connected, selected, opening, binImage, scaledImage, roiRegion, modelContours;
    HalconCpp::HTuple channels, width, height, modelID, rows, columns, angles, scales, scores;
    QVector<MatchItem> matches;
    QVector<QPolygonF> allContours;
    int completedSteps = 0;
    QString signature, baseSignature;
    qint64 totalElapsedMs = 0;
};

// 创建模板会话状态。
struct CreateSession
{
    HalconCpp::HObject image, image1, image2, image3;
    HalconCpp::HObject region, connected, selected, opening, closing, binImage;
    HalconCpp::HObject roiRegion, modelRegion, templateImage, modelContours, transContours;
    HalconCpp::HTuple width, height, modelID, areaCenter, refRow, refCol, homMat2D;
    int completedSteps = 0;
    QString signature, baseSignature;
};

// 移植自原 WinForms 项目的 HALCON 步骤流水线。
class HalconPipeline
{
public:
    // 测试步骤计划。
    static QStringList testStepNames(const ModelProfile& profile);
    // 测试计划中框选步骤的索引（没有则 -1）。
    static int testRoiStepIndex(const ModelProfile& profile);
    // 创建步骤计划。
    static QStringList createStepNames(const ModelProfile& profile);
    // 创建计划中框选步骤的索引。
    static int createRoiStepIndex(const ModelProfile& profile);
    // 执行单个测试步骤。
    static StepResult executeTestStep(TestSession& session, int step, const TestParams& params,
                                      const ModelProfile& profile, bool buildPreview);
    // 执行单个创建步骤。
    static StepResult executeCreateStep(CreateSession& session, int step, const CreateParams& params,
                                        const ModelProfile& profile);
    // HALCON 图像转 QImage（支持 1/3 通道）。
    static QImage hObjectToQImage(const HalconCpp::HObject& image);
    // 统计对象数量。
    static int countObjects(const HalconCpp::HObject& obj);
};
