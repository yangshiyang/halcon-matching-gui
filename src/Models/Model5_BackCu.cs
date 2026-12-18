using System;

namespace HalconMatchingApp
{
    // 型号 5：极柱背面Cu
    // 测试流程：读取原图 -> 读取模板 -> 在原图上匹配 -> 轮廓变换 -> 汇总。
    public partial class MainForm
    {
        // 构建极柱背面Cu模板匹配的模型配置
        private static ModelProfile BuildModel5BackCuProfile()
        {
            return new ModelProfile
            {
                Id = "5", DisplayName = "极柱背面Cu",
                SourceFile = "模板匹配_铆压顶盖__极柱背面Cu.hdev",
                TrainImagePath = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/极柱背面/模板匹配/photo/Main.IMAGE_ID_Line1.jpg",
                TestImageDir = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/极柱背面/模板匹配/photo",
                ModelPath = "D:/modelFiles/template/mydg_backCu.shm",
                Preprocess = "gray",
                DirectMatchOriginal = true,
                CreateThreshMin = 110, CreateThreshMax = 255, CreateOpenRadius = 4, CreateCloseRadius = 7,
                TestThreshMin = 0, TestThreshMax = 0, TestOpenRadius = 0, TestCloseRadius = 0,
                ThreshMin = 110, ThreshMax = 255,
                SelectFeatures = new string[] { "width" }, SelectMin = new double[] { 1000 }, SelectMax = new double[] { 2000 },
                CloseMode = "rectangle", CloseRadius = 7, CloseRectWidth = 7, CloseRectHeight = 7,
                HasOpening = true, OpenMode = "rectangle", OpenRadius = 4, OpenRectWidth = 4, OpenRectHeight = 4,
                FillUpCreate = false, FillUpTest = false,
                ModelNumLevels = 7, ModelAngleStartDeg = 0, ModelAngleExtentDeg = 360,
                ModelAngleStepAuto = true,
                ModelScaleMin = 0.9, ModelScaleMax = 1.1, ModelScaleStepAuto = true,
                ModelOptimizationAuto = true, ModelMetric = "ignore_color_polarity",
                ModelContrast = new double[] { 2, 3, 4 }, ModelMinContrast = 2,
                FindAngleStartDeg = 0, FindAngleExtentDeg = 28, FindScaleMin = 0.9, FindScaleMax = 1.1,
                FindMinScore = 0.20, FindNumMatches = 1, FindMaxOverlap = 0.9, FindSubPixel = "least_squares",
                FindNumLevels = "8,1", FindGreediness = 0.75, FindSource = "image", FindScaleImageMult = 0
            };
        }
    }
}
