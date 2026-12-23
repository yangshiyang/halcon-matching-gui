#include "pch.h"
#include "modelprofile.h"

// 型号 4：极柱背面 Al
ModelProfile buildModel4BackAl()
{
        ModelProfile p;
        p.id = "4"; p.displayName = "极柱背面Al";
        p.sourceFile = "模板匹配_铆压顶盖_极柱背面Al.hdev";
        p.trainImagePath = QString();
        p.testImageDir = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/极柱背面/模板匹配/photo";
        p.modelPath = QString();
        p.preprocess = "gray";
        p.directMatchOriginal = true;
        p.createThreshMin = 90; p.createThreshMax = 255; p.createOpenRadius = 4; p.createCloseRadius = 4;
        p.testThreshMin = 0; p.testThreshMax = 0; p.testOpenRadius = 0; p.testCloseRadius = 0;
        p.threshMin = 90; p.threshMax = 255;
        p.selectWidthMin = 1000; p.selectWidthMax = 2000; p.selectAreaMin = 0; p.selectAreaMax = 0;
        p.closeMode = "rectangle"; p.closeRadius = 4; p.closeRectWidth = 4; p.closeRectHeight = 4;
        p.hasOpening = true; p.openMode = "rectangle"; p.openRadius = 4; p.openRectWidth = 4; p.openRectHeight = 4;
        p.fillUpCreate = false; p.fillUpTest = false;
        p.modelNumLevels = 8; p.modelAngleStartDeg = 0; p.modelAngleExtentDeg = 360;
        p.modelAngleStepAuto = false; p.modelAngleStepRad = 0.1149 * M_PI / 180.0;
        p.modelScaleMin = 0.9; p.modelScaleMax = 1.1; p.modelScaleStepAuto = false; p.modelScaleStep = 0.002;
        p.modelOptimizationAuto = false; p.modelOptimization = QStringList{ "point_reduction_high", "no_pregeneration" };
        p.modelMetric = "use_polarity";
        p.modelContrast = { 10, 11, 4 }; p.modelMinContrast = 3;
        p.findAngleStartDeg = 0; p.findAngleExtentDeg = 360; p.findScaleMin = 0.9; p.findScaleMax = 1.1;
        p.findMinScore = 0.30; p.findNumMatches = 1; p.findMaxOverlap = 0.5; p.findSubPixel = "least_squares";
        p.findNumLevels = "7"; p.findGreediness = 0.9; p.findSource = "image"; p.findScaleImageMult = 0;
        return p;
}
