using System.IO;
using System.Web.Script.Serialization;

namespace MimoSpeaker.Services
{
    public class AppConfig
    {
        public string ApiKey { get; set; }

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(AppPaths.ConfigFile))
                {
                    var text = File.ReadAllText(AppPaths.ConfigFile);
                    var cfg = Json.Deserialize<AppConfig>(text);
                    if (cfg != null && !string.IsNullOrWhiteSpace(cfg.ApiKey))
                        return cfg;
                }
            }
            catch { /* 配置损坏则回退默认 */ }

            return new AppConfig { ApiKey = string.Empty };
        }

        public void Save()
        {
            AppPaths.EnsureDirs();
            File.WriteAllText(AppPaths.ConfigFile, Json.Serialize(this));
        }
    }
}
