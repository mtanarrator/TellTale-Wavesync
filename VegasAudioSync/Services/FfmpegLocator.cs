using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace VegasAudioSync.Services
{
    /// <summary>
    /// Finds an FFmpeg binary for the native sync core and provides the
    /// non-WinGet fallbacks used by the setup dialog.
    /// </summary>
    public static class FfmpegLocator
    {
        public sealed class WingetInstallResult
        {
            public bool Success { get; set; }
            public int ExitCode { get; set; }
            public string Output { get; set; } = string.Empty;
        }

        /// <summary>
        /// Returns a full path to ffmpeg.exe, or null when none is available.
        /// A user-selected path (settings) always wins.
        /// </summary>
        public static string Find(string preferredPath = null)
        {
            foreach (string candidate in EnumerateCandidates(preferredPath))
            {
                if (IsFfmpeg(candidate)) return candidate;
            }
            return null;
        }

        /// <summary>
        /// The ffmpeg.exe that ships inside some VEGAS installations
        /// (VEGASCapture), if present. Used as a no-install fallback.
        /// </summary>
        public static string FindVegasBundled()
        {
            foreach (string candidate in EnumerateVegasCandidates())
            {
                if (IsFfmpeg(candidate)) return candidate;
            }
            return null;
        }

        public static bool IsWingetAvailable()
        {
            try
            {
                var startInfo = new ProcessStartInfo("winget", "--version")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (Process process = Process.Start(startInfo))
                {
                    if (process == null) return false;
                    if (!process.WaitForExit(5000))
                    {
                        try { process.Kill(); } catch { }
                        return false;
                    }
                    return process.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public static async Task<WingetInstallResult> InstallWithWingetAsync(Action<string> log)
        {
            var result = new WingetInstallResult { ExitCode = -1 };
            var output = new StringBuilder();
            try
            {
                var startInfo = new ProcessStartInfo(
                    "winget",
                    "install --id Gyan.FFmpeg -e --accept-source-agreements --accept-package-agreements --disable-interactivity")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using (var process = new Process { StartInfo = startInfo })
                {
                    process.OutputDataReceived += (sender, args) =>
                    {
                        if (args.Data == null) return;
                        lock (output) output.AppendLine(args.Data);
                        log?.Invoke(args.Data);
                    };
                    process.ErrorDataReceived += (sender, args) =>
                    {
                        if (args.Data == null) return;
                        lock (output) output.AppendLine(args.Data);
                        log?.Invoke(args.Data);
                    };

                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    await Task.Run(() => process.WaitForExit());
                    result.ExitCode = process.ExitCode;
                    result.Success = process.ExitCode == 0;
                }
            }
            catch (Exception ex)
            {
                lock (output) output.AppendLine(ex.Message);
                result.Success = false;
            }

            result.Output = output.ToString();
            return result;
        }

        private static IEnumerable<string> EnumerateCandidates(string preferredPath)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string candidate in EnumeratePreferred(preferredPath))
            {
                if (!string.IsNullOrEmpty(candidate) && seen.Add(candidate)) yield return candidate;
            }

            string baseDirectory = null;
            try { baseDirectory = AppDomain.CurrentDomain.BaseDirectory; } catch { }
            foreach (string candidate in FromDirectory(baseDirectory))
            {
                if (seen.Add(candidate)) yield return candidate;
            }

            foreach (string candidate in EnumerateVegasCandidates())
            {
                if (seen.Add(candidate)) yield return candidate;
            }

            string[] direct =
            {
                @"C:\ffmpeg\bin\ffmpeg.exe",
                @"C:\Program Files\ffmpeg\bin\ffmpeg.exe",
                @"C:\Program Files (x86)\ffmpeg\bin\ffmpeg.exe",
                @"C:\ProgramData\chocolatey\bin\ffmpeg.exe"
            };
            foreach (string candidate in direct)
            {
                if (seen.Add(candidate)) yield return candidate;
            }

            string userProfile = null;
            try { userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } catch { }
            if (!string.IsNullOrEmpty(userProfile))
            {
                string scoop = Path.Combine(userProfile, "scoop", "shims", "ffmpeg.exe");
                if (seen.Add(scoop)) yield return scoop;
            }

            string localAppData = null;
            try { localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } catch { }
            if (!string.IsNullOrEmpty(localAppData))
            {
                string wingetRoot = Path.Combine(localAppData, "Microsoft", "WinGet", "Packages");
                foreach (string candidate in SearchDirectoryBounded(wingetRoot, "ffmpeg.exe", 6, 4000))
                {
                    if (seen.Add(candidate)) yield return candidate;
                }
            }

            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (string entry in pathEnv.Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(entry)) continue;
                string trimmed = entry.Trim().Trim('"');
                string candidate;
                try { candidate = Path.Combine(trimmed, "ffmpeg.exe"); }
                catch { continue; }
                if (seen.Add(candidate)) yield return candidate;
            }
        }

        private static IEnumerable<string> EnumeratePreferred(string preferredPath)
        {
            if (string.IsNullOrWhiteSpace(preferredPath)) yield break;
            string trimmed = preferredPath.Trim().Trim('"');
            string candidate = null;
            try
            {
                if (File.Exists(trimmed)) candidate = trimmed;
                else if (Directory.Exists(trimmed)) candidate = Path.Combine(trimmed, "ffmpeg.exe");
            }
            catch { }

            if (!string.IsNullOrEmpty(candidate)) yield return candidate;
        }

        private static IEnumerable<string> EnumerateVegasCandidates()
        {
            string processDirectory = null;
            try
            {
                string executable = Process.GetCurrentProcess().MainModule?.FileName;
                if (!string.IsNullOrEmpty(executable)) processDirectory = Path.GetDirectoryName(executable);
            }
            catch { }

            foreach (string candidate in FromDirectory(processDirectory)) yield return candidate;

            string[] roots =
            {
                @"C:\Program Files\VEGAS",
                @"C:\Program Files\BorisFX",
                @"C:\Program Files (x86)\VEGAS"
            };
            foreach (string root in roots)
            {
                string[] directories;
                try
                {
                    if (!Directory.Exists(root)) continue;
                    directories = Directory.GetDirectories(root);
                }
                catch { continue; }

                foreach (string directory in directories)
                {
                    string leaf;
                    try { leaf = Path.GetFileName(directory); }
                    catch { continue; }
                    if (leaf.IndexOf("vegas", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    foreach (string candidate in FromDirectory(directory)) yield return candidate;
                }
            }
        }

        private static IEnumerable<string> FromDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory)) yield break;
            yield return Path.Combine(directory, "ffmpeg.exe");
            yield return Path.Combine(directory, "VEGASCapture", "ffmpeg.exe");
        }

        private static IEnumerable<string> SearchDirectoryBounded(string root, string fileName, int maxDepth, int maxEntries)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) yield break;

            var pending = new Queue<Tuple<string, int>>();
            pending.Enqueue(Tuple.Create(root, 0));
            int seen = 0;

            while (pending.Count > 0 && seen < maxEntries)
            {
                Tuple<string, int> current = pending.Dequeue();
                string directory = current.Item1;
                int depth = current.Item2;

                string[] files;
                try { files = Directory.GetFiles(directory, fileName, SearchOption.TopDirectoryOnly); }
                catch { files = Array.Empty<string>(); }

                foreach (string file in files)
                {
                    seen++;
                    yield return file;
                    if (seen >= maxEntries) yield break;
                }

                if (depth >= maxDepth) continue;
                string[] children;
                try { children = Directory.GetDirectories(directory); }
                catch { continue; }
                foreach (string child in children)
                {
                    pending.Enqueue(Tuple.Create(child, depth + 1));
                }
            }
        }

        private static bool IsFfmpeg(string path)
        {
            try
            {
                return !string.IsNullOrWhiteSpace(path)
                    && string.Equals(Path.GetFileName(path), "ffmpeg.exe", StringComparison.OrdinalIgnoreCase)
                    && File.Exists(path);
            }
            catch
            {
                return false;
            }
        }
    }
}
