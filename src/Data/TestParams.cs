// 测试步骤的输入参数。
using System;
using System.Globalization;

namespace HalconMatchingApp
{
    /// <summary>
    /// 测试步骤的输入参数。
    /// </summary>
    internal class TestParams
    {
        public string ImagePath;
        public string ModelPath;
        public double ThreshMin;
        public double ThreshMax;
        public double OpenRadius;
        public double CloseRadius;
        public double ScaleImageMult;
        public double ScaleImageAdd;
        public double Row1;
        public double Col1;
        public double Row2;
        public double Col2;
        public double AngleStartDeg;
        public double AngleExtentDeg;
        public double ScaleMin;
        public double ScaleMax;
        public double MinScore;
        public int NumMatches;
        public double MaxOverlap;
        public string NumLevels;
        public double Greediness;
        public string ProfileId;
        // 生成包含全部参数的签名字符串
        public string Signature()
        {
            return string.Join("|", new string[]
            {
                "T", ImagePath ?? "", ModelPath ?? "", ProfileId ?? "",
                ValueFormatter.Format(ThreshMin), ValueFormatter.Format(ThreshMax), ValueFormatter.Format(OpenRadius), ValueFormatter.Format(CloseRadius),
                ValueFormatter.Format(ScaleImageMult), ValueFormatter.Format(ScaleImageAdd),
                ValueFormatter.Format(Row1), ValueFormatter.Format(Col1), ValueFormatter.Format(Row2), ValueFormatter.Format(Col2),
                ValueFormatter.Format(AngleStartDeg), ValueFormatter.Format(AngleExtentDeg), ValueFormatter.Format(ScaleMin), ValueFormatter.Format(ScaleMax),
                ValueFormatter.Format(MinScore), NumMatches.ToString(CultureInfo.InvariantCulture), ValueFormatter.Format(MaxOverlap),
                NumLevels ?? "", ValueFormatter.Format(Greediness)
            });
        }
        // 生成不含ROI参数的签名字符串
        public string SignatureWithoutRoi()
        {
            return string.Join("|", new string[]
            {
                "TB", ImagePath ?? "", ModelPath ?? "", ProfileId ?? "",
                ValueFormatter.Format(ThreshMin), ValueFormatter.Format(ThreshMax), ValueFormatter.Format(OpenRadius), ValueFormatter.Format(CloseRadius),
                ValueFormatter.Format(ScaleImageMult), ValueFormatter.Format(ScaleImageAdd),
                ValueFormatter.Format(AngleStartDeg), ValueFormatter.Format(AngleExtentDeg), ValueFormatter.Format(ScaleMin), ValueFormatter.Format(ScaleMax),
                ValueFormatter.Format(MinScore), NumMatches.ToString(CultureInfo.InvariantCulture), ValueFormatter.Format(MaxOverlap),
                NumLevels ?? "", ValueFormatter.Format(Greediness)
            });
        }
    }
}
