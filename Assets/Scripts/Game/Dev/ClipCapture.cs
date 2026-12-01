#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Unity.Collections;
using UnityEngine;

// Editor-only dev tool (lives in the runtime assembly because a MonoBehaviour from an Editor assembly can't be added in
// Play mode); compiled out of builds.
namespace GameOff.Game.Dev
{
    /// <summary>
    /// Records the Game view to video + audio in Play mode (dev tool, Editor only): time is locked to the frame rate
    /// (<see cref="Time.captureDeltaTime"/>), every frame's final image (UI included) is piped raw to ffmpeg, and the game's
    /// mixed audio is rendered offline (<see cref="AudioRenderer"/>) into a float WAV of exactly the same length, so the two
    /// stay in sync whatever the Editor's speed. Frames are paced to real time so real-time waits in the game behave.
    /// A timeline of actions (<see cref="At"/>, <see cref="Every"/>) scripts what happens; <see cref="Mark"/> notes
    /// timestamps into a sidecar text file. Start one with <c>GameOff.Game.Editor.Recording.ClipRecorder.Begin</c>.
    /// </summary>
    public sealed class ClipCapture : MonoBehaviour
    {
        public const string Ffmpeg = "/opt/homebrew/bin/ffmpeg";

        private struct Step
        {
            public float At, Period, Until;
            public Action Act;
            public Func<bool> Cond;
            public string Label;
        }

        private readonly List<Step> _steps = new List<Step>();
        private readonly List<(float at, string label)> _marks = new List<(float, string)>();
        private readonly StringBuilder _ffmpegLog = new StringBuilder();
        private Func<bool> _stopWhen;
        private float _stopAfter, _stopAt = float.MaxValue;
        private Process _ffmpeg;
        private Stream _video;
        /// <summary>
        /// Frames per ffmpeg process (30 s, about 3.3 GB of raw frames through its pipe): long clips are recorded in parts
        /// and joined losslessly at the end.
        /// </summary>
        public const int SegmentFrames = 900;
        private readonly List<Process> _finished = new List<Process>();
        private readonly List<string> _parts = new List<string>();
        private int _segmentStart;
        private BinaryWriter _wav;
        private long _wavSamples;
        private int _channels;
        private byte[] _frameBytes;
        private double _wallStart, _lastFrameWall, _captureMsSum, _captureMsMax, _wallWindowStart;
        private int _windowFrame;

        public string BasePath { get; private set; }
        public int Fps { get; private set; } = 30;
        public float MaxSeconds { get; private set; }
        public int Frame { get; private set; }
        public float T => Frame / (float)Fps;
        public bool Done { get; private set; }
        public string Error { get; private set; }
        public Vector2Int Size { get; private set; }
        /// <summary>Wall seconds per recorded second so far (1 = real time; &gt;1 = the Editor couldn't keep up).</summary>
        public float WallRatio => Frame > 0 ? (float)((Time.realtimeSinceStartupAsDouble - _wallStart) / T) : 0f;
        public IReadOnlyList<(float at, string label)> Marks => _marks;
        /// <summary>Average and worst milliseconds a frame's capture (image + sound) took.</summary>
        public float CaptureMsAvg => Frame > 0 ? (float)(_captureMsSum / Frame) : 0f;
        public float CaptureMsMax => (float)_captureMsMax;

        /// <summary>
        /// <paramref name="video"/> false records only the timeline's marks (and keeps the speakers quiet);
        /// <paramref name="realTime"/> false runs as fast as the Editor can (timings: game time is still exact).
        /// </summary>
        public void Setup(string basePath, float maxSeconds, int fps, bool video = true, bool realTime = true)
        {
            BasePath = basePath;
            MaxSeconds = maxSeconds;
            Fps = Mathf.Max(1, fps);
            _videoOn = video;
            _realTime = realTime;
        }

        private bool _videoOn = true, _realTime = true;

        /// <summary>Run <paramref name="act"/> once, <paramref name="t"/> recorded seconds in (optionally noting a mark).</summary>
        public ClipCapture At(float t, Action act, string label = null)
        {
            _steps.Add(new Step { At = t, Period = 0f, Until = t, Act = act, Label = label });
            return this;
        }

        /// <summary>Run <paramref name="act"/> every <paramref name="period"/> recorded seconds from <paramref name="from"/>.</summary>
        public ClipCapture Every(float period, Action act, float from = 0f, float until = float.MaxValue)
        {
            _steps.Add(new Step { At = from, Period = Mathf.Max(1f / Fps, period), Until = until, Act = act });
            return this;
        }

        /// <summary>Run <paramref name="act"/> once, the first frame <paramref name="condition"/> holds.</summary>
        public ClipCapture When(Func<bool> condition, Action act, string label = null)
        {
            _steps.Add(new Step { At = 0f, Period = 0f, Until = 0f, Act = act, Cond = condition, Label = label });
            return this;
        }

        /// <summary>End the clip <paramref name="after"/> seconds once <paramref name="condition"/> first holds.</summary>
        public ClipCapture StopWhen(Func<bool> condition, float after = 0f)
        {
            _stopWhen = condition;
            _stopAfter = after;
            return this;
        }

        /// <summary>Note a timestamp ("PHASE 2") in the clip's .marks.txt.</summary>
        public void Mark(string label) => _marks.Add((T, label));

        private void Start() => StartCoroutine(Run());

        private IEnumerator Run()
        {
            var endOfFrame = new WaitForEndOfFrame();
            Time.captureDeltaTime = 1f / Fps;
            KeepAwake.Begin("Recording a clip of the Game view");
            AudioRenderer.Start();
            _channels = AudioChannels();
            if (_videoOn)
            {
                _wav = new BinaryWriter(File.Create(BasePath + ".wav"));
                WriteWavHeader(_wav, AudioSettings.outputSampleRate, _channels, 0);
            }
            _wallStart = _lastFrameWall = _wallWindowStart = Time.realtimeSinceStartupAsDouble;

            while (true)
            {
                yield return endOfFrame;
                try
                {
                    double t0 = Time.realtimeSinceStartupAsDouble;
                    if (_videoOn) CaptureVideo();
                    CaptureAudio();
                    double ms = (Time.realtimeSinceStartupAsDouble - t0) * 1000.0;
                    _captureMsSum += ms;
                    _captureMsMax = System.Math.Max(_captureMsMax, ms);
                    Frame++;
                    NoteLag();
                    RunSteps();
                }
                catch (Exception e)
                {
                    Error = e.ToString();
                    break;
                }
                if (_stopAt == float.MaxValue && _stopWhen != null && SafeCheck(_stopWhen)) _stopAt = T + _stopAfter;
                if (T >= MaxSeconds || T >= _stopAt || (_ffmpeg != null && _ffmpeg.HasExited)) break;
                if (_realTime) Pace();
            }
            Finish();
        }

        private void CaptureVideo()
        {
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                if (_ffmpeg != null && Frame - _segmentStart >= SegmentFrames) EndSegment();
                if (_ffmpeg == null)
                {
                    StartFfmpeg(tex);
                    _segmentStart = Frame;
                }
                NativeArray<byte> raw = tex.GetRawTextureData<byte>();
                if (_frameBytes == null || _frameBytes.Length != raw.Length) _frameBytes = new byte[raw.Length];
                if (tex.width != Size.x || tex.height != Size.y)
                    throw new InvalidOperationException($"Game view size changed mid-clip: {Size} -> {tex.width}x{tex.height}");
                raw.CopyTo(_frameBytes);
                _video.Write(_frameBytes, 0, _frameBytes.Length);
            }
            finally
            {
                Destroy(tex);
            }
        }

        private void StartFfmpeg(Texture2D first)
        {
            string part = $"{BasePath}.part{_parts.Count:00}.mp4";
            _parts.Add(part);
            Size = new Vector2Int(first.width, first.height);
            string pix = first.format switch
            {
                TextureFormat.RGB24 => "rgb24",
                TextureFormat.RGBA32 => "rgba",
                TextureFormat.ARGB32 => "argb",
                TextureFormat.BGRA32 => "bgra",
                _ => throw new InvalidOperationException("Unexpected capture format " + first.format),
            };
            string scale = first.width == 1280 && first.height == 720 ? "" : ",scale=1280:720:flags=lanczos";
            string args = $"-y -loglevel error -f rawvideo -pix_fmt {pix} -s {first.width}x{first.height} -framerate {Fps} -i - " +
                          $"-vf vflip{scale} -c:v h264_videotoolbox -b:v 24M -pix_fmt yuv420p \"{part}\"";
            var info = new ProcessStartInfo(Ffmpeg, args)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            };
            _ffmpeg = Process.Start(info);
            _ffmpeg.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (_ffmpegLog) _ffmpegLog.AppendLine(e.Data); };
            _ffmpeg.OutputDataReceived += (_, e) => { };
            _ffmpeg.BeginErrorReadLine();
            _ffmpeg.BeginOutputReadLine();
            _video = _ffmpeg.StandardInput.BaseStream;
        }

        /// <summary>Close this part's pipe and let its ffmpeg finish in the background (waited for in <see cref="Finish"/>).</summary>
        private void EndSegment()
        {
            _video.Flush();
            _video.Close();
            _finished.Add(_ffmpeg);
            _ffmpeg = null;
            _video = null;
        }

        /// <summary>The parts, joined without re-encoding, into <c>.video.mp4</c>.</summary>
        private void JoinParts()
        {
            string target = BasePath + ".video.mp4";
            if (File.Exists(target)) File.Delete(target);
            if (_parts.Count == 1)
            {
                File.Move(_parts[0], target);
                return;
            }
            string list = BasePath + ".parts.txt";
            File.WriteAllLines(list, _parts.ConvertAll(p => $"file '{Path.GetFullPath(p)}'"));
            var join = Process.Start(new ProcessStartInfo(Ffmpeg, $"-y -loglevel error -f concat -safe 0 -i \"{list}\" -c copy \"{target}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            if (!join.WaitForExit(120000) || join.ExitCode != 0) throw new InvalidOperationException("joining the parts failed");
            foreach (string p in _parts) File.Delete(p);
            File.Delete(list);
        }

        private void CaptureAudio()
        {
            int frames = AudioRenderer.GetSampleCountForCaptureFrame();
            if (frames <= 0) return;
            using var buffer = new NativeArray<float>(frames * _channels, Allocator.Temp);
            AudioRenderer.Render(buffer);
            if (_wav == null) return;
            for (int i = 0; i < buffer.Length; i++) _wav.Write(buffer[i]);
            _wavSamples += frames;
        }

        private void RunSteps()
        {
            float t = T;
            for (int i = 0; i < _steps.Count; i++)
            {
                Step s = _steps[i];
                if (s.Act == null || t < s.At) continue;
                if (s.Cond != null && !SafeCheck(s.Cond)) continue;
                if (s.Label != null) Mark(s.Label);
                try
                {
                    s.Act();
                }
                catch (Exception e)
                {
                    Mark("STEP FAILED: " + e.Message);
                    UnityEngine.Debug.LogException(e);
                }
                if (s.Period > 0f && s.At + s.Period <= s.Until) s.At += s.Period;
                else s.Act = null;
                _steps[i] = s;
            }
        }

        private bool SafeCheck(Func<bool> f)
        {
            try { return f(); }
            catch { return false; }
        }

        /// <summary>
        /// Each frame takes at least a frame of real time: the game's real-time clocks (UI animation, slow motion, a few
        /// waits) then match the recording. A frame that takes longer can't be helped: <see cref="NoteLag"/> marks it.
        /// </summary>
        private void Pace()
        {
            double due = _lastFrameWall + 1.0 / Fps;
            while (Time.realtimeSinceStartupAsDouble < due - 0.0015) System.Threading.Thread.Sleep(1);
            _lastFrameWall = System.Math.Max(Time.realtimeSinceStartupAsDouble, due - 0.0015);
        }

        /// <summary>Every 5 recorded seconds: mark it if the Editor fell more than 10% behind real time.</summary>
        private void NoteLag()
        {
            if (Frame - _windowFrame < Fps * 5) return;
            double wall = Time.realtimeSinceStartupAsDouble - _wallWindowStart;
            double rec = (Frame - _windowFrame) / (double)Fps;
            if (wall > rec * 1.1) Mark($"LAG: the last {rec:0} s took {wall:0.0} s of real time");
            _windowFrame = Frame;
            _wallWindowStart = Time.realtimeSinceStartupAsDouble;
        }

        private void Finish()
        {
            AudioRenderer.Stop();
            KeepAwake.End();
            Time.captureDeltaTime = 0f;
            try
            {
                if (_ffmpeg != null) EndSegment();
                foreach (Process p in _finished)
                {
                    if (!p.WaitForExit(60000)) Error = (Error ?? "") + " ffmpeg did not finish";
                    else if (p.ExitCode != 0) Error = (Error ?? "") + " ffmpeg exit " + p.ExitCode + ": " + _ffmpegLog;
                }
                if (Error == null && _parts.Count > 0) JoinParts();
            }
            catch (Exception e)
            {
                Error = (Error ?? "") + " " + e.Message;
            }
            if (_wav != null)
            {
                _wav.Seek(0, SeekOrigin.Begin);
                WriteWavHeader(_wav, AudioSettings.outputSampleRate, _channels, _wavSamples);
                _wav.Close();
            }
            var sb = new StringBuilder();
            sb.AppendLine($"# {Path.GetFileName(BasePath)}: {Frame} frames at {Fps} fps = {T:0.00} s, audio {_wavSamples} samples " +
                          $"at {AudioSettings.outputSampleRate} Hz = {(double)_wavSamples / AudioSettings.outputSampleRate:0.00} s, " +
                          $"capture {Size.x}x{Size.y}, wall x{WallRatio:0.00}, capture {CaptureMsAvg:0.0} ms a frame (worst {CaptureMsMax:0})");
            foreach (var (at, label) in _marks) sb.AppendLine($"{FormatTime(at)}\t{at:0.00}\t{label}");
            File.WriteAllText(BasePath + ".marks.txt", sb.ToString());
            Done = true;
            Destroy(gameObject);
        }

        public static string FormatTime(float s) => $"{(int)(s / 60f)}:{s % 60f:00.0}";

        private static int AudioChannels() => AudioSettings.speakerMode switch
        {
            AudioSpeakerMode.Mono => 1,
            AudioSpeakerMode.Stereo => 2,
            AudioSpeakerMode.Quad => 4,
            AudioSpeakerMode.Surround => 5,
            AudioSpeakerMode.Mode5point1 => 6,
            AudioSpeakerMode.Mode7point1 => 8,
            AudioSpeakerMode.Prologic => 2,
            _ => 2,
        };

        /// <summary>A 32-bit float WAV header for <paramref name="frames"/> sample frames.</summary>
        private static void WriteWavHeader(BinaryWriter w, int rate, int channels, long frames)
        {
            long dataBytes = frames * channels * 4;
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write((uint)(36 + dataBytes));
            w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt "));
            w.Write(16);
            w.Write((short)3); // IEEE float
            w.Write((short)channels);
            w.Write(rate);
            w.Write(rate * channels * 4);
            w.Write((short)(channels * 4));
            w.Write((short)32);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write((uint)dataBytes);
        }

        /// <summary>
        /// While a clip records, the game's sound goes to the recording and the speakers are silent, and after ~35 s of
        /// silence in the background macOS "App Naps" the Editor (frames slow to ~8 a second, so real-time clocks drift from
        /// the recording). An activity assertion (NSProcessInfo beginActivity) keeps it awake until the clip ends.
        /// </summary>
        private static class KeepAwake
        {
#if UNITY_EDITOR_OSX
            private const string ObjC = "/usr/lib/libobjc.A.dylib";
            [System.Runtime.InteropServices.DllImport(ObjC)] private static extern IntPtr objc_getClass(string name);
            [System.Runtime.InteropServices.DllImport(ObjC)] private static extern IntPtr sel_registerName(string name);
            [System.Runtime.InteropServices.DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr Send(IntPtr self, IntPtr sel);
            [System.Runtime.InteropServices.DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr SendPtr(IntPtr self, IntPtr sel, IntPtr arg);
            [System.Runtime.InteropServices.DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr SendBegin(IntPtr self, IntPtr sel, ulong options, IntPtr reason);

            // NSActivityUserInitiated | NSActivityLatencyCritical
            private const ulong Options = 0x00FFFFFFUL | 0xFF00000000UL;
            private static IntPtr _token;

            public static void Begin(string reason)
            {
                if (_token != IntPtr.Zero) return;
                try
                {
                    IntPtr info = Send(objc_getClass("NSProcessInfo"), sel_registerName("processInfo"));
                    IntPtr text = System.Runtime.InteropServices.Marshal.StringToHGlobalAnsi(reason);
                    IntPtr nsReason = SendPtr(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), text);
                    System.Runtime.InteropServices.Marshal.FreeHGlobal(text);
                    _token = SendBegin(info, sel_registerName("beginActivityWithOptions:reason:"), Options, nsReason);
                    if (_token != IntPtr.Zero) Send(_token, sel_registerName("retain"));
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogWarning("[ClipCapture] couldn't keep the Editor awake: " + e.Message);
                }
            }

            public static void End()
            {
                if (_token == IntPtr.Zero) return;
                try
                {
                    IntPtr info = Send(objc_getClass("NSProcessInfo"), sel_registerName("processInfo"));
                    SendPtr(info, sel_registerName("endActivity:"), _token);
                    Send(_token, sel_registerName("release"));
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogWarning("[ClipCapture] endActivity failed: " + e.Message);
                }
                _token = IntPtr.Zero;
            }
#else
            public static void Begin(string reason) { }
            public static void End() { }
#endif
        }

        private void OnDestroy()
        {
            if (!Done)
            {
                // Play mode stopped mid-clip: leave the Editor as it was.
                try { AudioRenderer.Stop(); } catch { }
                KeepAwake.End();
                Time.captureDeltaTime = 0f;
                try { _video?.Close(); } catch { }
                try { _wav?.Close(); } catch { }
            }
        }
    }
}
#endif
