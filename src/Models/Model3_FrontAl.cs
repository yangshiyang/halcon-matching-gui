using System;

namespace HalconMatchingApp
{
    // 型号 3：极柱正面Al
    // 测试流程：读取原图 -> 读取模板 -> 在原图上匹配 -> 轮廓变换 -> 汇总。
    public partial class MainForm
    {
        // 构建极柱正面Al的模型配置
        private static ModelProfile BuildModel3FrontAlProfile()
        {
            return new ModelProfile
            {
                Id = "3", DisplayName = "极柱正面Al",
                SourceFile = "模板匹配_铆压顶盖__极柱正面Al.hdev",
                TrainImagePath = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/调试图/极柱正面/模板匹配/photo/Main.IMAGE_ID_Line3.jpg",
                TestImageDir = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/调试图/极柱正面/11.20/61#铆压顶盖-极柱正面过检图-29265-1120/0CPTA-783000228426111961003566/photo",
                ModelPath = "D:/modelFiles/template/mydg_frontAl.shm",
                Preprocess = "gray",
                DirectMatchOriginal = true,
                CreateThreshMin = 110, CreateThreshMax = 255, CreateOpenRadius = 0, CreateCloseRadius = 31,
                TestThreshMin = 0, TestThreshMax = 0, TestOpenRadius = 0, TestCloseRadius = 0,
                ThreshMin = 110, ThreshMax = 255,
                SelectFeatures = new string[] { "width" }, SelectMin = new double[] { 1000 }, SelectMax = new double[] { 2000 },
                CloseMode = "rectangle", CloseRadius = 31, CloseRectWidth = 31, CloseRectHeight = 31,
                HasOpening = false, OpenMode = "rectangle", OpenRadius = 0,
                FillUpCreate = false, FillUpTest = false,
                ModelNumLevels = 7, ModelAngleStartDeg = 0, ModelAngleExtentDeg = 360,
                ModelAngleStepAuto = false, ModelAngleStepRad = 0.1277 * Math.PI / 180.0,
                ModelScaleMin = 0.94, ModelScaleMax = 1.06, ModelScaleStepAuto = true,
                ModelOptimizationAuto = true, ModelMetric = "use_polarity",
                ModelContrast = new double[] { 10, 11, 4 }, ModelMinContrast = 3,
                FindAngleStartDeg = 0, FindAngleExtentDeg = 80, FindScaleMin = 0.94, FindScaleMax = 1.06,
                FindMinScore = 0.20, FindNumMatches = 1, FindMaxOverlap = 0.5, FindSubPixel = "least_squares",
                FindNumLevels = "7,1", FindGreediness = 0.75, FindSource = "image", FindScaleImageMult = 0
            };
        }
    }
}
