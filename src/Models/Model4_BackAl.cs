using System;

namespace HalconMatchingApp
{
    // 型号 4：极柱背面Al
    // 测试流程：读取原图 -> 读取模板 -> 在原图上匹配 -> 轮廓变换 -> 汇总。
    public partial class MainForm
    {
        // 构建极柱背面Al的模型配置档案
        private static ModelProfile BuildModel4BackAlProfile()
        {
            return new ModelProfile
            {
                Id = "4", DisplayName = "极柱背面Al",
                SourceFile = "模板匹配_铆压顶盖_极柱背面Al.hdev",
                TrainImagePath = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/极柱背面/模板匹配/photo/Main.IMAGE_ID_Line2.jpg",
                TestImageDir = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/极柱背面/模板匹配/photo",
                ModelPath = "D:/modelFiles/template/mydg_backAl.shm",
                Preprocess = "gray",
                DirectMatchOriginal = true,
                CreateThreshMin = 90, CreateThreshMax = 255, CreateOpenRadius = 4, CreateCloseRadius = 4,
                TestThreshMin = 0, TestThreshMax = 0, TestOpenRadius = 0, TestCloseRadius = 0,
                ThreshMin = 90, ThreshMax = 255,
                SelectFeatures = new string[] { "width" }, SelectMin = new double[] { 1000 }, SelectMax = new double[] { 2000 },
                CloseMode = "rectangle", CloseRadius = 4, CloseRectWidth = 4, CloseRectHeight = 4,
                HasOpening = true, OpenMode = "rectangle", OpenRadius = 4, OpenRectWidth = 4, OpenRectHeight = 4,
                FillUpCreate = false, FillUpTest = false,
                ModelNumLevels = 8, ModelAngleStartDeg = 0, ModelAngleExtentDeg = 360,
                ModelAngleStepAuto = false, ModelAngleStepRad = 0.1149 * Math.PI / 180.0,
                ModelScaleMin = 0.9, ModelScaleMax = 1.1, ModelScaleStepAuto = false, ModelScaleStep = 0.002,
                ModelOptimizationAuto = false, ModelOptimization = new string[] { "point_reduction_high", "no_pregeneration" },
                ModelMetric = "use_polarity",
                ModelContrast = new double[] { 10, 11, 4 }, ModelMinContrast = 3,
                FindAngleStartDeg = 0, FindAngleExtentDeg = 360, FindScaleMin = 0.9, FindScaleMax = 1.1,
                FindMinScore = 0.30, FindNumMatches = 1, FindMaxOverlap = 0.5, FindSubPixel = "least_squares",
                FindNumLevels = "7", FindGreediness = 0.9, FindSource = "image", FindScaleImageMult = 0
            };
        }
    }
}
