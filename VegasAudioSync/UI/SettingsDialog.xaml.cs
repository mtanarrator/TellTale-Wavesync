using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;

namespace VegasAudioSync.UI
{
    public partial class SettingsDialog : Window
    {
        public string TempFolderPath { get; private set; }
        public bool SuppressNativeAudioWarning { get; private set; }

        public SettingsDialog(UserSettings current)
        {
            InitializeComponent();

            TxtTempFolder.Text = current != null && !string.IsNullOrWhiteSpace(current.TempFolderPath)
                ? current.TempFolderPath
                : string.Empty;
            TxtDefaultHint.Text = "Default: " + Path.GetTempPath();
            ChkShowDiskWarning.IsChecked = current == null || !current.SuppressNativeAudioWarning;

            try
            {
                var helper = new WindowInteropHelper(this);
                helper.Owner = Process.GetCurrentProcess().MainWindowHandle;
            }
            catch { }
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "Select a folder for WaveSync temporary WAV files";
                dlg.ShowNewFolderButton = true;
                if (!string.IsNullOrWhiteSpace(TxtTempFolder.Text) && Directory.Exists(TxtTempFolder.Text))
                    dlg.SelectedPath = TxtTempFolder.Text;

                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                {
                    TxtTempFolder.Text = dlg.SelectedPath;
                }
            }
        }

        private void BtnResetTemp_Click(object sender, RoutedEventArgs e)
        {
            TxtTempFolder.Text = string.Empty;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            string raw = (TxtTempFolder.Text ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(raw))
            {
                try
                {
                    if (!Directory.Exists(raw))
                        Directory.CreateDirectory(raw);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        this,
                        $"Could not access folder:\n{raw}\n\n{ex.Message}",
                        "Invalid Temp Folder",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }
            }

            TempFolderPath = string.IsNullOrEmpty(raw) ? null : raw;
            SuppressNativeAudioWarning = ChkShowDiskWarning.IsChecked != true;
            DialogResult = true;
        }
    }
}
