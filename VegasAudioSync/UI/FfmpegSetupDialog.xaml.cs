using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using VegasAudioSync.Services;

namespace VegasAudioSync.UI
{
    /// <summary>
    /// Modal setup prompt shown before a sync when FFmpeg is missing. It offers
    /// an automatic WinGet install, the FFmpeg bundled with some VEGAS builds,
    /// a manual file picker, and the official download page.
    /// </summary>
    public partial class FfmpegSetupDialog : Window
    {
        private readonly string _preferredPath;
        private string _vegasBundledPath;
        private bool _wingetAvailable;

        public string SelectedPath { get; private set; }
        public bool ContinueWithoutFfmpeg { get; private set; }

        public FfmpegSetupDialog(string preferredPath = null, bool allowAudioOnly = false)
        {
            InitializeComponent();
            _preferredPath = preferredPath;
            BtnSkip.Visibility = allowAudioOnly ? Visibility.Visible : Visibility.Collapsed;
            Loaded += FfmpegSetupDialog_Loaded;
        }

        private async void FfmpegSetupDialog_Loaded(object sender, RoutedEventArgs e)
        {
            _vegasBundledPath = FfmpegLocator.FindVegasBundled();
            if (!string.IsNullOrEmpty(_vegasBundledPath))
            {
                BtnVegas.Visibility = Visibility.Visible;
            }

            BtnInstall.IsEnabled = false;
            TxtStatus.Text = "Checking for WinGet…";

            _wingetAvailable = await Task.Run(() => FfmpegLocator.IsWingetAvailable());
            BtnInstall.IsEnabled = _wingetAvailable;

            if (_wingetAvailable)
            {
                TxtStatus.Text =
                    "WinGet is available. Click Install automatically; WaveSync will use the installed FFmpeg.\n\n" +
                    "Keep ffprobe.exe next to ffmpeg.exe for the best metadata results.";
            }
            else
            {
                TxtStatus.Text =
                    "WinGet is not available on this PC.\n\n" +
                    "Use Open download page, extract the FFmpeg release build, then click Locate ffmpeg.exe… " +
                    "and select the ffmpeg.exe from its bin folder.";
            }

            if (!string.IsNullOrEmpty(_vegasBundledPath))
            {
                TxtStatus.Text += "\n\nA VEGAS-bundled FFmpeg was found. You can use it without downloading anything.";
            }

            if (!string.IsNullOrEmpty(_preferredPath))
            {
                TxtStatus.Text += "\n\nPreviously selected path (no longer valid): " + _preferredPath;
            }

            if (BtnSkip.Visibility == Visibility.Visible)
            {
                TxtStatus.Text += "\n\nAudio-only project? You can continue without FFmpeg; WAV/MP3 media will use the slower built-in decoder.";
            }
        }

        private async void BtnInstall_Click(object sender, RoutedEventArgs e)
        {
            if (!_wingetAvailable) return;

            SetBusy(true);
            TxtStatus.Text = "Installing FFmpeg with WinGet. This can take a minute…";

            var log = new StringBuilder();
            FfmpegLocator.WingetInstallResult result = await FfmpegLocator.InstallWithWingetAsync(line =>
            {
                lock (log) log.AppendLine(line);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    string text;
                    lock (log) text = log.ToString();
                    TxtStatus.Text = "Installing FFmpeg…\n" + Tail(text, 1500);
                }));
            });

            string found = FfmpegLocator.Find(null);
            if (string.IsNullOrEmpty(found))
            {
                found = FfmpegLocator.FindVegasBundled();
            }

            if (!string.IsNullOrEmpty(found))
            {
                SelectedPath = found;
                DialogResult = true;
                Close();
                return;
            }

            SetBusy(false);
            TxtStatus.Text =
                "WinGet finished, but FFmpeg still wasn't found." +
                (result.Success ? string.Empty : " (exit code " + result.ExitCode + ")") +
                "\n\nUse Open download page, extract the FFmpeg build, then click Locate ffmpeg.exe…\n\n" +
                Tail(result.Output, 1200);
        }

        private void BtnVegas_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_vegasBundledPath)) return;
            SelectedPath = _vegasBundledPath;
            DialogResult = true;
            Close();
        }

        private void BtnLocate_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Select ffmpeg.exe",
                Filter = "ffmpeg.exe|ffmpeg.exe|Executable files (*.exe)|*.exe",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dialog.ShowDialog(this) != true) return;

            string fileName;
            try { fileName = Path.GetFileName(dialog.FileName); }
            catch { fileName = string.Empty; }

            if (!string.Equals(fileName, "ffmpeg.exe", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this,
                    "Please select the file named ffmpeg.exe (not ffprobe.exe or another tool).",
                    "FFmpeg required",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            SelectedPath = dialog.FileName;
            DialogResult = true;
            Close();
        }

        private void BtnDownload_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://www.gyan.dev/ffmpeg/builds/",
                    UseShellExecute = true
                });
            }
            catch
            {
                // The browser is best-effort; the instructions below still work.
            }

            TxtStatus.Text =
                "Download a release build, extract it, then click Locate ffmpeg.exe… and select the ffmpeg.exe inside its bin folder.\n\n" +
                "Only download from gyan.dev or the BtbN FFmpeg-Builds GitHub releases.";
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void BtnSkip_Click(object sender, RoutedEventArgs e)
        {
            ContinueWithoutFfmpeg = true;
            SelectedPath = null;
            DialogResult = true;
            Close();
        }

        private void SetBusy(bool busy)
        {
            BtnInstall.IsEnabled = !busy && _wingetAvailable;
            BtnVegas.IsEnabled = !busy && !string.IsNullOrEmpty(_vegasBundledPath);
            BtnLocate.IsEnabled = !busy;
            BtnDownload.IsEnabled = !busy;
            BtnSkip.IsEnabled = !busy && BtnSkip.Visibility == Visibility.Visible;
            BtnCancel.IsEnabled = !busy;
        }

        private static string Tail(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (text.Length <= maxChars) return text;
            return "…" + text.Substring(text.Length - maxChars);
        }
    }
}
