using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BigTangle.EditorTools
{
    /// <summary>
    /// Command line builds. Unity -batchmode -quit -projectPath game -buildTarget WebGL -executeMethod BigTangle.EditorTools.Build.Web
    /// Output goes to $GAME_BUILD_DIR, or build/ next to the Unity project.
    /// </summary>
    public static class Build
    {
        static string Out =>
            Environment.GetEnvironmentVariable("GAME_BUILD_DIR") is { Length: > 0 } d
                ? d
                : Path.GetFullPath(Path.Combine(Application.dataPath, "../../build/players"));

        public static void Web()
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.initialMemorySize = 128;
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
            var web = Type.GetType("UnityEditor.WebGL.UserBuildSettings, UnityEditor.WebGL.Extensions")?.GetProperty("codeOptimization");
            web?.SetValue(null, Enum.Parse(web.PropertyType, Environment.GetEnvironmentVariable("GAME_WEB_CODE") ?? "RuntimeSpeedLTO"));
            var to = Path.Combine(Out, "web");
            if (Directory.Exists(to))
                Directory.Delete(to, true);
            Run(BuildTarget.WebGL, BuildTargetGroup.WebGL, to);
        }

        public static void Mac() => Run(BuildTarget.StandaloneOSX, BuildTargetGroup.Standalone, Path.Combine(Out, "mac", "Big Tangle.app"));

        public static void Windows() => Run(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, Path.Combine(Out, "windows", "BigTangle.exe"));

        public static void Linux() => Run(BuildTarget.StandaloneLinux64, BuildTargetGroup.Standalone, Path.Combine(Out, "linux", "BigTangle.x86_64"));

        public static void Android()
        {
            var store = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE");
            if (!string.IsNullOrEmpty(store))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = store;
                PlayerSettings.Android.keystorePass = PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASS");
                PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("ANDROID_KEY_ALIAS");
            }
            EditorUserBuildSettings.buildAppBundle = false;
            try
            {
                Run(BuildTarget.Android, BuildTargetGroup.Android, Path.Combine(Out, "android", "BigTangle.apk"));
            }
            finally
            {
                PlayerSettings.Android.useCustomKeystore = false;
                PlayerSettings.Android.keystoreName = PlayerSettings.Android.keyaliasName = "";
            }
        }

        public static void iOS()
        {
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            Run(BuildTarget.iOS, BuildTargetGroup.iOS, Path.Combine(Out, "ios"));
        }

        public static void iOSSimulator()
        {
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
            try
            {
                Run(BuildTarget.iOS, BuildTargetGroup.iOS, Path.Combine(Out, "ios-simulator"));
            }
            finally
            {
                PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            }
        }

        static void Run(BuildTarget target, BuildTargetGroup group, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var started = DateTime.Now;
            var report = BuildPipeline.BuildPlayer(
                new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = path,
                    target = target,
                    targetGroup = group,
                    options = Environment.GetEnvironmentVariable("GAME_BUILD_DEV") == "1" ? BuildOptions.Development : BuildOptions.None,
                    extraScriptingDefines = (Environment.GetEnvironmentVariable("GAME_DEFINES") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries),
                }
            );
            var s = report.summary;
            Debug.Log(
                $"[Build] {target} {s.result} size={s.totalSize / 1048576f:0.0}MB errors={s.totalErrors} warnings={s.totalWarnings} time={(DateTime.Now - started).TotalSeconds:0}s -> {path}"
            );
            if (s.result == BuildResult.Succeeded)
                return;
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            throw new BuildFailedException(target + " build failed");
        }
    }
}
