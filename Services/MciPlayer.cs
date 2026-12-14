using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MimoSpeaker.Services
{
    /// <summary>基于 Windows MCI（winmm）的音频播放器，可查询播放位置与总时长，支持定位。</summary>
    public class MciPlayer : IDisposable
    {
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern int mciSendString(string command, StringBuilder returnString, int returnLength, IntPtr hwndCallback);

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern bool mciGetErrorString(int errorCode, StringBuilder errorText, int errorTextLength);

        private readonly string _alias = "mp" + Guid.NewGuid().ToString("N").Substring(0, 8);

        public bool IsOpened { get; private set; }
        public int LengthMs { get; private set; }

        public void Open(string path)
        {
            Close();
            if (!File.Exists(path)) throw new FileNotFoundException("找不到音频文件", path);

            var type = Path.GetExtension(path).ToLowerInvariant() == ".mp3" ? "mpegvideo" : "waveaudio";
            Send("open \"" + path + "\" type " + type + " alias " + _alias);
            IsOpened = true;

            Send("set " + _alias + " time format milliseconds");
            LengthMs = Math.Max(0, QueryInt("status " + _alias + " length"));
        }

        public void Play()
        {
            if (!IsOpened) return;
            Send("play " + _alias);
        }

        public void Pause()
        {
            if (!IsOpened) return;
            try { Send("pause " + _alias); } catch { }
        }

        public void Resume()
        {
            if (!IsOpened) return;
            try { Send("resume " + _alias); } catch { }
        }

        public void Stop()
        {
            if (!IsOpened) return;
            try { Send("stop " + _alias); } catch { }
        }

        /// <summary>跳转到指定毫秒（调用前最好先 Stop）。</summary>
        public void Seek(int ms)
        {
            if (!IsOpened) return;
            if (ms < 0) ms = 0;
            if (LengthMs > 0 && ms > LengthMs) ms = LengthMs;
            Send("seek " + _alias + " to " + ms);
        }

        public int PositionMs => IsOpened ? Math.Max(0, QueryInt("status " + _alias + " position")) : 0;

        public string Mode => IsOpened ? Query("status " + _alias + " mode").Trim() : "closed";

        public void Close()
        {
            if (!IsOpened) return;
            try { mciSendString("close " + _alias, null, 0, IntPtr.Zero); } catch { }
            IsOpened = false;
            LengthMs = 0;
        }

        public void Dispose() => Close();

        private void Send(string command)
        {
            int err = mciSendString(command, null, 0, IntPtr.Zero);
            if (err != 0) throw new InvalidOperationException(Describe(err));
        }

        private string Query(string command)
        {
            var sb = new StringBuilder(256);
            int err = mciSendString(command, sb, sb.Capacity, IntPtr.Zero);
            if (err != 0) throw new InvalidOperationException(Describe(err));
            return sb.ToString();
        }

        private int QueryInt(string command)
        {
            int value;
            return int.TryParse(Query(command).Trim(), out value) ? value : 0;
        }

        private static string Describe(int errorCode)
        {
            var sb = new StringBuilder(256);
            mciGetErrorString(errorCode, sb, sb.Capacity);
            return "音频播放错误：" + sb;
        }
    }
}
