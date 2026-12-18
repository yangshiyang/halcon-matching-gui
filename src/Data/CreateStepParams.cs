// 创建模板步骤的输入参数。
using System;
using System.Globalization;

namespace HalconMatchingApp
{
    /// <summary>
    /// 创建模板步骤的输入参数。
    /// </summary>
    internal class CreateStepParams
    {
        public string TrainImagePath;
        public string ModelPath;
        public double ThreshMin;
        public double ThreshMax;
        public double OpenRadius;
        public double CloseRadius;
        public double Row1;
        public double Col1;
        public double Row2;
        public double Col2;
        public string ProfileId;
        public int ModelNumLevels;
        public double ModelAngleStartDeg;
        public double ModelAngleExtentDeg;
        public double ModelScaleMin;
        public double ModelScaleMax;
        public string ModelMetric;
        // 拼接全部参数生成签名字符串
        public string Signature()
        {
            return string.Join("|", new string[]
            {
                "C", TrainImagePath ?? "", ModelPath ?? "", ProfileId ?? "",
                ValueFormatter.Format(ThreshMin), ValueFormatter.Format(ThreshMax), ValueFormatter.Format(OpenRadius), ValueFormatter.Format(CloseRadius),
                ValueFormatter.Format(Row1), ValueFormatter.Format(Col1), ValueFormatter.Format(Row2), ValueFormatter.Format(Col2),
                ModelNumLevels.ToString(CultureInfo.InvariantCulture),
                ValueFormatter.Format(ModelAngleStartDeg), ValueFormatter.Format(ModelAngleExtentDeg), ValueFormatter.Format(ModelScaleMin), ValueFormatter.Format(ModelScaleMax), ModelMetric ?? ""
            });
        }
        // 拼接不含ROI的参数签名
        public string SignatureWithoutRoi()
        {
            return string.Join("|", new string[]
            {
                "CB", TrainImagePath ?? "", ModelPath ?? "", ProfileId ?? "",
                ValueFormatter.Format(ThreshMin), ValueFormatter.Format(ThreshMax), ValueFormatter.Format(OpenRadius), ValueFormatter.Format(CloseRadius),
                ModelNumLevels.ToString(CultureInfo.InvariantCulture),
                ValueFormatter.Format(ModelAngleStartDeg), ValueFormatter.Format(ModelAngleExtentDeg), ValueFormatter.Format(ModelScaleMin), ValueFormatter.Format(ModelScaleMax), ModelMetric ?? ""
            });
        }
    }
}
