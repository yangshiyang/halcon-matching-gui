#include "pch.h"
#include "modelprofile.h"

// 型号 5：极柱背面 Cu
ModelProfile buildModel5BackCu()
{
        ModelProfile p;
        p.id = "5"; p.displayName = "极柱背面Cu";
        p.sourceFile = "模板匹配_铆压顶盖__极柱背面Cu.hdev";
        p.trainImagePath = QString();
        p.testImageDir = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/极柱背面/模板匹配/photo";
        p.modelPath = QString();
        p.preprocess = "gray";
        p.directMatchOriginal = true;
        p.createThreshMin = 110; p.createThreshMax = 255; p.createOpenRadius = 4; p.createCloseRadius = 7;
        p.testThreshMin = 0; p.testThreshMax = 0; p.testOpenRadius = 0; p.testCloseRadius = 0;
        p.threshMin = 110; p.threshMax = 255;
        p.selectWidthMin = 1000; p.selectWidthMax = 2000; p.selectAreaMin = 0; p.selectAreaMax = 0;
        p.closeMode = "rectangle"; p.closeRadius = 7; p.closeRectWidth = 7; p.closeRectHeight = 7;
        p.hasOpening = true; p.openMode = "rectangle"; p.openRadius = 4; p.openRectWidth = 4; p.openRectHeight = 4;
        p.fillUpCreate = false; p.fillUpTest = false;
        p.modelNumLevels = 7; p.modelAngleStartDeg = 0; p.modelAngleExtentDeg = 360;
        p.modelAngleStepAuto = true;
        p.modelScaleMin = 0.9; p.modelScaleMax = 1.1; p.modelScaleStepAuto = true;
        p.modelOptimizationAuto = true; p.modelMetric = "ignore_color_polarity";
        p.modelContrast = { 2, 3, 4 }; p.modelMinContrast = 2;
        p.findAngleStartDeg = 0; p.findAngleExtentDeg = 28; p.findScaleMin = 0.9; p.findScaleMax = 1.1;
        p.findMinScore = 0.20; p.findNumMatches = 1; p.findMaxOverlap = 0.9; p.findSubPixel = "least_squares";
        p.findNumLevels = "8,1"; p.findGreediness = 0.75; p.findSource = "image"; p.findScaleImageMult = 0;
        return p;
}
