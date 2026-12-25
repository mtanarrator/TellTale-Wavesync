using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;

namespace VegasAudioSync.UI
{
    public partial class HelpGuideDialog : Window
    {
        public HelpGuideDialog()
        {
            InitializeComponent();
            try
            {
                var helper = new WindowInteropHelper(this);
                helper.Owner = Process.GetCurrentProcess().MainWindowHandle;
            }
            catch { }
        }
    }
}
