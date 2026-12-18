// 结果表格行与图片路径的对应信息。
using System;
using System.Collections.Generic;

namespace HalconMatchingApp
{
    /// <summary>
    /// 结果表格行与图片路径的对应信息。
    /// </summary>
    internal class ResultRowInfo
    {
        public string ImagePath;
        public string ModelPath;
        public List<MatchItem> Matches;
    }
}
