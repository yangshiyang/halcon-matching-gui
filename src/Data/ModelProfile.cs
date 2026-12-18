// 单个型号的配置：参数、路径与匹配选项。
using System;

namespace HalconMatchingApp
{
    /// <summary>
    /// 单个型号的配置：参数、路径与匹配选项。
    /// </summary>
    internal class ModelProfile
    {
        public string Id;
        public string DisplayName;
        public string SourceFile;
        public string TrainImagePath;
        public string TestImageDir;
        public string ModelPath;
        public string Preprocess;
        public double ThreshMin;
        public double ThreshMax;
        public string[] SelectFeatures;
        public double[] SelectMin;
        public double[] SelectMax;
        public string CloseMode;
        public double CloseRadius;
        public int CloseRectWidth;
        public int CloseRectHeight;
        public bool HasOpening;
        public string OpenMode;
        public double OpenRadius;
        public int OpenRectWidth;
        public int OpenRectHeight;
        public bool FillUpCreate;
        public bool FillUpTest;
        public int ModelNumLevels;
        public double ModelAngleStartDeg;
        public double ModelAngleExtentDeg;
        public bool ModelAngleStepAuto;
        public double ModelAngleStepRad;
        public double ModelScaleMin;
        public double ModelScaleMax;
        public bool ModelScaleStepAuto;
        public double ModelScaleStep;
        public bool ModelOptimizationAuto;
        public string[] ModelOptimization;
        public string ModelMetric;
        public double[] ModelContrast;
        public int ModelMinContrast;
        public double FindAngleStartDeg;
        public double FindAngleExtentDeg;
        public double FindScaleMin;
        public double FindScaleMax;
        public double FindMinScore;
        public int FindNumMatches;
        public double FindMaxOverlap;
        public string FindSubPixel;
        public string FindNumLevels;
        public double FindGreediness;
        public string FindSource;
        public double FindScaleImageMult;
        public double ScaleImageMult;
        public double ScaleImageAdd;
        public bool DirectMatchOriginal;
        public double CreateThreshMin;
        public double CreateThreshMax;
        public double CreateOpenRadius;
        public double CreateCloseRadius;
        public double TestThreshMin;
        public double TestThreshMax;
        public double TestOpenRadius;
        public double TestCloseRadius;
    }
}
