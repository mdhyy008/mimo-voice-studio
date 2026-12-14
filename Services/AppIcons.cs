using System.Drawing;
using System.IO;
using System.Reflection;

namespace MimoSpeaker
{
    /// <summary>统一取内嵌的多尺寸应用图标，供主窗体与各对话框标题栏使用。</summary>
    internal static class AppIcons
    {
        private static Icon _app;

        public static Icon App
        {
            get
            {
                if (_app == null)
                {
                    try
                    {
                        using (Stream s = Assembly.GetExecutingAssembly()
                            .GetManifestResourceStream("MimoSpeaker.app.ico"))
                        {
                            if (s != null) _app = new Icon(s);
                        }
                    }
                    catch { }
                }
                return _app;
            }
        }
    }
}
