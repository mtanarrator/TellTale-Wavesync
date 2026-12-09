using System;
using System.IO;
using System.Text;

namespace VegasAudioSync.Services
{
    /// <summary>
    /// Daily rolling session log persisted under %LOCALAPPDATA%\TellTale\WaveSync.
    /// Writes identifiers, counts, warnings, and summaries only — never audio or file contents.
    /// </summary>
    public sealed class SessionLogWriter
    {
        public const long DefaultMaxFileBytes = 2L * 1024L * 1024L; // 2 MB
        public const int DefaultRetentionDays = 7;

        private static readonly Lazy<SessionLogWriter> LazyDefault =
            new Lazy<SessionLogWriter>(() => new SessionLogWriter(GetDefaultLogDirectory()));

        public static SessionLogWriter Default => LazyDefault.Value;

        private readonly string _directory;
        private readonly long _maxFileBytes;
        private readonly int _retentionDays;
        private readonly object _sync = new object();
        private string _lastPrunedDay;

        public SessionLogWriter(
            string directory,
            long maxFileBytes = DefaultMaxFileBytes,
            int retentionDays = DefaultRetentionDays)
        {
            _directory = string.IsNullOrWhiteSpace(directory) ? GetDefaultLogDirectory() : directory;
            _maxFileBytes = maxFileBytes > 0 ? maxFileBytes : DefaultMaxFileBytes;
            _retentionDays = retentionDays > 0 ? retentionDays : DefaultRetentionDays;
        }

        public string LogDirectory => _directory;

        public string CurrentLogPath => GetLogPath(DateTime.Now);

        public static string GetDefaultLogDirectory()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(localAppData))
            {
                localAppData = Path.GetTempPath();
            }
            return Path.Combine(localAppData, "TellTale", "WaveSync");
        }

        public string GetLogPath(DateTime localTime)
        {
            return Path.Combine(_directory, "wavesync-" + localTime.ToString("yyyyMMdd") + ".log");
        }

        public void WriteLine(string line)
        {
            if (line == null)
            {
                return;
            }

            DateTime now = DateTime.Now;
            string dayKey = now.ToString("yyyyMMdd");

            lock (_sync)
            {
                try
                {
                    if (!Directory.Exists(_directory))
                    {
                        Directory.CreateDirectory(_directory);
                    }

                    if (!string.Equals(_lastPrunedDay, dayKey, StringComparison.Ordinal))
                    {
                        PruneOldLogs(now.ToUniversalTime());
                        _lastPrunedDay = dayKey;
                    }

                    string path = GetLogPath(now);
                    RotateIfOversized(path);

                    using (var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                    {
                        writer.WriteLine(line);
                    }
                }
                catch
                {
                    // Never allow disk I/O errors to disrupt VEGAS or the sync pipeline.
                }
            }
        }

        private void RotateIfOversized(string path)
        {
            if (!File.Exists(path))
            {
                return;
            }

            var info = new FileInfo(path);
            if (info.Length < _maxFileBytes)
            {
                return;
            }

            string archivePath = Path.Combine(
                _directory,
                Path.GetFileNameWithoutExtension(path) + ".1.log");

            try
            {
                if (File.Exists(archivePath))
                {
                    File.Delete(archivePath);
                }
                File.Move(path, archivePath);
            }
            catch
            {
                // Best-effort rotation.
            }
        }

        private void PruneOldLogs(DateTime utcNow)
        {
            DateTime cutoff = utcNow.AddDays(-_retentionDays);
            try
            {
                foreach (string file in Directory.GetFiles(_directory, "wavesync-*.log"))
                {
                    try
                    {
                        if (File.GetLastWriteTimeUtc(file) < cutoff)
                        {
                            File.Delete(file);
                        }
                    }
                    catch
                    {
                        // Skip locked or inaccessible files.
                    }
                }
            }
            catch
            {
                // Best-effort retention cleanup.
            }
        }
    }
}
