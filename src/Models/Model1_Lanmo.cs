using System;

namespace HalconMatchingApp
{
    // 型号 1：极柱正面Lanmo
    // 测试流程：完整预处理（通道拆分、阈值、区域筛选、闭运算、开运算、fill_up、二值化）后使用 BinImage 匹配。
    public partial class MainForm
    {
        // 构建极柱正面Lanmo模型配置
        private static ModelProfile BuildModel1LanmoProfile()
        {
            return new ModelProfile
            {
                Id = "1", DisplayName = "极柱正面Lanmo",
                SourceFile = "模板匹配_铆压顶盖_极柱正面Lanmo.hdev",
                TrainImagePath = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/调试图/极柱正面/模板匹配/photo/Main.IMAGE_ID_Line2.jpg",
                TestImageDir = "F:/瑞德丰盖板六面检/铆压顶盖/图片/29265/调试图/极柱正面/12.14/49#铆压顶盖-极柱正面蓝膜破损图-29265-1214/蓝膜破损/0CPTA-783000228426121449001697_112046151/photo",
                ModelPath = "D:/modelFiles/template/mydg_frontLanmo.shm",
                Preprocess = "split",
                DirectMatchOriginal = false,
                CreateThreshMin = 0, CreateThreshMax = 135, CreateOpenRadius = 15, CreateCloseRadius = 5,
                TestThreshMin = 0, TestThreshMax = 135, TestOpenRadius = 15, TestCloseRadius = 5,
                ThreshMin = 0, ThreshMax = 135,
                SelectFeatures = new string[] { "area" }, SelectMin = new double[] { 600000 }, SelectMax = new double[] { 1500000 },
                CloseMode = "rectangle", CloseRadius = 5, CloseRectWidth = 5, CloseRectHeight = 5,
                HasOpening = true, OpenMode = "rectangle", OpenRadius = 15, OpenRectWidth = 15, OpenRectHeight = 15,
                FillUpCreate = false, FillUpTest = true,
                ModelNumLevels = 7, ModelAngleStartDeg = 0, ModelAngleExtentDeg = 360,
                ModelAngleStepAuto = false, ModelAngleStepRad = 0.1348 * Math.PI / 180.0,
                ModelScaleMin = 0.92, ModelScaleMax = 1.08, ModelScaleStepAuto = true,
                ModelOptimizationAuto = true, ModelMetric = "ignore_color_polarity",
                ModelContrast = new double[] { 10, 11, 4 }, ModelMinContrast = 3,
                FindAngleStartDeg = 0, FindAngleExtentDeg = 85, FindScaleMin = 0.92, FindScaleMax = 1.08,
                FindMinScore = 0.20, FindNumMatches = 1, FindMaxOverlap = 0.75, FindSubPixel = "least_squares",
                FindNumLevels = "7,1", FindGreediness = 0.75, FindSource = "bin", FindScaleImageMult = 0
            };
        }
    }
}
