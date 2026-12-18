// 创建模板过程的 HALCON 会话状态。
using System;
using System.Drawing;
using HalconDotNet;

namespace HalconMatchingApp
{
    /// <summary>
    /// 创建模板过程的 HALCON 会话状态。
    /// </summary>
    internal class CreateSession : IDisposable
    {
        public string Signature;
        public string BaseSignature;
        public int CompletedSteps;
        public HObject Image, Image1, Image2, Image3;
        public HObject Region, Connected, Selected, Opening, Closing, BinImage;
        public HObject RoiRegion, ModelRegion, TemplateImage, ModelContours, TransContours;
        public HTuple Width, Height, ModelID, AreaCenterVal, RefRow, RefCol, HomMat2D;

        // 初始化签名与基础签名字段
        public CreateSession(string signature, string baseSignature)
        {
            Signature = signature;
            BaseSignature = baseSignature;
        }

        // 释放图像与区域等资源并置空
        public void Dispose()
        {
            MainForm.DisposeHObjects(Image, Image1, Image2, Image3, Region, Connected, Selected,
                Opening, Closing, BinImage, RoiRegion, ModelRegion, TemplateImage, ModelContours, TransContours);
            Image = Image1 = Image2 = Image3 = null;
            Region = Connected = Selected = Opening = Closing = BinImage = null;
            RoiRegion = ModelRegion = TemplateImage = ModelContours = TransContours = null;
        }
    }
}
