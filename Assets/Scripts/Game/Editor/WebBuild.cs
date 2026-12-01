using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GameOff.Game.Editor
{
    /// <summary>
    /// Browser build for itch.io: <c>Builds/WebGL</c> plus <c>Builds/glyph-war-web.zip</c> (index.html at the zip root,
    /// as itch wants). Gzip with decompression fallback so it runs on any host without special headers.
    /// Run from the CLI: <c>GameOff.Game.Editor.WebBuild.Build()</c>. Switches the Editor back to the platform it was on.
    /// </summary>
    public static class WebBuild
    {
        public const string OutputDir = "Builds/WebGL";
        public const string ZipPath = "Builds/glyph-war-web.zip";

        /// <summary>The upload build's output (<see cref="BuildUpload"/>).</summary>
        public const string UploadOutputDir = "Builds/WebGL-upload";
        public const string UploadZipPath = "Builds/glyph-war-web-upload.zip";
        /// <summary>Compiles <c>UI/PlaceholderTitle</c> in: the title screen's title shown as placeholder art.</summary>
        public const string PlaceholderDefine = "GLYPHWAR_PLACEHOLDER_ART";

        [MenuItem("GLYPH WAR/Build for web (itch.io)")]
        public static string Build() => Build(OutputDir, ZipPath, null);

        /// <summary>
        /// The build that gets uploaded: the web build with the placeholder title (<see cref="PlaceholderDefine"/>). The
        /// placeholder card pictures are swapped in by <c>Tools/build-upload.sh</c>, which runs this on a throwaway copy of
        /// the project (the real pictures in Assets/Art/Cards are never touched).
        /// </summary>
        public static string BuildUpload() => Build(UploadOutputDir, UploadZipPath, Placeholders ? new[] { PlaceholderDefine } : new string[0]);

        /// <summary>2026-12-02: the upload carries the real pictures and title; set GLYPHWAR_PLACEHOLDERS=1 for the grey ones.</summary>
        public static bool Placeholders => System.Environment.GetEnvironmentVariable("GLYPHWAR_PLACEHOLDERS") == "1";

        /// <summary>For <c>-executeMethod</c> in batch mode: <see cref="BuildUpload"/>, exit code 0 on success, 1 on failure.</summary>
        public static void BuildUploadAndExit()
        {
            string result = BuildUpload();
            EditorApplication.Exit(result.StartsWith("ok") ? 0 : 1);
        }

        private static string Build(string outputDir, string zipPath, string[] extraDefines)
        {
            BuildTarget previousTarget = EditorUserBuildSettings.activeBuildTarget;
            BuildTargetGroup previousGroup = EditorUserBuildSettings.selectedBuildTargetGroup;

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = false;

            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (Directory.Exists(outputDir)) Directory.Delete(outputDir, true);

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputDir,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
                extraScriptingDefines = extraDefines,
            });

            string result;
            if (report.summary.result == BuildResult.Succeeded)
            {
                if (File.Exists(zipPath)) File.Delete(zipPath);
                System.IO.Compression.ZipFile.CreateFromDirectory(outputDir, zipPath);
                result = $"ok: {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalTime.TotalSeconds:0}s, " +
                         $"{scenes.Length} scene(s) -> {zipPath} ({new FileInfo(zipPath).Length / (1024 * 1024)} MB zip)";
            }
            else
            {
                result = $"FAILED: {report.summary.result}, {report.summary.totalErrors} error(s)";
            }

            if (previousTarget != BuildTarget.WebGL)
                EditorUserBuildSettings.SwitchActiveBuildTarget(previousGroup, previousTarget);
            Debug.Log("[WebBuild] " + result);
            return result;
        }
    }
}
