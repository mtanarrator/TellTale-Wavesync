using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ScriptPortal.Vegas;
using VegasAudioSync.Models;

namespace VegasAudioSync.Services
{
    /// <summary>
    /// Hybrid VEGAS-native audio renderer for projects up to 12 hours of total audio.
    /// Renders each analyzed clip's audio through VEGAS Pro's own decoder to a temporary
    /// WAV in %TEMP% so the Rust sync engine sees the exact waveform VEGAS plays back
    /// (eliminating OBS/AAC/muxer priming mismatches). Temp files are always deleted
    /// when the returned <see cref="NativeAudioSession"/> is disposed.
    /// </summary>
    public static class VegasNativeAudioService
    {
        /// <summary>Maximum total audio duration (12 hours) eligible for native VEGAS rendering.</summary>
        public const double MaxTotalDurationSeconds = 12.0 * 3600.0;

        public sealed class NativeAudioSession : IDisposable
        {
            public string TempDirectory { get; }
            public int RenderedCount { get; set; }
            public bool UsedNativeAudio { get; set; }
            private bool _disposed;

            public NativeAudioSession(string tempDirectory)
            {
                TempDirectory = tempDirectory;
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                if (string.IsNullOrEmpty(TempDirectory)) return;

                try
                {
                    if (Directory.Exists(TempDirectory))
                        Directory.Delete(TempDirectory, true);
                }
                catch
                {
                    // Best-effort cleanup; OS temp cleaner handles any locked stragglers.
                }
            }
        }

        public static double ComputeTotalDurationSeconds(SyncTaskRequest request)
        {
            if (request == null || request.Tracks == null) return 0.0;
            double total = 0.0;
            foreach (var track in request.Tracks)
            {
                if (track == null || track.Events == null) continue;
                foreach (var ev in track.Events)
                {
                    if (ev == null) continue;
                    if (ev.TimelineLengthSeconds > 0.0 && !double.IsNaN(ev.TimelineLengthSeconds))
                        total += ev.TimelineLengthSeconds;
                }
            }
            return total;
        }

        /// <summary>
        /// Estimates temporary disk space required in bytes for rendering the request's
        /// audio events through VEGAS Pro.
        /// </summary>
        public static long EstimateRequiredBytes(Vegas vegas, SyncTaskRequest request)
        {
            double totalSec = ComputeTotalDurationSeconds(request);
            if (totalSec <= 0.0) return 0;

            int bytesPerSec = 96_000; // 48 kHz * 16-bit * mono
            RenderTemplate tpl = vegas != null ? FindWaveTemplate(vegas) : null;
            if (tpl != null && tpl.AudioSampleRate > 0 && tpl.AudioBitsPerSample > 0 && tpl.AudioChannelCount > 0)
            {
                bytesPerSec = (int)(tpl.AudioSampleRate * (tpl.AudioBitsPerSample / 8) * tpl.AudioChannelCount);
            }

            return (long)Math.Ceiling(totalSec * bytesPerSec) + 65_536;
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 1024L * 1024L)
                return string.Format(CultureInfo.InvariantCulture, "{0:F0} KB", Math.Max(1.0, bytes / 1024.0));
            if (bytes < 1024L * 1024L * 1024L)
                return string.Format(CultureInfo.InvariantCulture, "{0:F1} MB", bytes / (1024.0 * 1024.0));
            return string.Format(CultureInfo.InvariantCulture, "{0:F2} GB", bytes / (1024.0 * 1024.0 * 1024.0));
        }

        public static string FormatDuration(double seconds)
        {
            var ts = TimeSpan.FromSeconds(Math.Max(0.0, seconds));
            if (ts.TotalHours >= 1.0)
                return string.Format(CultureInfo.InvariantCulture, "{0}h {1:D2}m", (int)ts.TotalHours, ts.Minutes);
            if (ts.TotalMinutes >= 1.0)
                return string.Format(CultureInfo.InvariantCulture, "{0}m {1:D2}s", ts.Minutes, ts.Seconds);
            return string.Format(CultureInfo.InvariantCulture, "{0:F0}s", ts.TotalSeconds);
        }

        /// <summary>
        /// Renders each event in <paramref name="request"/> through VEGAS Pro to a temp WAV
        /// and rewrites the request's <see cref="EventDescriptor"/> file paths to point at
        /// those WAVs. Must be called on the VEGAS UI thread.
        /// </summary>
        public static string ResolveTempBaseDirectory(string customTempFolder)
        {
            if (!string.IsNullOrWhiteSpace(customTempFolder))
            {
                try
                {
                    string trimmed = customTempFolder.Trim();
                    if (!Directory.Exists(trimmed))
                        Directory.CreateDirectory(trimmed);
                    return trimmed;
                }
                catch
                {
                    // Fall back to system %TEMP% if custom path is invalid/unwritable.
                }
            }
            return Path.GetTempPath();
        }

        public static NativeAudioSession PrepareNativeAudio(
            Vegas vegas,
            SyncTaskRequest request,
            Action<string> logCallback = null,
            Func<bool> shouldCancel = null,
            string customTempFolder = null)
        {
            if (vegas == null || vegas.Project == null || request == null || request.Tracks == null)
                return new NativeAudioSession(null);

            RenderTemplate wavTemplate = FindWaveTemplate(vegas);
            if (wavTemplate == null)
            {
                logCallback?.Invoke("Native VEGAS audio: Wave (Microsoft) render template not found; falling back to FFmpeg.");
                return new NativeAudioSession(null);
            }

            string baseDir = ResolveTempBaseDirectory(customTempFolder);
            string tempDir = Path.Combine(
                baseDir,
                "WaveSyncNative_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tempDir);
            var session = new NativeAudioSession(tempDir);

            // Map persistent VEGAS EventID -> live TrackEvent.
            var liveEvents = new Dictionary<long, TrackEvent>();
            var audioTracks = new List<Track>();
            var savedMutes = new List<Tuple<Track, bool>>();
            var savedSolos = new List<Tuple<Track, bool>>();

            foreach (Track t in vegas.Project.Tracks)
            {
                if (t == null) continue;
                if (t.IsAudio())
                {
                    audioTracks.Add(t);
                    savedMutes.Add(Tuple.Create(t, t.Mute));
                    savedSolos.Add(Tuple.Create(t, t.Solo));
                }
                foreach (TrackEvent ev in t.Events)
                {
                    if (ev != null) liveEvents[ev.EventID] = ev;
                }
            }

            int totalEvents = 0;
            // Group events by live AudioTrack so we render 1 WAV per contiguous track span
            // instead of 1 WAV per clip (e.g. 4 renders instead of 66 on a wedding project).
            var byTrack = new Dictionary<Track, List<Tuple<EventDescriptor, TrackEvent>>>();
            foreach (var tr in request.Tracks)
            {
                if (tr == null || tr.Events == null) continue;
                foreach (var desc in tr.Events)
                {
                    totalEvents++;
                    if (desc == null || desc.VegasEventId == 0) continue;

                    TrackEvent liveEv;
                    if (!liveEvents.TryGetValue(desc.VegasEventId, out liveEv) || liveEv == null || liveEv.Track == null)
                        continue;
                    if (!liveEv.Track.IsAudio()) continue;
                    if (liveEv.Length.ToMilliseconds() < 50.0) continue;

                    List<Tuple<EventDescriptor, TrackEvent>> list;
                    if (!byTrack.TryGetValue(liveEv.Track, out list))
                    {
                        list = new List<Tuple<EventDescriptor, TrackEvent>>();
                        byTrack[liveEv.Track] = list;
                    }
                    list.Add(Tuple.Create(desc, liveEv));
                }
            }

            const double MaxGapToMergeSeconds = 60.0;
            int renderedClips = 0;
            int renderPasses = 0;
            try
            {
                foreach (var kv in byTrack)
                {
                    Track track = kv.Key;
                    var items = kv.Value;
                    items.Sort((a, b) => a.Item2.Start.CompareTo(b.Item2.Start));

                    // Isolate this track once for all spans on it.
                    using (var muteUndo = new UndoBlock("WaveSync Native Audio Isolate"))
                    {
                        foreach (Track at in audioTracks)
                        {
                            at.Mute = (at != track);
                            at.Solo = false;
                        }
                        vegas.UpdateUI();
                    }

                    // Partition into contiguous non-overlapping spans (splitting at gaps > 60s
                    // or pre-existing overlaps on the same track).
                    int i = 0;
                    while (i < items.Count)
                    {
                        if (shouldCancel != null && shouldCancel())
                            throw new OperationCanceledException("Native VEGAS audio render cancelled.");

                        double spanStartSec = items[i].Item2.Start.ToMilliseconds() / 1000.0;
                        double spanEndSec = items[i].Item2.End.ToMilliseconds() / 1000.0;
                        int j = i + 1;
                        while (j < items.Count)
                        {
                            double nextStart = items[j].Item2.Start.ToMilliseconds() / 1000.0;
                            double nextEnd = items[j].Item2.End.ToMilliseconds() / 1000.0;
                            double gap = nextStart - spanEndSec;
                            // Split if overlapping (gap < -0.005s) or huge empty gap (> 60s)
                            if (gap < -0.005 || gap > MaxGapToMergeSeconds)
                                break;
                            if (nextEnd > spanEndSec) spanEndSec = nextEnd;
                            j++;
                        }

                        Timecode renderStart = Timecode.FromMilliseconds(spanStartSec * 1000.0);
                        Timecode renderLen = Timecode.FromMilliseconds(Math.Max(50.0, (spanEndSec - spanStartSec) * 1000.0));
                        string wavPath = Path.Combine(tempDir, $"trk_{renderPasses:D3}.wav");
                        renderPasses++;

                        RenderStatus status = vegas.Render(wavPath, wavTemplate, renderStart, renderLen);
                        if (status == RenderStatus.Canceled)
                            throw new OperationCanceledException("Native VEGAS audio render cancelled.");

                        if (status == RenderStatus.Complete && File.Exists(wavPath))
                        {
                            if (j - i == 1)
                            {
                                // Single clip in this span: use the rendered WAV directly.
                                var desc = items[i].Item1;
                                desc.FilePath = wavPath;
                                desc.StreamIndex = 0;
                                desc.MediaStartSeconds = 0.0;
                                desc.MediaLengthSeconds = desc.TimelineLengthSeconds;
                                desc.PlaybackRate = 1.0;
                                desc.DecoderOffsetSeconds = 0.0;
                                renderedClips++;
                            }
                            else
                            {
                                // Slice the track WAV into standalone per-clip WAVs by raw PCM byte copy
                                // so every clip has a unique FilePath starting at 0.000s (no shared-file
                                // collision in the global solver and no FFmpeg seeking).
                                int sliced = SliceTrackWav(wavPath, tempDir, items, i, j, spanStartSec, ref renderedClips);
                                try { File.Delete(wavPath); } catch { }
                                if (sliced == 0)
                                {
                                    logCallback?.Invoke($"  Native track WAV slice failed; falling back to FFmpeg for {j - i} clip(s).");
                                }
                            }
                        }
                        else
                        {
                            logCallback?.Invoke($"  Native track render skipped ({status}); using FFmpeg for {j - i} clip(s).");
                        }

                        i = j;
                    }
                }

                session.RenderedCount = renderedClips;
                session.UsedNativeAudio = renderedClips > 0;
                if (renderedClips > 0)
                {
                    logCallback?.Invoke($"Prepared {renderedClips}/{totalEvents} clip(s) via {renderPasses} native VEGAS track render(s) (temp WAVs will be deleted after sync).");
                }
                return session;
            }
            catch
            {
                session.Dispose();
                throw;
            }
            finally
            {
                try
                {
                    using (var restoreUndo = new UndoBlock("WaveSync Native Audio Restore"))
                    {
                        foreach (var pair in savedMutes)
                        {
                            try { pair.Item1.Mute = pair.Item2; } catch { }
                        }
                        foreach (var pair in savedSolos)
                        {
                            try { pair.Item1.Solo = pair.Item2; } catch { }
                        }
                        vegas.UpdateUI();
                    }
                }
                catch { }
            }
        }

        /// <summary>
        /// Splits a standard PCM RIFF WAV rendered for a track span into individual per-clip
        /// WAV files by raw byte offset. Returns the number of clips sliced.
        /// </summary>
        private static int SliceTrackWav(
            string trackWavPath,
            string tempDir,
            List<Tuple<EventDescriptor, TrackEvent>> items,
            int startIndex,
            int endIndex,
            double spanStartSec,
            ref int renderedClips)
        {
            int sliced = 0;
            try
            {
                using (var fs = new FileStream(trackWavPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var br = new BinaryReader(fs))
                {
                    if (fs.Length < 44) return 0;
                    string riff = new string(br.ReadChars(4));
                    br.ReadInt32(); // file size
                    string wave = new string(br.ReadChars(4));
                    if (riff != "RIFF" || wave != "WAVE") return 0;

                    short audioFormat = 0, numChannels = 0, blockAlign = 0, bitsPerSample = 0;
                    int sampleRate = 0, byteRate = 0;
                    long dataOffset = -1;
                    long dataSize = 0;

                    while (fs.Position + 8 <= fs.Length)
                    {
                        string chunkId = new string(br.ReadChars(4));
                        uint chunkSize = br.ReadUInt32();
                        long chunkStart = fs.Position;

                        if (chunkId == "fmt " && chunkSize >= 16)
                        {
                            audioFormat = br.ReadInt16();
                            numChannels = br.ReadInt16();
                            sampleRate = br.ReadInt32();
                            byteRate = br.ReadInt32();
                            blockAlign = br.ReadInt16();
                            bitsPerSample = br.ReadInt16();
                        }
                        else if (chunkId == "data")
                        {
                            dataOffset = chunkStart;
                            dataSize = Math.Min((long)chunkSize, fs.Length - chunkStart);
                            break;
                        }

                        long nextPos = chunkStart + chunkSize + (chunkSize & 1);
                        if (nextPos > fs.Length) break;
                        fs.Position = nextPos;
                    }

                    if (audioFormat != 1 || sampleRate <= 0 || blockAlign <= 0 || dataOffset < 0 || dataSize <= 0)
                        return 0;

                    byte[] copyBuf = new byte[1024 * 1024];
                    for (int k = startIndex; k < endIndex; k++)
                    {
                        var desc = items[k].Item1;
                        var liveEv = items[k].Item2;
                        double relStartSec = Math.Max(0.0, liveEv.Start.ToMilliseconds() / 1000.0 - spanStartSec);
                        double evLenSec = liveEv.Length.ToMilliseconds() / 1000.0;

                        long startByte = (long)Math.Round(relStartSec * sampleRate) * blockAlign;
                        long lenBytes = (long)Math.Round(evLenSec * sampleRate) * blockAlign;
                        if (startByte >= dataSize) continue;
                        if (startByte + lenBytes > dataSize)
                            lenBytes = ((dataSize - startByte) / blockAlign) * blockAlign;
                        if (lenBytes <= 0 || lenBytes > int.MaxValue - 44) continue;

                        string clipPath = Path.Combine(tempDir, $"ev_{renderedClips:D4}.wav");
                        using (var outFs = new FileStream(clipPath, FileMode.Create, FileAccess.Write, FileShare.None))
                        using (var bw = new BinaryWriter(outFs))
                        {
                            int dataLen = (int)lenBytes;
                            bw.Write(new[] { 'R', 'I', 'F', 'F' });
                            bw.Write(36 + dataLen);
                            bw.Write(new[] { 'W', 'A', 'V', 'E' });
                            bw.Write(new[] { 'f', 'm', 't', ' ' });
                            bw.Write(16);
                            bw.Write(audioFormat);
                            bw.Write(numChannels);
                            bw.Write(sampleRate);
                            bw.Write(byteRate);
                            bw.Write(blockAlign);
                            bw.Write(bitsPerSample);
                            bw.Write(new[] { 'd', 'a', 't', 'a' });
                            bw.Write(dataLen);

                            fs.Position = dataOffset + startByte;
                            long remaining = lenBytes;
                            while (remaining > 0)
                            {
                                int toRead = (int)Math.Min(copyBuf.Length, remaining);
                                int read = fs.Read(copyBuf, 0, toRead);
                                if (read <= 0) break;
                                outFs.Write(copyBuf, 0, read);
                                remaining -= read;
                            }
                        }

                        desc.FilePath = clipPath;
                        desc.StreamIndex = 0;
                        desc.MediaStartSeconds = 0.0;
                        desc.MediaLengthSeconds = desc.TimelineLengthSeconds;
                        desc.PlaybackRate = 1.0;
                        desc.DecoderOffsetSeconds = 0.0;
                        renderedClips++;
                        sliced++;
                    }
                }
            }
            catch
            {
                // Non-fatal: unsliced clips keep their original paths for FFmpeg fallback.
            }

            return sliced;
        }

        private static RenderTemplate FindWaveTemplate(Vegas vegas)
        {
            Renderer waveRenderer = null;
            foreach (Renderer r in vegas.Renderers)
            {
                if (r == null) continue;
                if (r.ClassID == Renderer.CLSID_SfWaveRenderClass)
                {
                    waveRenderer = r;
                    break;
                }
                if (waveRenderer == null
                    && r.FileExtension != null
                    && r.FileExtension.IndexOf(".wav", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    waveRenderer = r;
                }
            }

            if (waveRenderer == null) return null;

            RenderTemplate bestStereo = null;
            RenderTemplate fallback = null;
            foreach (RenderTemplate t in waveRenderer.Templates)
            {
                if (t == null || !t.IsValid()) continue;
                if (fallback == null) fallback = t;
                if (t.AudioSampleRate == 48000 && t.AudioBitsPerSample == 16)
                {
                    if (t.AudioChannelCount == 1) return t;
                    if (bestStereo == null) bestStereo = t;
                }
            }

            return bestStereo ?? fallback;
        }
    }
}
