using System;
using System.Drawing;

namespace MimoSpeaker
{
    /// <summary>统一的界面缩放系数：按系统 DPI 计算，供对话框手动缩放（规避 DeviceDpi 误报 96）。</summary>
    internal static class UiMetrics
    {
        public static readonly float Scale = Compute();

        private static float Compute()
        {
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    float s = g.DpiX / 96f;
                    if (s < 1f) s = 1f;
                    if (s > 4f) s = 4f;
                    return s;
                }
            }
            catch
            {
                return 1f;
            }
        }
    }
}
