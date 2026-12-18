// 单步执行结果。
using System;
using System.Collections.Generic;
using System.Drawing;

namespace HalconMatchingApp
{
    /// <summary>
    /// 单步执行结果。
    /// </summary>
    internal class StepResult
    {
        public Bitmap Bitmap;
        public string Title;
        public string Log;
        public bool Completed;
        public List<MatchItem> Matches;
        public PixelData PixelData;
    }
}
