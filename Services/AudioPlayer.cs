using System;
using System.IO;
using System.Media;

namespace MimoSpeaker.Services
{
    /// <summary>基于 SoundPlayer 的 WAV 播放（异步）。</summary>
    public class AudioPlayer : IDisposable
    {
        private SoundPlayer _player;
        private MemoryStream _stream;

        public void PlayFile(string path)
        {
            Stop();
            if (!File.Exists(path)) throw new FileNotFoundException("找不到音频文件", path);
            PlayBytes(File.ReadAllBytes(path));
        }

        public void PlayBytes(byte[] wav)
        {
            Stop();
            _stream = new MemoryStream(wav, writable: false);
            _player = new SoundPlayer(_stream);
            _player.Load();
            _player.Play();
        }

        public void Stop()
        {
            try { _player?.Stop(); } catch { }
            _player = null;
            try { _stream?.Dispose(); } catch { }
            _stream = null;
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
