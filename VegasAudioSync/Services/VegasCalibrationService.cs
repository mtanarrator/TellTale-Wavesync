using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using ScriptPortal.Vegas;
using VegasAudioSync.Interop;
using VegasAudioSync.Models;

namespace VegasAudioSync.Services
{
    /// <summary>
    /// One-time per-VEGAS-version decoder calibration. Measures the exact millisecond
    /// offset between VEGAS Pro's native audio decoders (e.g. so4compoundplug for AAC MP4,
    /// mp3plug2 for MP3) and FFmpeg's decoded PCM, and persists the profile in
    /// %LOCALAPPDATA%\TellTale\WaveSync\calibration.json.
    /// </summary>
    public static class VegasCalibrationService
    {
        private static readonly object SyncRoot = new object();
        private static CalibrationStore _store;
        private static bool _loaded;

        /// <summary>Calibration values smaller than this (ms) are treated as 0.</summary>
        private const double NoiseFloorMs = 1.0;

        /// <summary>Sanity ceiling (ms) so a broken render can never corrupt sync.</summary>
        private const double MaxPlausibleOffsetMs = 250.0;

        public static string CalibrationPath
        {
            get
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(local, "TellTale", "WaveSync", "calibration.json");
            }
        }

        public sealed class CalibrationResult
        {
            public string VegasVersion { get; set; }
            public Dictionary<string, double> CodecOffsetsMs { get; set; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            public List<string> Warnings { get; set; } = new List<string>();
            public bool Succeeded { get; set; }
        }

        /// <summary>
        /// Returns the calibrated host-vs-FFmpeg decoder offset in seconds (t_host - t_ffmpeg)
        /// for the given VEGAS version and ffprobe audio codec name (e.g. "aac", "mp3").
        /// Returns 0.0 for uncompressed PCM/WAV or when no calibration exists for this version.
        /// </summary>
        public static double GetOffsetSeconds(string vegasVersion, string audioCodec)
        {
            return GetOffsetSeconds(vegasVersion, null, audioCodec);
        }

        /// <summary>
        /// Returns the calibrated host-vs-FFmpeg decoder offset in seconds (t_host - t_ffmpeg)
        /// for the given VEGAS version and (videoCodec, audioCodec) pair (e.g. "av1+aac", "h264+aac", "mp3").
        /// Returns 0.0 for uncompressed PCM/WAV or when no calibration exists for this version.
        /// </summary>
        public static double GetOffsetSeconds(string vegasVersion, string videoCodec, string audioCodec)
        {
            if (string.IsNullOrWhiteSpace(vegasVersion) || string.IsNullOrWhiteSpace(audioCodec))
                return 0.0;

            string audio = NormalizeCodec(audioCodec);
            if (string.IsNullOrEmpty(audio)) return 0.0;
            string video = NormalizeVideoCodec(videoCodec);
            string comboKey = !string.IsNullOrEmpty(video) ? (video + "+" + audio) : null;

            lock (SyncRoot)
            {
                EnsureLoadedLocked();
                VersionProfile profile = FindProfileLocked(vegasVersion);
                if (profile == null || profile.CodecOffsetsMs == null)
                    return 0.0;

                double ms;
                if (!string.IsNullOrEmpty(comboKey)
                    && profile.CodecOffsetsMs.TryGetValue(comboKey, out ms)
                    && !double.IsNaN(ms)
                    && !double.IsInfinity(ms)
                    && Math.Abs(ms) <= MaxPlausibleOffsetMs)
                {
                    return ms / 1000.0;
                }

                if (profile.CodecOffsetsMs.TryGetValue(audio, out ms)
                    && !double.IsNaN(ms)
                    && !double.IsInfinity(ms)
                    && Math.Abs(ms) <= MaxPlausibleOffsetMs)
                {
                    return ms / 1000.0;
                }

                return 0.0;
            }
        }

        /// <summary>Returns a short human-readable summary of the active calibration for this VEGAS version.</summary>
        public static string GetStatusSummary(string vegasVersion)
        {
            if (string.IsNullOrWhiteSpace(vegasVersion))
                return "Not calibrated";

            lock (SyncRoot)
            {
                EnsureLoadedLocked();
                VersionProfile profile = FindProfileLocked(vegasVersion);
                if (profile == null || profile.CodecOffsetsMs == null || profile.CodecOffsetsMs.Count == 0)
                    return "Not calibrated for this VEGAS version";

                var parts = new List<string>();
                foreach (var kv in profile.CodecOffsetsMs)
                {
                    parts.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} {1:+0.0;-0.0;0.0} ms",
                        kv.Key.ToUpperInvariant(),
                        kv.Value));
                }
                parts.Sort(StringComparer.Ordinal);
                return "Calibrated: " + string.Join(", ", parts);
            }
        }

        public static bool HasCalibration(string vegasVersion)
        {
            if (string.IsNullOrWhiteSpace(vegasVersion)) return false;
            lock (SyncRoot)
            {
                EnsureLoadedLocked();
                VersionProfile profile = FindProfileLocked(vegasVersion);
                return profile != null && profile.CodecOffsetsMs != null && profile.CodecOffsetsMs.Count > 0;
            }
        }

        public static void ClearCalibration(string vegasVersion)
        {
            if (string.IsNullOrWhiteSpace(vegasVersion)) return;
            lock (SyncRoot)
            {
                EnsureLoadedLocked();
                if (_store.Profiles != null)
                {
                    _store.Profiles.RemoveAll(p => p != null && string.Equals(p.VegasVersion, vegasVersion, StringComparison.OrdinalIgnoreCase));
                    SaveLocked();
                }
            }
        }

        /// <summary>
        /// Runs the 2-second VEGAS decoder calibration for AAC (MP4) and MP3.
        /// Must be called on the VEGAS UI thread because it interacts with the host project.
        /// Temporarily adds a muted-project scratch track, renders 2s to %TEMP%, and
        /// restores the project cleanly in a finally block.
        /// </summary>
        public static CalibrationResult RunCalibration(
            Vegas vegas,
            string ffmpegPath,
            Action<string> logCallback = null)
        {
            var result = new CalibrationResult
            {
                VegasVersion = vegas != null ? vegas.Version : string.Empty
            };

            if (vegas == null || vegas.Project == null)
            {
                result.Warnings.Add("No active VEGAS project.");
                return result;
            }

            if (string.IsNullOrWhiteSpace(ffmpegPath) || !File.Exists(ffmpegPath))
            {
                result.Warnings.Add("FFmpeg is required for calibration.");
                return result;
            }

            RenderTemplate wavTemplate = FindWaveTemplate(vegas);
            if (wavTemplate == null)
            {
                result.Warnings.Add("Could not find VEGAS Wave (Microsoft) render template.");
                return result;
            }

            string tempDir = Path.Combine(Path.GetTempPath(), "WaveSyncCalibration_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tempDir);

            try
            {
                string refWav = Path.Combine(tempDir, "cal_ref.wav");
                GenerateChirpWav(refWav, 48000, 2.0);

                var probes = new List<Tuple<string, string, string>>
                {
                    Tuple.Create(
                        "h264+aac",
                        Path.Combine(tempDir, "cal_h264_aac.mp4"),
                        $"-y -f lavfi -i color=c=black:s=320x180:r=30:d=2 -i \"{refWav}\" -c:v libx264 -preset ultrafast -pix_fmt yuv420p -c:a aac -b:a 192k -ar 48000 -ac 2 -shortest"),
                    Tuple.Create(
                        "av1+aac",
                        Path.Combine(tempDir, "cal_av1_aac.mp4"),
                        $"-y -f lavfi -i color=c=black:s=320x180:r=60:d=2 -i \"{refWav}\" -c:v libsvtav1 -preset 12 -pix_fmt yuv420p -c:a aac -b:a 192k -ar 48000 -ac 2 -shortest"),
                    Tuple.Create(
                        "mp3",
                        Path.Combine(tempDir, "cal_mp3.mp3"),
                        $"-y -i \"{refWav}\" -c:a libmp3lame -b:a 192k -ar 48000 -ac 1")
                };

                foreach (var probe in probes)
                {
                    string codec = probe.Item1;
                    string testMediaPath = probe.Item2;
                    string ffmpegArgs = probe.Item3 + $" \"{testMediaPath}\"";

                    logCallback?.Invoke($"Calibrating {codec.ToUpperInvariant()} decoder...");
                    string err;
                    if (!RunFfmpeg(ffmpegPath, ffmpegArgs, out err) || !File.Exists(testMediaPath))
                    {
                        string msg = $"Skipped {codec.ToUpperInvariant()}: FFmpeg encode failed ({err}).";
                        result.Warnings.Add(msg);
                        logCallback?.Invoke("  " + msg);
                        continue;
                    }

                    string vegasWavPath = Path.Combine(tempDir, $"vegas_out_{codec}.wav");
                    if (!RenderThroughVegas(vegas, wavTemplate, testMediaPath, vegasWavPath, out err))
                    {
                        string msg = $"Skipped {codec.ToUpperInvariant()}: VEGAS render failed ({err}).";
                        result.Warnings.Add(msg);
                        logCallback?.Invoke("  " + msg);
                        continue;
                    }

                    double offsetMs;
                    if (!MeasureDecoderOffsetMs(testMediaPath, vegasWavPath, ffmpegPath, out offsetMs, out err))
                    {
                        string msg = $"Skipped {codec.ToUpperInvariant()}: correlation failed ({err}).";
                        result.Warnings.Add(msg);
                        logCallback?.Invoke("  " + msg);
                        continue;
                    }

                    if (Math.Abs(offsetMs) < NoiseFloorMs)
                        offsetMs = 0.0;

                    result.CodecOffsetsMs[codec] = Math.Round(offsetMs, 2);
                    logCallback?.Invoke(string.Format(
                        CultureInfo.InvariantCulture,
                        "  Measured {0} offset: {1:+0.0;-0.0;0.0} ms",
                        codec.ToUpperInvariant(),
                        result.CodecOffsetsMs[codec]));
                }

                if (result.CodecOffsetsMs.Count > 0)
                {
                    SaveProfile(result.VegasVersion, result.CodecOffsetsMs);
                    result.Succeeded = true;
                }
            }
            finally
            {
                try
                {
                    if (Directory.Exists(tempDir))
                        Directory.Delete(tempDir, true);
                }
                catch
                {
                    // Non-fatal temp cleanup
                }
            }

            return result;
        }

        private static string NormalizeCodec(string audioCodec)
        {
            string c = audioCodec.Trim().ToLowerInvariant();
            if (c == "aac" || c == "mp4a") return "aac";
            if (c == "mp3" || c == "mp3float") return "mp3";
            if (c == "ac3" || c == "eac3") return "ac3";
            if (c == "opus") return "opus";
            return null;
        }

        private static string NormalizeVideoCodec(string videoCodec)
        {
            if (string.IsNullOrWhiteSpace(videoCodec)) return null;
            string v = videoCodec.Trim().ToLowerInvariant();
            if (v == "av1" || v == "av01") return "av1";
            if (v == "h264" || v == "avc1" || v == "avc") return "h264";
            if (v == "hevc" || v == "h265" || v == "hvc1" || v == "hev1") return "hevc";
            return v;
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

            RenderTemplate fallback = null;
            foreach (RenderTemplate t in waveRenderer.Templates)
            {
                if (t == null || !t.IsValid()) continue;
                if (fallback == null) fallback = t;
                if (t.AudioSampleRate == 48000 && t.AudioBitsPerSample == 16)
                    return t;
            }

            return fallback;
        }

        private static bool RenderThroughVegas(
            Vegas vegas,
            RenderTemplate wavTemplate,
            string inputMediaPath,
            string outputWavPath,
            out string error)
        {
            error = null;
            var savedMutes = new List<Tuple<Track, bool>>();
            var savedSolos = new List<Tuple<Track, bool>>();
            AudioTrack scratchTrack = null;
            Media tempMedia = null;

            try
            {
                using (var setupUndo = new UndoBlock("WaveSync Calibration Setup"))
                {
                    foreach (Track t in vegas.Project.Tracks)
                    {
                        if (t.IsAudio())
                        {
                            savedMutes.Add(Tuple.Create(t, t.Mute));
                            savedSolos.Add(Tuple.Create(t, t.Solo));
                            t.Mute = true;
                            t.Solo = false;
                        }
                    }

                    scratchTrack = new AudioTrack(vegas.Project, vegas.Project.Tracks.Count, "WaveSync Calibration Scratch");
                    vegas.Project.Tracks.Add(scratchTrack);

                    tempMedia = Media.CreateInstance(vegas.Project, inputMediaPath);
                    if (tempMedia == null || !tempMedia.HasAudio())
                    {
                        error = "VEGAS could not open audio stream in test clip.";
                        return false;
                    }

                    AudioEvent ev = scratchTrack.AddAudioEvent(Timecode.FromMilliseconds(0), Timecode.FromMilliseconds(2000));
                    ev.AddTake(tempMedia.GetAudioStreamByIndex(0), true);
                    vegas.UpdateUI();
                }

                RenderStatus status = vegas.Render(
                    outputWavPath,
                    wavTemplate,
                    Timecode.FromMilliseconds(0),
                    Timecode.FromMilliseconds(2000));
                if (status != RenderStatus.Complete || !File.Exists(outputWavPath))
                {
                    error = "Render status: " + status;
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                try
                {
                    using (var cleanupUndo = new UndoBlock("WaveSync Calibration Cleanup"))
                    {
                        if (scratchTrack != null && vegas.Project.Tracks.Contains(scratchTrack))
                            vegas.Project.Tracks.Remove(scratchTrack);

                        if (tempMedia != null)
                        {
                            try { vegas.Project.MediaPool.Remove(tempMedia.FilePath); } catch { }
                        }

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

        private static bool MeasureDecoderOffsetMs(
            string testMediaPath,
            string vegasWavPath,
            string ffmpegPath,
            out double offsetMs,
            out string error)
        {
            offsetMs = 0.0;
            error = null;

            var req = new SyncTaskRequest
            {
                MasterTrackId = "Cal_Master",
                Options = new SyncOptions
                {
                    FfmpegPath = ffmpegPath,
                    GlobalMatching = false,
                    DetectDrift = false,
                    DetectDiscontinuities = false,
                    SubSampleAccuracy = true,
                    VoiceActivityFilter = false,
                    SpeedOfSoundCompensation = false,
                    InternalSampleRate = 16000
                },
                Tracks = new List<TrackDescriptor>
                {
                    new TrackDescriptor
                    {
                        TrackId = "Cal_Master",
                        Name = "FFmpeg",
                        Events = new List<EventDescriptor>
                        {
                            new EventDescriptor
                            {
                                EventId = "Cal_FF",
                                TrackId = "Cal_Master",
                                FilePath = testMediaPath,
                                TimelineStartSeconds = 0.0,
                                TimelineLengthSeconds = 2.0,
                                MediaStartSeconds = 0.0,
                                MediaLengthSeconds = 2.0,
                                PlaybackRate = 1.0
                            }
                        }
                    },
                    new TrackDescriptor
                    {
                        TrackId = "Cal_Slave",
                        Name = "VEGAS",
                        Events = new List<EventDescriptor>
                        {
                            new EventDescriptor
                            {
                                EventId = "Cal_Vegas",
                                TrackId = "Cal_Slave",
                                FilePath = vegasWavPath,
                                TimelineStartSeconds = 0.0,
                                TimelineLengthSeconds = 2.0,
                                MediaStartSeconds = 0.0,
                                MediaLengthSeconds = 2.0,
                                PlaybackRate = 1.0
                            }
                        }
                    }
                }
            };

            try
            {
                var engine = new NativeSyncEngine();
                SyncManifest manifest = engine.ExecuteSync(req, null);
                if (manifest == null || manifest.Events == null)
                {
                    error = "Empty manifest from native engine.";
                    return false;
                }

                foreach (var ev in manifest.Events)
                {
                    if (ev != null && ev.EventId == "Cal_Vegas")
                    {
                        if (!ev.IsAligned)
                        {
                            error = "Calibration chirp did not align.";
                            return false;
                        }

                        // lag = t_ffmpeg - t_vegas = ResolvedStartSeconds
                        // decoder_offset = t_vegas - t_ffmpeg = -ResolvedStartSeconds
                        double ms = -ev.ResolvedStartSeconds * 1000.0;
                        if (double.IsNaN(ms) || double.IsInfinity(ms) || Math.Abs(ms) > MaxPlausibleOffsetMs)
                        {
                            error = string.Format(CultureInfo.InvariantCulture, "Implausible offset ({0:F1} ms).", ms);
                            return false;
                        }

                        offsetMs = ms;
                        return true;
                    }
                }

                error = "Calibration event missing from manifest.";
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>Writes a 2-second 48 kHz 16-bit mono WAV containing a broadband chirp at t=0.5..1.5s.</summary>
        private static void GenerateChirpWav(string path, int sampleRate, double durationSec)
        {
            int numSamples = (int)(sampleRate * durationSec);
            short[] pcm = new short[numSamples];
            int startSample = (int)(0.5 * sampleRate);
            int chirpLen = (int)(1.0 * sampleRate);

            for (int i = 0; i < chirpLen && (startSample + i) < numSamples; i++)
            {
                double t = (double)i / sampleRate;
                double frac = (double)i / chirpLen;
                // Smooth Hann window + 400 Hz -> 3600 Hz linear chirp
                double env = 0.5 * (1.0 - Math.Cos(2.0 * Math.PI * frac));
                double phase = 2.0 * Math.PI * (400.0 * t + 0.5 * 3200.0 * t * t);
                double val = env * Math.Sin(phase) * 0.8;
                pcm[startSample + i] = (short)(val * short.MaxValue);
            }

            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                int dataBytes = numSamples * 2;
                bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataBytes);
                bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write((short)1); // mono
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(Encoding.ASCII.GetBytes("data"));
                bw.Write(dataBytes);
                for (int i = 0; i < numSamples; i++)
                    bw.Write(pcm[i]);
            }
        }

        private static bool RunFfmpeg(string ffmpegPath, string arguments, out string stderr)
        {
            stderr = null;
            var psi = new ProcessStartInfo
            {
                FileName = ffmpegPath,
                Arguments = "-nostdin -hide_banner -loglevel error " + arguments,
                UseShellExecute = false,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            try
            {
                using (var proc = Process.Start(psi))
                {
                    if (proc == null)
                    {
                        stderr = "Failed to start FFmpeg.";
                        return false;
                    }
                    stderr = proc.StandardError.ReadToEnd();
                    if (!proc.WaitForExit(15000))
                    {
                        try { proc.Kill(); } catch { }
                        stderr = "FFmpeg timed out.";
                        return false;
                    }
                    return proc.ExitCode == 0;
                }
            }
            catch (Exception ex)
            {
                stderr = ex.Message;
                return false;
            }
        }

        private static void SaveProfile(string vegasVersion, Dictionary<string, double> offsetsMs)
        {
            lock (SyncRoot)
            {
                EnsureLoadedLocked();
                if (_store.Profiles == null)
                    _store.Profiles = new List<VersionProfile>();

                _store.Profiles.RemoveAll(p => p != null && string.Equals(p.VegasVersion, vegasVersion, StringComparison.OrdinalIgnoreCase));
                _store.Profiles.Add(new VersionProfile
                {
                    VegasVersion = vegasVersion,
                    CalibratedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                    CodecOffsetsMs = new Dictionary<string, double>(offsetsMs, StringComparer.OrdinalIgnoreCase)
                });
                SaveLocked();
            }
        }

        private static VersionProfile FindProfileLocked(string vegasVersion)
        {
            if (_store == null || _store.Profiles == null) return null;
            foreach (var p in _store.Profiles)
            {
                if (p != null && string.Equals(p.VegasVersion, vegasVersion, StringComparison.OrdinalIgnoreCase))
                    return p;
            }
            return null;
        }

        private static void EnsureLoadedLocked()
        {
            if (_loaded) return;
            _loaded = true;
            _store = new CalibrationStore { Profiles = new List<VersionProfile>() };

            try
            {
                string path = CalibrationPath;
                if (!File.Exists(path)) return;
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) return;

                var serializer = new DataContractJsonSerializer(
                    typeof(CalibrationStore),
                    new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
                using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    var loaded = serializer.ReadObject(ms) as CalibrationStore;
                    if (loaded != null) _store = loaded;
                }
            }
            catch
            {
                _store = new CalibrationStore { Profiles = new List<VersionProfile>() };
            }
        }

        private static void SaveLocked()
        {
            try
            {
                string path = CalibrationPath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                var serializer = new DataContractJsonSerializer(
                    typeof(CalibrationStore),
                    new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
                using (var ms = new MemoryStream())
                {
                    serializer.WriteObject(ms, _store);
                    File.WriteAllText(path, Encoding.UTF8.GetString(ms.ToArray()), Encoding.UTF8);
                }
            }
            catch
            {
                // Non-fatal
            }
        }

        [DataContract]
        private sealed class CalibrationStore
        {
            [DataMember(Name = "profiles")]
            public List<VersionProfile> Profiles { get; set; }
        }

        [DataContract]
        private sealed class VersionProfile
        {
            [DataMember(Name = "vegas_version")]
            public string VegasVersion { get; set; }

            [DataMember(Name = "calibrated_at_utc")]
            public string CalibratedAtUtc { get; set; }

            [DataMember(Name = "codec_offsets_ms")]
            public Dictionary<string, double> CodecOffsetsMs { get; set; }
        }
    }
}
