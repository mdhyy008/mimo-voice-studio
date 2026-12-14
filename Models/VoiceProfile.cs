using System;

namespace MimoSpeaker.Models
{
    /// <summary>声音档案。Kind: preset 预置音色 / designed 文本设计 / cloned 音频克隆。</summary>
    public class VoiceProfile
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Kind { get; set; }

        // 参考样本文件名（不含目录）。preset 指向 presets 目录，其余指向 data\samples。
        public string SampleFile { get; set; }

        // 文本设计时使用的音色描述。
        public string DesignPrompt { get; set; }

        // 预置音色 ID（如 冰糖 / 茉莉 / Mia）。
        public string PresetVoiceId { get; set; }

        // 风格标签，如「新闻播音」「治愈女声」。
        public string Style { get; set; }

        // zh / en
        public string Language { get; set; }

        public DateTime Created { get; set; }

        public bool IsPreset => string.Equals(Kind, "preset", StringComparison.OrdinalIgnoreCase);

        /// <summary>接口内置音色（如 冰糖 / 茉莉 / 苏打 / 白桦），无自带描述。</summary>
        public bool IsApiPreset => IsPreset && !string.IsNullOrEmpty(PresetVoiceId);

        public string DisplayName => string.IsNullOrWhiteSpace(Style) ? Name : Name + "（" + Style + "）";

        public string KindLabel
        {
            get
            {
                if (IsApiPreset) return "接口内置";
                if (string.Equals(Kind, "preset", StringComparison.OrdinalIgnoreCase)) return "预置";
                if (string.Equals(Kind, "designed", StringComparison.OrdinalIgnoreCase)) return "设计";
                if (string.Equals(Kind, "cloned", StringComparison.OrdinalIgnoreCase)) return "克隆";
                return Kind ?? "";
            }
        }

        /// <summary>列表分组排序：接口内置 → 预置 → 设计 → 克隆。</summary>
        public int TypeRank
        {
            get
            {
                if (IsApiPreset) return 0;
                if (string.Equals(Kind, "preset", StringComparison.OrdinalIgnoreCase)) return 1;
                if (string.Equals(Kind, "designed", StringComparison.OrdinalIgnoreCase)) return 2;
                if (string.Equals(Kind, "cloned", StringComparison.OrdinalIgnoreCase)) return 3;
                return 4;
            }
        }
    }
}
