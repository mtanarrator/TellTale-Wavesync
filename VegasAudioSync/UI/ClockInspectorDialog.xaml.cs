using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using VegasAudioSync.Models;

namespace VegasAudioSync.UI
{
    public partial class ClockInspectorDialog : Window
    {
        private readonly List<DeviceClockRow> _rows;
        private readonly string _plainSummary;

        public ClockInspectorDialog(SyncTaskRequest request)
        {
            InitializeComponent();
            _rows = BuildRows(request, out string headline, out string subSummary, out _plainSummary);
            TxtHeadline.Text = headline;
            TxtSubSummary.Text = subSummary;
            LvDevices.ItemsSource = _rows;
        }

        private void BtnCopy_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(_plainSummary);
                BtnCopy.Content = "Copied!";
            }
            catch { }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private static List<DeviceClockRow> BuildRows(
            SyncTaskRequest request,
            out string headline,
            out string subSummary,
            out string plainSummary)
        {
            var byDevice = new Dictionary<string, List<EventDescriptor>>(StringComparer.OrdinalIgnoreCase);
            if (request?.Tracks != null)
            {
                foreach (var track in request.Tracks)
                {
                    if (track?.Events == null) continue;
                    foreach (var ev in track.Events)
                    {
                        if (ev == null) continue;
                        string key = !string.IsNullOrWhiteSpace(ev.SourceKey)
                            ? ev.SourceKey.Trim()
                            : (!string.IsNullOrWhiteSpace(track.Name) ? track.Name.Trim() : track.TrackId);
                        if (!byDevice.TryGetValue(key, out var list))
                        {
                            list = new List<EventDescriptor>();
                            byDevice[key] = list;
                        }
                        list.Add(ev);
                    }
                }
            }

            var rows = new List<DeviceClockRow>();
            foreach (var kv in byDevice)
            {
                var events = kv.Value;
                string displayName = FriendlyDeviceName(kv.Key);
                var recorded = events.Where(e => e.RecordedTimeSeconds.HasValue && e.RecordedTimeSeconds.Value > 0)
                                     .Select(e => e.RecordedTimeSeconds.Value).OrderBy(x => x).ToList();
                var timecodes = events.Where(e => e.TimecodeSeconds.HasValue && e.TimecodeSeconds.Value >= 0)
                                      .Select(e => e.TimecodeSeconds.Value).OrderBy(x => x).ToList();
                var fileTimes = events.Where(e => e.FileTimeSeconds.HasValue && e.FileTimeSeconds.Value > 0)
                                      .Select(e => e.FileTimeSeconds.Value).OrderBy(x => x).ToList();

                string clockSource;
                string earliestLabel = "—";
                string latestLabel = "—";
                string status;
                Brush statusBrush;
                double? sortEpoch = null;
                double? sortTc = null;

                if (recorded.Count > 0)
                {
                    clockSource = "Recorded date";
                    var firstDt = DateTimeOffset.FromUnixTimeSeconds((long)Math.Round(recorded.First())).ToLocalTime();
                    var lastDt = DateTimeOffset.FromUnixTimeSeconds((long)Math.Round(recorded.Last())).ToLocalTime();
                    earliestLabel = firstDt.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                    latestLabel = lastDt.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                    sortEpoch = recorded.First();

                    double spanSec = recorded.Last() - recorded.First();
                    double totalMedia = events.Sum(e => Math.Max(0, e.TimelineLengthSeconds));
                    if (events.Count >= 3 && spanSec + 120.0 < totalMedia / 1.5)
                    {
                        status = "Compressed / suspicious";
                        statusBrush = new SolidColorBrush(Color.FromRgb(0xE0, 0xA3, 0x4A));
                    }
                    else
                    {
                        status = "Trusted (" + FormatSpan(spanSec) + " span)";
                        statusBrush = new SolidColorBrush(Color.FromRgb(0x5A, 0xD8, 0x8A));
                    }
                }
                else if (timecodes.Count > 0)
                {
                    clockSource = "Timecode";
                    earliestLabel = FormatTimecode(timecodes.First());
                    latestLabel = FormatTimecode(timecodes.Last());
                    sortTc = timecodes.First();
                    status = "Timecode only";
                    statusBrush = new SolidColorBrush(Color.FromRgb(0x6C, 0xC6, 0xFF));
                }
                else if (fileTimes.Count > 0)
                {
                    clockSource = "File modified";
                    var firstDt = DateTimeOffset.FromUnixTimeSeconds((long)Math.Round(fileTimes.First())).ToLocalTime();
                    var lastDt = DateTimeOffset.FromUnixTimeSeconds((long)Math.Round(fileTimes.Last())).ToLocalTime();
                    earliestLabel = firstDt.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                    latestLabel = lastDt.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                    status = "No embedded clock (audio-only)";
                    statusBrush = new SolidColorBrush(Color.FromRgb(0xE0, 0xA3, 0x4A));
                }
                else
                {
                    clockSource = "None";
                    status = "No clock metadata (audio-only)";
                    statusBrush = new SolidColorBrush(Color.FromRgb(0x8B, 0x92, 0xA5));
                }

                rows.Add(new DeviceClockRow
                {
                    DeviceName = displayName,
                    ClipCount = events.Count,
                    ClockSource = clockSource,
                    EarliestLabel = earliestLabel,
                    LatestLabel = latestLabel,
                    Status = status,
                    StatusBrush = statusBrush,
                    SortEpoch = sortEpoch,
                    SortTimecode = sortTc
                });
            }

            rows.Sort((a, b) =>
            {
                if (a.SortEpoch.HasValue && b.SortEpoch.HasValue)
                    return a.SortEpoch.Value.CompareTo(b.SortEpoch.Value);
                if (a.SortEpoch.HasValue) return -1;
                if (b.SortEpoch.HasValue) return 1;
                if (a.SortTimecode.HasValue && b.SortTimecode.HasValue)
                    return a.SortTimecode.Value.CompareTo(b.SortTimecode.Value);
                if (a.SortTimecode.HasValue) return -1;
                if (b.SortTimecode.HasValue) return 1;
                return string.Compare(a.DeviceName, b.DeviceName, StringComparison.OrdinalIgnoreCase);
            });

            var firstEpoch = rows.FirstOrDefault(r => r.SortEpoch.HasValue);
            var untimed = rows.Where(r => !r.SortEpoch.HasValue && !r.SortTimecode.HasValue).Select(r => r.DeviceName).ToList();

            if (firstEpoch != null)
            {
                headline = $"Appears recorded first: {firstEpoch.DeviceName} (earliest {firstEpoch.EarliestLabel} via {firstEpoch.ClockSource})";
            }
            else if (rows.Any(r => r.SortTimecode.HasValue))
            {
                var firstTc = rows.First(r => r.SortTimecode.HasValue);
                headline = $"Earliest timecode: {firstTc.DeviceName} ({firstTc.EarliestLabel}) — no calendar dates found";
            }
            else
            {
                headline = "No embedded camera clocks found — sync will rely on audio matching.";
            }

            subSummary = untimed.Count > 0
                ? $"No embedded clock on: {string.Join(", ", untimed)} (these will align by audio)."
                : "All detected devices have embedded clock or timecode metadata.";

            var sb = new StringBuilder();
            sb.AppendLine(headline);
            sb.AppendLine(subSummary);
            sb.AppendLine();
            foreach (var r in rows)
            {
                sb.AppendLine($"{r.DeviceName} ({r.ClipCount} clips) | {r.ClockSource} | {r.EarliestLabel} -> {r.LatestLabel} | {r.Status}");
            }
            plainSummary = sb.ToString().TrimEnd();

            return rows;
        }

        private static string FriendlyDeviceName(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return "Unknown";
            int pipe = key.IndexOf('|');
            string head = pipe > 0 ? key.Substring(0, pipe) : key;
            return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(head.Replace('_', ' '));
        }

        private static string FormatTimecode(double seconds)
        {
            if (seconds < 0) seconds = 0;
            TimeSpan ts = TimeSpan.FromSeconds(seconds);
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
        }

        private static string FormatSpan(double seconds)
        {
            if (seconds < 60) return $"{Math.Round(seconds)}s";
            TimeSpan ts = TimeSpan.FromSeconds(seconds);
            return ts.TotalHours >= 1
                ? $"{(int)ts.TotalHours}h {ts.Minutes:00}m"
                : $"{(int)ts.TotalMinutes}m";
        }

        public sealed class DeviceClockRow
        {
            public string DeviceName { get; set; }
            public int ClipCount { get; set; }
            public string ClockSource { get; set; }
            public string EarliestLabel { get; set; }
            public string LatestLabel { get; set; }
            public string Status { get; set; }
            public Brush StatusBrush { get; set; }
            public double? SortEpoch { get; set; }
            public double? SortTimecode { get; set; }
        }
    }
}
