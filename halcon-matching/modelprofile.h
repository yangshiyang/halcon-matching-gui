#pragma once

#include <QString>
#include <QStringList>
#include <QVector>

// 单个型号的配置：参数、路径与匹配选项（移植自原 WinForms 项目的 ModelProfile）。
struct ModelProfile
{
    QString id;
    QString displayName;
    QString sourceFile;
    QString trainImagePath;
    QString testImageDir;
    QString modelPath;
    QString preprocess;
    double threshMin = 0;
    double threshMax = 0;
    double selectWidthMin = 0;
    double selectWidthMax = 0;
    double selectAreaMin = 0;
    double selectAreaMax = 0;
    QString closeMode;
    double closeRadius = 0;
    int closeRectWidth = 0;
    int closeRectHeight = 0;
    bool hasOpening = false;
    QString openMode;
    double openRadius = 0;
    int openRectWidth = 0;
    int openRectHeight = 0;
    bool fillUpCreate = false;
    bool fillUpTest = false;
    int modelNumLevels = 7;
    double modelAngleStartDeg = 0;
    double modelAngleExtentDeg = 360;
    bool modelAngleStepAuto = true;
    double modelAngleStepRad = 0;
    double modelScaleMin = 0.9;
    double modelScaleMax = 1.1;
    bool modelScaleStepAuto = true;
    double modelScaleStep = 0.01;
    bool modelOptimizationAuto = true;
    QStringList modelOptimization;
    QString modelMetric;
    QVector<double> modelContrast;
    int modelMinContrast = 0;
    double findAngleStartDeg = 0;
    double findAngleExtentDeg = 360;
    double findScaleMin = 0.9;
    double findScaleMax = 1.1;
    double findMinScore = 0.2;
    int findNumMatches = 1;
    double findMaxOverlap = 0.5;
    QString findSubPixel;
    QString findNumLevels;
    double findGreediness = 0.75;
    QString findSource;
    double findScaleImageMult = 0;
    double scaleImageMult = 0;
    double scaleImageAdd = 0;
    bool directMatchOriginal = false;
    double createThreshMin = 0;
    double createThreshMax = 0;
    double createOpenRadius = 0;
    double createCloseRadius = 0;
    double testThreshMin = 0;
    double testThreshMax = 0;
    double testOpenRadius = 0;
    double testCloseRadius = 0;
};

// 各型号配置构建函数。
ModelProfile buildModel1Lanmo();
ModelProfile buildModel2FrontCu();
ModelProfile buildModel3FrontAl();
ModelProfile buildModel4BackAl();
ModelProfile buildModel5BackCu();

// 5 个内置型号配置。
const QVector<ModelProfile>& modelProfiles();
