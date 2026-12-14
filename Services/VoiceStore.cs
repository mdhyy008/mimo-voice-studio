using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using MimoSpeaker.Models;

namespace MimoSpeaker.Services
{
    /// <summary>声音库：预置声音（只读，随程序打包） + 用户声音（设计/克隆，存在 data 目录）。</summary>
    public class VoiceStore
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        private readonly List<VoiceProfile> _user = new List<VoiceProfile>();
        private readonly List<VoiceProfile> _presets = new List<VoiceProfile>();

        public VoiceStore()
        {
            Load();
        }

        public IEnumerable<VoiceProfile> Presets => _presets;
        public IEnumerable<VoiceProfile> UserVoices => _user;

        public List<VoiceProfile> All => _presets.Concat(_user).OrderBy(v => v.TypeRank).ToList();

        private void Load()
        {
            _presets.Clear();
            _user.Clear();

            try
            {
                if (File.Exists(AppPaths.PresetsFile))
                {
                    var arr = Json.Deserialize<List<VoiceProfile>>(File.ReadAllText(AppPaths.PresetsFile));
                    if (arr != null)
                    {
                        foreach (var v in arr)
                        {
                            v.Kind = "preset";
                            _presets.Add(v);
                        }
                    }
                }
            }
            catch { /* 预置缺失不致命 */ }

            try
            {
                if (File.Exists(AppPaths.VoicesFile))
                {
                    var arr = Json.Deserialize<List<VoiceProfile>>(File.ReadAllText(AppPaths.VoicesFile));
                    if (arr != null) _user.AddRange(arr);
                }
            }
            catch { }
        }

        public void SaveUser()
        {
            AppPaths.EnsureDirs();
            File.WriteAllText(AppPaths.VoicesFile, Json.Serialize(_user));
        }

        public string SamplePath(VoiceProfile v)
        {
            var dir = v.IsPreset ? AppPaths.PresetsDir : AppPaths.SamplesDir;
            return Path.Combine(dir, v.SampleFile);
        }

        public byte[] ReadSample(VoiceProfile v)
        {
            var path = SamplePath(v);
            if (!File.Exists(path))
                throw new FileNotFoundException("找不到声音样本：" + path);
            return File.ReadAllBytes(path);
        }

        public static string MimeOf(string fileName)
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            if (ext == ".mp3") return "audio/mpeg";
            return "audio/wav";
        }

        public VoiceProfile AddDesigned(string name, string style, string prompt, byte[] wav, string language)
        {
            var id = Guid.NewGuid().ToString("N");
            var file = id + ".wav";
            AppPaths.EnsureDirs();
            File.WriteAllBytes(Path.Combine(AppPaths.SamplesDir, file), wav);

            var v = new VoiceProfile
            {
                Id = id,
                Name = name,
                Style = style,
                Kind = "designed",
                SampleFile = file,
                DesignPrompt = prompt,
                Language = language,
                Created = DateTime.Now
            };
            _user.Add(v);
            SaveUser();
            return v;
        }

        public VoiceProfile AddCloned(string name, string style, string sourcePath, string language)
        {
            var id = Guid.NewGuid().ToString("N");
            var ext = Path.GetExtension(sourcePath);
            if (string.IsNullOrEmpty(ext)) ext = ".wav";
            var file = id + ext.ToLowerInvariant();

            AppPaths.EnsureDirs();
            File.Copy(sourcePath, Path.Combine(AppPaths.SamplesDir, file), true);

            var v = new VoiceProfile
            {
                Id = id,
                Name = name,
                Style = style,
                Kind = "cloned",
                SampleFile = file,
                Language = language,
                Created = DateTime.Now
            };
            _user.Add(v);
            SaveUser();
            return v;
        }

        /// <summary>把用户自建声音（设计/克隆）打包为 .mvoice（zip：voices.json + samples/）。</summary>
        public int ExportUserVoices(string path)
        {
            var list = _user
                .Where(v => v != null && !string.IsNullOrEmpty(v.SampleFile) && File.Exists(SamplePath(v)))
                .ToList();
            if (list.Count == 0) return 0;

            using (var fs = File.Create(path))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                var entry = zip.CreateEntry("voices.json");
                using (var s = entry.Open())
                using (var w = new StreamWriter(s, new UTF8Encoding(false)))
                    w.Write(Json.Serialize(list));

                foreach (var v in list)
                {
                    var se = zip.CreateEntry("samples/" + v.SampleFile);
                    using (var dst = se.Open())
                    using (var src = File.OpenRead(SamplePath(v)))
                        src.CopyTo(dst);
                }
            }
            return list.Count;
        }

        /// <summary>导入 .mvoice 声音库包，样本落到本地 samples，重新分配 ID 避免冲突。</summary>
        public int ImportVoices(string path)
        {
            int added = 0;
            using (var zip = ZipFile.OpenRead(path))
            {
                var manifest = zip.GetEntry("voices.json");
                if (manifest == null) throw new InvalidDataException("不是有效的声音库包。");

                List<VoiceProfile> incoming;
                using (var s = manifest.Open())
                using (var r = new StreamReader(s, Encoding.UTF8))
                    incoming = Json.Deserialize<List<VoiceProfile>>(r.ReadToEnd()) ?? new List<VoiceProfile>();

                AppPaths.EnsureDirs();
                foreach (var v in incoming)
                {
                    if (v == null || v.IsPreset || string.IsNullOrWhiteSpace(v.SampleFile)) continue;
                    var sampleName = Path.GetFileName(v.SampleFile);
                    var sampleEntry = zip.Entries.FirstOrDefault(e =>
                        string.Equals(e.FullName, "samples/" + sampleName, StringComparison.OrdinalIgnoreCase));
                    if (sampleEntry == null) continue;

                    var id = Guid.NewGuid().ToString("N");
                    var ext = Path.GetExtension(sampleName);
                    if (string.IsNullOrEmpty(ext)) ext = ".wav";
                    var file = id + ext.ToLowerInvariant();

                    using (var src = sampleEntry.Open())
                    using (var dst = File.Create(Path.Combine(AppPaths.SamplesDir, file)))
                        src.CopyTo(dst);

                    _user.Add(new VoiceProfile
                    {
                        Id = id,
                        Name = string.IsNullOrWhiteSpace(v.Name) ? "导入声音" : v.Name.Trim(),
                        Kind = string.Equals(v.Kind, "cloned", StringComparison.OrdinalIgnoreCase) ? "cloned" : "designed",
                        SampleFile = file,
                        DesignPrompt = v.DesignPrompt,
                        Language = v.Language,
                        Style = v.Style,
                        Created = v.Created == default(DateTime) ? DateTime.Now : v.Created
                    });
                    added++;
                }
            }

            if (added > 0) SaveUser();
            return added;
        }

        public bool Remove(VoiceProfile v)
        {
            if (v == null || v.IsPreset) return false;
            var idx = _user.FindIndex(x => x.Id == v.Id);
            if (idx < 0) return false;

            try
            {
                var path = SamplePath(v);
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }

            _user.RemoveAt(idx);
            SaveUser();
            return true;
        }
    }
}
