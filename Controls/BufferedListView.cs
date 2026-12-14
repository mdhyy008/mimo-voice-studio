using System.Windows.Forms;

namespace MimoSpeaker.Controls
{
    /// <summary>开启双缓冲的 ListView，自绘滚动时不闪烁。</summary>
    public class BufferedListView : ListView
    {
        public BufferedListView()
        {
            DoubleBuffered = true;
        }
    }
}
