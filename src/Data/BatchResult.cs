// 批量匹配的汇总结果。
using System;
using System.Collections.Generic;
using System.Drawing;

namespace HalconMatchingApp
{
    /// <summary>
    /// 批量匹配的汇总结果。
    /// </summary>
    internal class BatchResult
    {
        public Bitmap Bitmap;
        public List<MatchItem> Matches;
        public long ElapsedMs;
        public PixelData PixelData;
    }
}
