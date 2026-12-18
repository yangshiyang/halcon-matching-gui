using System;

namespace HalconMatchingApp
{
    // 型号 2：极柱正面Cu
    // 测试流程：读取原图 -> scale_image -> 读取模板 -> 在 ImageScaled 上匹配 -> 轮廓变换 -> 汇总。
    public partial class MainForm
    {
        // 构建极柱正面Cu的模型配置
        private static ModelProfile BuildModel2FrontCuProfile()
        {
            return new ModelProfile
            {
                Id = "2", DisplayName = "极柱正面Cu",
                SourceFile = "模板匹配_铆压顶盖__极柱正面Cu.hdev",
                TrainImagePath = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/调试图/极柱正面/模板匹配/photo/Main.IMAGE_ID_Line1.jpg",
                TestImageDir = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/调试图/极柱正面/12.4/62#铆压顶盖-极柱正面批量过检图-29265-1205/铆压盖板检测机_极柱正面/0CPTA-783000228426120562000577/photo",
                ModelPath = "D:/modelFiles/template/mydg_frontCu.shm",
                Preprocess = "split",
                DirectMatchOriginal = true,
                CreateThreshMin = 105, CreateThreshMax = 255, CreateOpenRadius = 0, CreateCloseRadius = 21,
                TestThreshMin = 0, TestThreshMax = 0, TestOpenRadius = 0, TestCloseRadius = 0,
                ThreshMin = 105, ThreshMax = 255,
                SelectFeatures = new string[] { "width", "area" }, SelectMin = new double[] { 900, 100000 }, SelectMax = new double[] { 2000, 10000000 },
                CloseMode = "rectangle", CloseRadius = 21, CloseRectWidth = 21, CloseRectHeight = 21,
                HasOpening = false, OpenMode = "rectangle", OpenRadius = 0,
                FillUpCreate = true, FillUpTest = true,
                ModelNumLevels = 7, ModelAngleStartDeg = 0, ModelAngleExtentDeg = 360,
                ModelAngleStepAuto = false, ModelAngleStepRad = 0.1404 * Math.PI / 180.0,
                ModelScaleMin = 0.93, ModelScaleMax = 1.07, ModelScaleStepAuto = true,
                ModelOptimizationAuto = true, ModelMetric = "use_polarity",
                ModelContrast = new double[] { 2, 3, 4 }, ModelMinContrast = 2,
                FindAngleStartDeg = 0, FindAngleExtentDeg = 80, FindScaleMin = 0.93, FindScaleMax = 1.07,
                FindMinScore = 0.20, FindNumMatches = 1, FindMaxOverlap = 0.5, FindSubPixel = "least_squares",
                FindNumLevels = "7,1", FindGreediness = 0.75, FindSource = "image_scaled", FindScaleImageMult = 2,
                ScaleImageMult = 2, ScaleImageAdd = 0
            };
        }
    }
}
