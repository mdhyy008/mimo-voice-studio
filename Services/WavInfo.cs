using System;
using System.IO;

namespace MimoSpeaker.Services
{
    /// <summary>从 WAV 文件头部读取时长，用于命名与展示。</summary>
    public static class WavInfo
    {
        public static TimeSpan? Duration(string path)
        {
            try
            {
                using (var fs = File.OpenRead(path))
                using (var br = new BinaryReader(fs))
                {
                    if (fs.Length < 44) return null;
                    if (br.ReadUInt32() != 0x46464952) return null; // "RIFF"
                    br.ReadUInt32();
                    if (br.ReadUInt32() != 0x45564157) return null; // "WAVE"

                    int byteRate = 0;
                    long dataLen = 0;
                    while (fs.Position + 8 <= fs.Length)
                    {
                        uint id = br.ReadUInt32();
                        uint size = br.ReadUInt32();
                        long next = fs.Position + size + (size & 1);

                        if (id == 0x20746D66) // "fmt "
                        {
                            br.ReadUInt16(); // format
                            br.ReadUInt16(); // channels
                            br.ReadUInt32(); // sample rate
                            byteRate = br.ReadInt32();
                        }
                        else if (id == 0x61746164) // "data"
                        {
                            dataLen = Math.Min(size, fs.Length - fs.Position);
                            break;
                        }

                        if (next <= fs.Position) break;
                        fs.Position = next;
                    }

                    if (byteRate <= 0 || dataLen <= 0) return null;
                    return TimeSpan.FromSeconds((double)dataLen / byteRate);
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
