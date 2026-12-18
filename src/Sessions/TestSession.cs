// 测试过程的 HALCON 会话状态。
using System;
using System.Collections.Generic;
using System.Drawing;
using HalconDotNet;

namespace HalconMatchingApp
{
    /// <summary>
    /// 测试过程的 HALCON 会话状态。
    /// </summary>
    internal class TestSession : IDisposable
    {
        public string Signature;
        public string BaseSignature;
        public int CompletedSteps;
        public HObject Image, Image1, Image2, Image3;
        public HObject Region, Connected, Selected, Opening, Closing, BinImage, ScaledImage;
        public HObject RoiRegion, ModelContours;
        public HTuple Channels, Width, Height, ModelID, Rows, Columns, Angles, Scales, Scores;
        public PixelData OriginalPixelData;
        public long TotalElapsedMs;
        public List<MatchItem> Matches = new List<MatchItem>();
        public List<List<PointF>> AllContours = new List<List<PointF>>();

        // 初始化会话的签名与基础签名
        public TestSession(string signature, string baseSignature)
        {
            Signature = signature;
            BaseSignature = baseSignature;
        }

        // 释放HObject资源并清空引用
        public void Dispose()
        {
            MainForm.DisposeHObjects(Image, Image1, Image2, Image3, Region, Connected, Selected,
                Opening, Closing, BinImage, ScaledImage, RoiRegion, ModelContours);
            Image = Image1 = Image2 = Image3 = null;
            Region = Connected = Selected = Opening = Closing = BinImage = ScaledImage = RoiRegion = ModelContours = null;
        }
    }
}
