using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace AIAIWIFE.Desktop
{
    public static class DesktopOverlayBuild
    {
        public const string ScenePath = "Assets/Scenes/Desktop/Desktop Overlay.unity";
        public const string ExecutablePath = "Builds/DesktopOverlay/AIAIWIFE.exe";
        private const string PlayerPath = "Builds/DesktopOverlay/AIAIWIFE.Player.exe";
        private const string LauncherSource = "Tools/DesktopOverlay/Launcher.cs";

        [MenuItem("AIAIWIFE/Build Desktop Overlay (Windows x64)")]
        public static void Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new BuildFailedException("Windows x64 Build Support is required.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                throw new BuildFailedException($"The desktop overlay scene is missing at {ScenePath}.");

            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = DesktopOverlayWindow.WindowWidth;
            PlayerSettings.defaultScreenHeight = DesktopOverlayWindow.WindowHeight;
            PlayerSettings.resizableWindow = false;
            PlayerSettings.allowFullscreenSwitch = false;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.useFlipModelSwapchain = false;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            AssetDatabase.SaveAssets();

            string directory = Path.GetDirectoryName(ExecutablePath);
            if (string.IsNullOrEmpty(directory))
                throw new InvalidOperationException("The desktop overlay output directory is missing.");
            Directory.CreateDirectory(directory);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = PlayerPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });

            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Desktop Overlay build ended with {report.summary.result}.");
            CompileLauncher();
            Debug.Log($"Desktop Overlay Windows x64 build created at {Path.GetFullPath(ExecutablePath)}.");
        }

        private static void CompileLauncher()
        {
            string compiler = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                "Microsoft.NET", "Framework64", "v4.0.30319", "csc.exe");
            if (!File.Exists(compiler))
                throw new BuildFailedException("The Windows .NET Framework C# compiler is required for the overlay launcher.");

            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = compiler,
                Arguments = $"/nologo /target:winexe /platform:x64 /optimize+ /out:\"{Path.GetFullPath(ExecutablePath)}\" \"{Path.GetFullPath(LauncherSource)}\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true
            };
            using var compilerProcess = System.Diagnostics.Process.Start(startInfo);
            if (compilerProcess == null)
                throw new BuildFailedException("Could not start the launcher compiler.");
            string output = compilerProcess.StandardOutput.ReadToEnd();
            compilerProcess.WaitForExit();
            if (compilerProcess.ExitCode != 0)
                throw new BuildFailedException($"The desktop launcher could not be built. {output}");
        }
    }
}
