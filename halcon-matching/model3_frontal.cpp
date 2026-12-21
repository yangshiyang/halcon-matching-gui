#include "pch.h"
#include "modelprofile.h"

// 型号 3：极柱正面 Al
ModelProfile buildModel3FrontAl()
{
        ModelProfile p;
        p.id = "3"; p.displayName = "极柱正面Al";
        p.sourceFile = "模板匹配_铆压顶盖__极柱正面Al.hdev";
        p.trainImagePath = QString();
        p.testImageDir = QString();
        p.modelPath = QString();
        p.preprocess = "gray";
        p.directMatchOriginal = true;
        p.createThreshMin = 110; p.createThreshMax = 255; p.createOpenRadius = 0; p.createCloseRadius = 31;
        p.testThreshMin = 0; p.testThreshMax = 0; p.testOpenRadius = 0; p.testCloseRadius = 0;
        p.threshMin = 110; p.threshMax = 255;
        p.selectFeatures = QStringList{ "width" }; p.selectMin = { 1000 }; p.selectMax = { 2000 };
        p.closeMode = "rectangle"; p.closeRadius = 31; p.closeRectWidth = 31; p.closeRectHeight = 31;
        p.hasOpening = false; p.openMode = "rectangle"; p.openRadius = 0;
        p.fillUpCreate = false; p.fillUpTest = false;
        p.modelNumLevels = 7; p.modelAngleStartDeg = 0; p.modelAngleExtentDeg = 360;
        p.modelAngleStepAuto = false; p.modelAngleStepRad = 0.1277 * M_PI / 180.0;
        p.modelScaleMin = 0.94; p.modelScaleMax = 1.06; p.modelScaleStepAuto = true;
        p.modelOptimizationAuto = true; p.modelMetric = "use_polarity";
        p.modelContrast = { 10, 11, 4 }; p.modelMinContrast = 3;
        p.findAngleStartDeg = 0; p.findAngleExtentDeg = 80; p.findScaleMin = 0.94; p.findScaleMax = 1.06;
        p.findMinScore = 0.20; p.findNumMatches = 1; p.findMaxOverlap = 0.5; p.findSubPixel = "least_squares";
        p.findNumLevels = "7,1"; p.findGreediness = 0.75; p.findSource = "image"; p.findScaleImageMult = 0;
        return p;
}
