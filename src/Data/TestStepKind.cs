// 测试步骤类型。
using System;

namespace HalconMatchingApp
{
    /// <summary>
    /// 测试步骤类型。
    /// </summary>
    internal enum TestStepKind
    {
        ReadPreprocess,
        ScaleImage,
        Threshold,
        SelectShape,
        RoiSelect,
        CloseRegion,
        OpenRegion,
        FillUp,
        RegionToBin,
        ReadModel,
        FindModel,
        Affine,
        Summary
    }
}
