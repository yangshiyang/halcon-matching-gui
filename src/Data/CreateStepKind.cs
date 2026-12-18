// 创建模板步骤类型。
using System;

namespace HalconMatchingApp
{
    /// <summary>
    /// 创建模板步骤类型。
    /// </summary>
    internal enum CreateStepKind
    {
        ReadPreprocess,
        Threshold,
        SelectShape,
        RoiSelect,
        CloseRegion,
        OpenRegion,
        FillUp,
        RegionToBin,
        ReduceDomain,
        CreateModel
    }
}
