#include "pch.h"
#include "modelprofile.h"

// 型号 1：极柱正面 Lanmo
ModelProfile buildModel1Lanmo()
{
        ModelProfile p;
        p.id = "1"; p.displayName = "极柱正面Lanmo";
        p.sourceFile = "模板匹配_铆压顶盖_极柱正面Lanmo.hdev";
        p.trainImagePath = QString();
        p.testImageDir = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/调试图/极柱正面/12.14/49#铆压顶盖-极柱正面蓝膜破损图-29265-1214/蓝膜破损/0CPTA-783000228426121449001697_112046151/photo";
        p.modelPath = QString();
        p.preprocess = "split";
        p.directMatchOriginal = false;
        p.createThreshMin = 0; p.createThreshMax = 135; p.createOpenRadius = 15; p.createCloseRadius = 5;
        p.testThreshMin = 0; p.testThreshMax = 135; p.testOpenRadius = 15; p.testCloseRadius = 5;
        p.threshMin = 0; p.threshMax = 135;
        p.selectWidthMin = 0; p.selectWidthMax = 0; p.selectAreaMin = 600000; p.selectAreaMax = 1500000;
        p.closeMode = "rectangle"; p.closeRadius = 5; p.closeRectWidth = 5; p.closeRectHeight = 5;
        p.hasOpening = true; p.openMode = "rectangle"; p.openRadius = 15; p.openRectWidth = 15; p.openRectHeight = 15;
        p.fillUpCreate = false; p.fillUpTest = true;
        p.modelNumLevels = 7; p.modelAngleStartDeg = 0; p.modelAngleExtentDeg = 360;
        p.modelAngleStepAuto = false; p.modelAngleStepRad = 0.1348 * M_PI / 180.0;
        p.modelScaleMin = 0.92; p.modelScaleMax = 1.08; p.modelScaleStepAuto = true;
        p.modelOptimizationAuto = true; p.modelMetric = "ignore_color_polarity";
        p.modelContrast = { 10, 11, 4 }; p.modelMinContrast = 3;
        p.findAngleStartDeg = 0; p.findAngleExtentDeg = 85; p.findScaleMin = 0.92; p.findScaleMax = 1.08;
        p.findMinScore = 0.20; p.findNumMatches = 1; p.findMaxOverlap = 0.75; p.findSubPixel = "least_squares";
        p.findNumLevels = "7,1"; p.findGreediness = 0.75; p.findSource = "bin"; p.findScaleImageMult = 0;
        return p;
}
