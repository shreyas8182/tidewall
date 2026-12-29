using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Tidewall.Editor
{
    /// <summary>Command-line web build. Works on static hosts such as GitHub Pages.</summary>
    public static class WebBuild
    {
        private const string DefaultOutput = "Builds/web";

        public static void Build()
        {
            // Pages cannot send compression headers, so the loader unpacks the files itself.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = OutputPath(),
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
            });

            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Web build {report.summary.result}: {report.summary.totalErrors} error(s)");
        }

        private static string OutputPath()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-buildOutput");
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : DefaultOutput;
        }
    }
}
