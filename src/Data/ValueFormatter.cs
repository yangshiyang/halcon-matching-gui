// 数值格式化辅助。
using System.Globalization;

namespace HalconMatchingApp
{
    /// <summary>
    /// 统一使用不变区域格式化数值，保证配置签名不受系统区域设置影响。
    /// </summary>
    internal static class ValueFormatter
    {
        /// <summary>以可往返的精度格式化浮点数。</summary>
        public static string Format(double value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }
    }
}
