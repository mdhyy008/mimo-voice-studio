using System;
using System.IO;
using System.Windows.Forms;

namespace MimoSpeaker.Services
{
    /// <summary>所有数据都落在程序目录下的 data，绝不写系统 C 盘临时区。</summary>
    public static class AppPaths
    {
        public static string BaseDir => Application.StartupPath;

        public static string DataDir => Path.Combine(BaseDir, "data");
        public static string SamplesDir => Path.Combine(DataDir, "samples");
        public static string OutputDir => Path.Combine(DataDir, "output");
        public static string PresetsDir => Path.Combine(BaseDir, "presets");

        public static string ConfigFile => Path.Combine(DataDir, "config.json");
        public static string VoicesFile => Path.Combine(DataDir, "voices.json");
        public static string PresetsFile => Path.Combine(PresetsDir, "presets.json");

        public static void EnsureDirs()
        {
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(SamplesDir);
            Directory.CreateDirectory(OutputDir);
        }
    }
}
