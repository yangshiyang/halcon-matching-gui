// 主窗体（部分类）：HALCON 与图像处理辅助方法。
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using HalconDotNet;

namespace HalconMatchingApp
{
    public partial class MainForm
    {
        // 将字符串数组转换为 HTuple
        private static HTuple BuildTuple(string[] values)
        {
            if (values == null || values.Length == 0) return new HTuple();
            HTuple t = new HTuple(values[0]);
            for (int i = 1; i < values.Length; i++) t = t.TupleConcat(values[i]);
            return t;
        }

        // 将双精度数组转换为 HTuple
        private static HTuple BuildTuple(double[] values)
        {
            if (values == null || values.Length == 0) return new HTuple();
            HTuple t = new HTuple(values[0]);
            for (int i = 1; i < values.Length; i++) t = t.TupleConcat(values[i]);
            return t;
        }

        // 解析金字塔层数上限，缺省为7
        private static int ParseNumLevelsUpper(string text)
        {
            if (string.IsNullOrEmpty(text)) return 7;
            string first = text.Split(',')[0].Trim();
            int value;
            if (int.TryParse(first, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return value;
            return 7;
        }

        // 生成层数参数并保留原有第二项
        private static string BuildNumLevelsParameter(string profileNumLevels, int upperLimit)
        {
            if (string.IsNullOrEmpty(profileNumLevels)) return upperLimit.ToString(CultureInfo.InvariantCulture);
            string[] parts = profileNumLevels.Split(',');
            if (parts.Length >= 2)
            {
                return upperLimit.ToString(CultureInfo.InvariantCulture) + "," + parts[1].Trim();
            }
            return upperLimit.ToString(CultureInfo.InvariantCulture);
        }

        // 将逗号分隔文本解析为层数 HTuple
        private static HTuple ParseNumLevelsTuple(string text)
        {
            if (string.IsNullOrEmpty(text)) return new HTuple(7);
            string[] parts = text.Split(',');
            HTuple t = new HTuple(int.Parse(parts[0].Trim(), CultureInfo.InvariantCulture));
            for (int i = 1; i < parts.Length; i++)
            {
                t = t.TupleConcat(int.Parse(parts[i].Trim(), CultureInfo.InvariantCulture));
            }
            return t;
        }

        // 确保图像为灰度，必要时转换并标记临时
        private static HObject EnsureGrayImage(HObject image, out bool isTemporary)
        {
            isTemporary = false;
            HTuple chs;
            HOperatorSet.CountChannels(image, out chs);
            int cc = (chs != null && chs.Length > 0) ? chs[0].I : 1;
            if (cc <= 1) return image;
            HObject gray;
            HOperatorSet.Rgb1ToGray(image, out gray);
            isTemporary = true;
            return gray;
        }

        // 统计 HObject 中的对象数量
        private int CountObjects(HObject obj)
        {
            if (obj == null || !obj.IsInitialized()) return 0;
            HTuple count;
            HOperatorSet.CountObj(obj, out count);
            return count.I;
        }

        // 提取单通道图像字节并输出宽高
        private byte[] ExtractSingleChannelBytes(HObject singleChannelImage, out int width, out int height)
        {
            HTuple ptr, type, w, h;
            HOperatorSet.GetImagePointer1(singleChannelImage, out ptr, out type, out w, out h);
            width = w[0].I;
            height = h[0].I;
            byte[] data = new byte[width * height];
            Marshal.Copy(ptr.IP, data, 0, data.Length);
            return data;
        }

        // 提取各通道像素数据并设置颜色标志
        private PixelData ExtractPixelData(HObject channel1, HObject channel2, HObject channel3, bool isColor)
        {
            PixelData data = new PixelData();
            data.IsColor = isColor;
            int w1, h1;
            data.Channel1 = ExtractSingleChannelBytes(channel1, out w1, out h1);
            data.Width = w1;
            data.Height = h1;
            if (isColor)
            {
                int w2, h2, w3, h3;
                data.Channel2 = ExtractSingleChannelBytes(channel2, out w2, out h2);
                data.Channel3 = ExtractSingleChannelBytes(channel3, out w3, out h3);
            }
            return data;
        }

        // 从位图提取单通道像素数据
        private PixelData ExtractSingleChannelPixelData(Bitmap bmp)
        {
            PixelData data = new PixelData();
            data.IsColor = false;
            data.Width = bmp.Width;
            data.Height = bmp.Height;
            byte[] channel = new byte[bmp.Width * bmp.Height];
            if (bmp.PixelFormat == PixelFormat.Format8bppIndexed)
            {
                BitmapData bd8 = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format8bppIndexed);
                try
                {
                    int stride8 = bd8.Stride;
                    if (stride8 == bmp.Width)
                    {
                        Marshal.Copy(bd8.Scan0, channel, 0, channel.Length);
                    }
                    else
                    {
                        for (int y = 0; y < bmp.Height; y++)
                        {
                            Marshal.Copy(IntPtr.Add(bd8.Scan0, y * stride8), channel, y * bmp.Width, bmp.Width);
                        }
                    }
                }
                finally
                {
                    bmp.UnlockBits(bd8);
                }
                data.Channel1 = channel;
                return data;
            }
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                int absStride = Math.Abs(bd.Stride);
                byte[] row = new byte[absStride];
                for (int y = 0; y < bmp.Height; y++)
                {
                    Marshal.Copy(IntPtr.Add(bd.Scan0, y * bd.Stride), row, 0, absStride);
                    int dstRow = y * bmp.Width;
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        channel[dstRow + x] = row[x * 3];
                    }
                }
            }
            finally
            {
                bmp.UnlockBits(bd);
            }
            data.Channel1 = channel;
            return data;
        }

        // 批量释放 HObject 资源
        internal static void DisposeHObjects(params HObject[] objects)
        {
            if (objects == null) return;
            foreach (HObject obj in objects)
            {
                if (obj != null) obj.Dispose();
            }
        }
    }
}
