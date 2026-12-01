using System;
using System.IO;
using System.Linq;
using System.Reflection;
using GameOff.Game.Core;
using GameOff.Game.Dev;
using UnityEditor;
using UnityEngine;

namespace GameOff.Game.Editor.Recording
{
    /// <summary>
    /// Video + audio clips of the Game view for people outside the code (the composer's music brief): see
    /// <see cref="ClipCapture"/> for how a clip is made and <see cref="MusicBriefClips"/> for the scripted ones.
    /// From the CLI, in Play mode: <c>GameOff.Game.Editor.Recording.MusicBriefClips.Record("02-early-wave")</c>, then poll
    /// <see cref="Status"/> until it says done; <c>Tools/music-brief/make-videos.sh</c> muxes and encodes the results.
    /// Edit mode, before and after a session: <see cref="UseRecordingView"/> / <see cref="RestoreView"/>.
    /// </summary>
    public static class ClipRecorder
    {
        public const int Width = 1280, Height = 720;
        public const string SizeLabel = "Recording 1280x720";

        public static ClipCapture Current { get; private set; }
        public static string LastBasePath { get; private set; }

        /// <summary>
        /// Start a clip now (Play mode): files go to <paramref name="basePath"/>.video.mp4 / .wav / .marks.txt. Add the
        /// clip's timeline to what this returns.
        /// </summary>
        public static ClipCapture Begin(string basePath, float maxSeconds, int fps = 30, bool video = true, bool realTime = true)
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Record in Play mode");
            if (Current != null && !Current.Done) throw new InvalidOperationException("A clip is already recording");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(basePath)) ?? ".");
            PrepareAudio();
            var go = new GameObject("[ClipCapture]") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            ClipCapture c = go.AddComponent<ClipCapture>();
            c.Setup(basePath, maxSeconds, fps, video, realTime);
            Current = c;
            LastBasePath = basePath;
            return c;
        }

        /// <summary>"recording 12.3/45 s ..." / "done ..." / "error ..." / "idle".</summary>
        public static string Status()
        {
            if (Current == null) return LastBasePath == null ? "idle" : "done " + LastBasePath + (_lastError != null ? " ERROR " + _lastError : "");
            if (Current.Error != null) _lastError = Current.Error;
            if (Current.Done) return "done " + Current.BasePath + (Current.Error != null ? " ERROR " + Current.Error : "");
            return $"recording {Current.T:0.0}/{Current.MaxSeconds:0} s frame {Current.Frame} {Current.Size.x}x{Current.Size.y} capture {Current.CaptureMsAvg:0.0} ms " +
                   $"wall x{Current.WallRatio:0.00}" + (Current.Error != null ? " ERROR " + Current.Error : "");
        }

        private static string _lastError;

        /// <summary>
        /// Recording audio: the Game view unmuted, SFX and music (today: the ambient bed) at full, the listener at 1.
        /// Saves the player's volumes first (restored by <see cref="RestoreAudio"/>, also from Edit mode).
        /// </summary>
        public static void PrepareAudio()
        {
            if (!EditorPrefs.HasKey(SavedMusicKey))
            {
                EditorPrefs.SetFloat(SavedMusicKey, GameSettings.MusicVolume);
                EditorPrefs.SetFloat(SavedSfxKey, GameSettings.SfxVolume);
            }
            EditorUtility.audioMasterMute = false;
            AudioListener.volume = 1f;
            AudioListener.pause = false;
            if (!Mathf.Approximately(GameSettings.SfxVolume, 1f)) GameSettings.SfxVolume = 1f;
            if (!Mathf.Approximately(GameSettings.MusicVolume, 1f)) GameSettings.MusicVolume = 1f;
        }

        private const string SavedMusicKey = "gameoff.recording.savedMusic", SavedSfxKey = "gameoff.recording.savedSfx";

        /// <summary>Put the player's own volumes back (after a recording session).</summary>
        public static string RestoreAudio()
        {
            if (!EditorPrefs.HasKey(SavedMusicKey)) return "nothing saved";
            GameSettings.MusicVolume = EditorPrefs.GetFloat(SavedMusicKey);
            GameSettings.SfxVolume = EditorPrefs.GetFloat(SavedSfxKey);
            EditorPrefs.DeleteKey(SavedMusicKey);
            EditorPrefs.DeleteKey(SavedSfxKey);
            return $"music {GameSettings.MusicVolume} sfx {GameSettings.SfxVolume}";
        }

        // ---------- The Game view at 1280x720 (UnityEditor internals, by reflection) ----------

        private const string SavedSizeKey = "gameoff.recording.savedGameViewSize";

        /// <summary>Select a fixed 1280x720 size in the Game view (added once as a custom size). Remembers the old one.</summary>
        public static string UseRecordingView()
        {
            EditorWindow view = GameView();
            object group = CurrentSizeGroup();
            int index = FindSize(group);
            if (index < 0)
            {
                Assembly ed = typeof(UnityEditor.Editor).Assembly;
                Type sizeType = ed.GetType("UnityEditor.GameViewSize");
                Type kindType = ed.GetType("UnityEditor.GameViewSizeType");
                object fixedKind = Enum.Parse(kindType, "FixedResolution");
                object size = sizeType.GetConstructor(new[] { kindType, typeof(int), typeof(int), typeof(string) })
                    .Invoke(new[] { fixedKind, Width, Height, SizeLabel });
                group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { size });
                index = FindSize(group);
            }
            PropertyInfo selected = view.GetType().GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            int old = (int)selected.GetValue(view);
            if (old != index && !EditorPrefs.HasKey(SavedSizeKey)) EditorPrefs.SetInt(SavedSizeKey, old);
            MethodInfo select = view.GetType().GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (select != null) select.Invoke(view, new object[] { index, null });
            else selected.SetValue(view, index);
            view.Repaint();
            return $"game view size {index} (was {old}); main {Handles.GetMainGameViewSize()}";
        }

        /// <summary>Back to the Game view size used before <see cref="UseRecordingView"/>, and the player's volumes.</summary>
        public static string RestoreView()
        {
            string audio = RestoreAudio();
            if (!EditorPrefs.HasKey(SavedSizeKey)) return "view unchanged; " + audio;
            int old = EditorPrefs.GetInt(SavedSizeKey);
            EditorPrefs.DeleteKey(SavedSizeKey);
            EditorWindow view = GameView();
            MethodInfo select = view.GetType().GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (select != null) select.Invoke(view, new object[] { old, null });
            else view.GetType().GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(view, old);
            object group = CurrentSizeGroup();
            int custom = FindSize(group);
            if (custom >= 0 && custom != old) group.GetType().GetMethod("RemoveCustomSize").Invoke(group, new object[] { custom });
            view.Repaint();
            return $"game view size {old}; main {Handles.GetMainGameViewSize()}; {audio}";
        }

        private static EditorWindow GameView()
        {
            Type t = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView");
            EditorWindow w = Resources.FindObjectsOfTypeAll(t).OfType<EditorWindow>().FirstOrDefault();
            return w != null ? w : EditorWindow.GetWindow(t);
        }

        private static object CurrentSizeGroup()
        {
            Type sizes = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameViewSizes");
            object instance = typeof(ScriptableSingleton<>).MakeGenericType(sizes).GetProperty("instance").GetValue(null);
            return sizes.GetProperty("currentGroup").GetValue(instance);
        }

        private static int FindSize(object group)
        {
            Type g = group.GetType();
            int count = (int)g.GetMethod("GetTotalCount").Invoke(group, null);
            MethodInfo get = g.GetMethod("GetGameViewSize");
            for (int i = 0; i < count; i++)
            {
                object s = get.Invoke(group, new object[] { i });
                Type st = s.GetType();
                if ((int)st.GetProperty("width").GetValue(s) == Width && (int)st.GetProperty("height").GetValue(s) == Height &&
                    st.GetProperty("sizeType").GetValue(s).ToString() == "FixedResolution")
                    return i;
            }
            return -1;
        }
    }
}
