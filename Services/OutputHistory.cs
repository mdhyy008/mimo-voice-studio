using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MimoSpeaker.Services
{
    /// <summary>生成输出的历史记录：按时间保留最近 N 条，超出清理最早。</summary>
    public static class OutputHistory
    {
        public const int MaxKeep = 50;

        public static IList<FileInfo> Recent(int max = MaxKeep)
        {
            var dir = AppPaths.OutputDir;
            if (!Directory.Exists(dir)) return new List<FileInfo>();
            return new DirectoryInfo(dir).GetFiles("*.wav")
                .OrderByDescending(f => f.LastWriteTime)
                .Take(max)
                .ToList();
        }

        public static void Prune(int max = MaxKeep)
        {
            var dir = AppPaths.OutputDir;
            if (!Directory.Exists(dir)) return;
            var files = new DirectoryInfo(dir).GetFiles("*.wav")
                .OrderByDescending(f => f.LastWriteTime)
                .ToList();
            for (int i = max; i < files.Count; i++)
            {
                try { files[i].Delete(); } catch { }
            }
        }
    }
}
