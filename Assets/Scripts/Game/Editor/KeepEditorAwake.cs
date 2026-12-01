using System;
using UnityEditor;
using UnityEngine;

namespace GameOff.Game.Editor
{
    /// <summary>
    /// Keeps the Editor responsive while it sits in the background (macOS). When the Editor is hidden behind other windows
    /// and the designer is away, macOS "App Naps" it: its update timer barely fires, so CLI commands (script eval, tests)
    /// time out and tools driving the Editor stall. An NSProcessInfo activity assertion opts the Editor out of App Nap
    /// for the whole session. It still lets the Mac idle-sleep (NSActivityUserInitiatedAllowingIdleSystemSleep), so it
    /// doesn't keep the computer awake. Toggle: GLYPH WAR/Keep Editor awake in background.
    /// </summary>
    [InitializeOnLoad]
    public static class KeepEditorAwake
    {
        private const string PrefKey = "GlyphWar.KeepEditorAwake";
        private const string MenuPath = "GLYPH WAR/Keep Editor awake in background";
        // The token survives domain reloads (the activity itself outlives the script domain), so a reload doesn't stack a
        // second assertion.
        private const string TokenKey = "GlyphWar.KeepEditorAwake.Token";

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set
            {
                EditorPrefs.SetBool(PrefKey, value);
                if (value) Begin(); else End();
            }
        }

        /// <summary>True while this Editor session holds the activity assertion.</summary>
        public static bool Active => Token != IntPtr.Zero;

        static KeepEditorAwake()
        {
            if (Application.isBatchMode) return;
            if (Enabled) Begin();
        }

        [MenuItem(MenuPath)]
        private static void Toggle() => Enabled = !Enabled;

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        private static IntPtr Token
        {
            get => new IntPtr(long.TryParse(SessionState.GetString(TokenKey, "0"), out long v) ? v : 0L);
            set => SessionState.SetString(TokenKey, value.ToInt64().ToString());
        }

#if UNITY_EDITOR_OSX
        private const string ObjC = "/usr/lib/libobjc.A.dylib";
        [System.Runtime.InteropServices.DllImport(ObjC)] private static extern IntPtr objc_getClass(string name);
        [System.Runtime.InteropServices.DllImport(ObjC)] private static extern IntPtr sel_registerName(string name);
        [System.Runtime.InteropServices.DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr Send(IntPtr self, IntPtr sel);
        [System.Runtime.InteropServices.DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr SendPtr(IntPtr self, IntPtr sel, IntPtr arg);
        [System.Runtime.InteropServices.DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr SendBegin(IntPtr self, IntPtr sel, ulong options, IntPtr reason);

        // NSActivityUserInitiatedAllowingIdleSystemSleep (0x00FFFFFF without NSActivityIdleSystemSleepDisabled, 1 << 20)
        // | NSActivityLatencyCritical (0xFF00000000): no App Nap, no timer coalescing, but the Mac may still sleep.
        private const ulong Options = 0x00EFFFFFUL | 0xFF00000000UL;

        private static void Begin()
        {
            if (Active) return;
            try
            {
                IntPtr info = Send(objc_getClass("NSProcessInfo"), sel_registerName("processInfo"));
                IntPtr text = System.Runtime.InteropServices.Marshal.StringToHGlobalAnsi("Unity Editor driven from the CLI");
                IntPtr reason = SendPtr(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), text);
                System.Runtime.InteropServices.Marshal.FreeHGlobal(text);
                IntPtr token = SendBegin(info, sel_registerName("beginActivityWithOptions:reason:"), Options, reason);
                if (token != IntPtr.Zero) Send(token, sel_registerName("retain"));
                Token = token;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[KeepEditorAwake] couldn't opt the Editor out of App Nap: " + e.Message);
            }
        }

        private static void End()
        {
            IntPtr token = Token;
            if (token == IntPtr.Zero) return;
            try
            {
                IntPtr info = Send(objc_getClass("NSProcessInfo"), sel_registerName("processInfo"));
                SendPtr(info, sel_registerName("endActivity:"), token);
                Send(token, sel_registerName("release"));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[KeepEditorAwake] endActivity failed: " + e.Message);
            }
            Token = IntPtr.Zero;
        }
#else
        private static void Begin() { }
        private static void End() { }
#endif
    }
}
