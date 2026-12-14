using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;

namespace VegasAudioSync.UI
{
    public partial class NativeAudioConfirmDialog : Window
    {
        public bool UseNativeAudio { get; private set; }
        public bool DontShowAgain => ChkDontShowAgain.IsChecked == true;

        public NativeAudioConfirmDialog(string estimatedSpace, string durationText, int clipCount)
        {
            InitializeComponent();

            TxtEstimate.Text = $"Estimated temporary space: {estimatedSpace} ({clipCount} clip(s), {durationText} of audio)";

            try
            {
                var helper = new WindowInteropHelper(this);
                helper.Owner = Process.GetCurrentProcess().MainWindowHandle;
            }
            catch
            {
                // Best-effort owner binding
            }
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            UseNativeAudio = true;
            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            UseNativeAudio = false;
            DialogResult = false;
        }
    }
}
