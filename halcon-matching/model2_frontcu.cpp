#include "pch.h"
#include "modelprofile.h"

// 型号 2：极柱正面 Cu
ModelProfile buildModel2FrontCu()
{
        ModelProfile p;
        p.id = "2"; p.displayName = "极柱正面Cu";
        p.sourceFile = "模板匹配_铆压顶盖__极柱正面Cu.hdev";
        p.trainImagePath = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/调试图/极柱正面/模板匹配/photo/Main.IMAGE_ID_Line1.jpg";
        p.testImageDir = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/调试图/极柱正面/12.16";
        p.modelPath = "D:/modelFiles/template/mydg_frontCu.shm";
        p.preprocess = "split";
        p.directMatchOriginal = true;
        p.createThreshMin = 105; p.createThreshMax = 255; p.createOpenRadius = 0; p.createCloseRadius = 21;
        p.testThreshMin = 0; p.testThreshMax = 0; p.testOpenRadius = 0; p.testCloseRadius = 0;
        p.threshMin = 105; p.threshMax = 255;
        p.selectWidthMin = 900; p.selectWidthMax = 2000; p.selectAreaMin = 100000; p.selectAreaMax = 10000000;
        p.closeMode = "rectangle"; p.closeRadius = 21; p.closeRectWidth = 21; p.closeRectHeight = 21;
        p.hasOpening = false; p.openMode = "rectangle"; p.openRadius = 0;
        p.fillUpCreate = true; p.fillUpTest = true;
        p.modelNumLevels = 7; p.modelAngleStartDeg = 0; p.modelAngleExtentDeg = 360;
        p.modelAngleStepAuto = false; p.modelAngleStepRad = 0.1404 * M_PI / 180.0;
        p.modelScaleMin = 0.9; p.modelScaleMax = 1.04; p.modelScaleStepAuto = true;
        p.modelOptimizationAuto = true; p.modelMetric = "ignore_color_polarity";
        p.modelContrast = { 2, 3, 4 }; p.modelMinContrast = 2;
        p.findAngleStartDeg = 0; p.findAngleExtentDeg = 80; p.findScaleMin = 0.9; p.findScaleMax = 1.055;
        p.findMinScore = 0.20; p.findNumMatches = 1; p.findMaxOverlap = 0.44; p.findSubPixel = "least_squares";
        p.findNumLevels = "7,1"; p.findGreediness = 0.75; p.findSource = "image_scaled"; p.findScaleImageMult = 2;
        p.scaleImageMult = 2; p.scaleImageAdd = 0;
        return p;
}
