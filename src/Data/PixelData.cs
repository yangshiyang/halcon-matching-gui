// 图像像素缓存，用于取色显示。
using System;

namespace HalconMatchingApp
{
    /// <summary>
    /// 图像像素缓存，用于取色显示。
    /// </summary>
    internal class PixelData
    {
        public int Width;
        public int Height;
        public bool IsColor;
        public byte[] Channel1;
        public byte[] Channel2;
        public byte[] Channel3;
    }
}
