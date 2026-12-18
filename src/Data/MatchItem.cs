// 单个匹配结果。
using System;

namespace HalconMatchingApp
{
    /// <summary>
    /// 单个匹配结果。
    /// </summary>
    internal class MatchItem
    {
        public int Index;
        public double Row;
        public double Col;
        public double AngleRad;
        public double AngleDeg;
        public double Score;
        public double Scale;
    }
}
