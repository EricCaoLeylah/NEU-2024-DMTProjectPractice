using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Dance.Editor
{
    public static class DanceReleaseBuilder
    {
        private const string MainScenePath = "Assets/NeonDemo/CoachCueDemo.unity";
        private const string BackendExecutableName = "DanceVisionPose.exe";

        [MenuItem("Dance/Build Windows Release")]
        public static void BuildWindows64()
        {
            string projectRoot = GetProjectRoot();
            string outputPath = ResolveOutputPath(projectRoot);
            string outputDirectory = Path.GetDirectoryName(outputPath);

            if (string.IsNullOrEmpty(outputDirectory))
                throw new InvalidOperationException("A valid Windows build output path is required.");

            string backendSource = Path.Combine(
                projectRoot, "PoseBackend", "dist", "DanceVisionPose");
            string backendExecutable = Path.Combine(backendSource, BackendExecutableName);
            string modelPath = Path.Combine(
                projectRoot, "PoseBackend", "models", "pose_landmarker_lite.task");
            string launcherPath = Path.Combine(projectRoot, "Tools", "StartDance.bat");

            RequireFile(Path.Combine(projectRoot, MainScenePath), "Build the formal UI scene first.");
            RequireFile(backendExecutable, "Run PoseBackend/build.bat before building the Windows release.");
            RequireFile(modelPath, "The pose landmarker model is required.");
            RequireFile(launcherPath, "The release launcher script is required.");

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainScenePath, true)
            };
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1080;
            PlayerSettings.defaultScreenHeight = 1920;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
            EditorUserBuildSettings.SwitchActiveBuildTarget(
                BuildTargetGroup.Standalone,
                BuildTarget.StandaloneWindows64);

            Directory.CreateDirectory(outputDirectory);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });

            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Windows build failed: {report.summary.result}. Check the Unity console for details.");
            }

            string backendDestination = Path.Combine(outputDirectory, "PoseBackend");
            CopyDirectory(backendSource, backendDestination);
            CopyDirectory(
                Path.Combine(projectRoot, "PoseBackend", "models"),
                Path.Combine(backendDestination, "models"));
            CopyWindowsRuntime(outputDirectory, backendDestination);
            File.Copy(
                launcherPath,
                Path.Combine(outputDirectory, "StartDance.bat"),
                overwrite: true);

            if (!File.Exists(Path.Combine(backendDestination, BackendExecutableName)))
                throw new FileNotFoundException("The offline backend was not copied into the release.");

            Debug.Log($"[DanceRelease] Offline Windows release created: {outputPath}");
        }

        private static string GetProjectRoot()
        {
            DirectoryInfo projectDirectory = Directory.GetParent(Application.dataPath);

            if (projectDirectory == null)
                throw new InvalidOperationException("The Unity project root could not be resolved.");

            return projectDirectory.FullName;
        }

        private static string ResolveOutputPath(string projectRoot)
        {
            string[] arguments = Environment.GetCommandLineArgs();

            for (int i = 0; i < arguments.Length - 1; i++)
            {
                if (string.Equals(arguments[i], "-buildOutput", StringComparison.OrdinalIgnoreCase))
                {
                    return Path.GetFullPath(Path.Combine(projectRoot, arguments[i + 1]));
                }
            }

            return Path.Combine(projectRoot, "Build", "Windows", "Dance.exe");
        }

        private static void RequireFile(string path, string message)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException(message, path);
        }

        private static void CopyWindowsRuntime(string outputDirectory, string backendDestination)
        {
            string internalDirectory = Path.Combine(backendDestination, "_internal");
            Directory.CreateDirectory(internalDirectory);
            string[] runtimeFiles =
            {
                "concrt140.dll",
                "msvcp140.dll",
                "msvcp140_1.dll",
                "msvcp140_2.dll",
                "msvcp140_atomic_wait.dll",
                "msvcp140_codecvt_ids.dll",
                "vcruntime140.dll",
                "vcruntime140_1.dll"
            };

            foreach (string fileName in runtimeFiles)
            {
                string source = Path.Combine(outputDirectory, fileName);

                if (File.Exists(source))
                    File.Copy(source, Path.Combine(internalDirectory, fileName), overwrite: true);
            }
        }

        private static void CopyDirectory(string source, string destination)
        {
            if (!Directory.Exists(source))
                throw new DirectoryNotFoundException(source);

            Directory.CreateDirectory(destination);

            foreach (string file in Directory.GetFiles(source))
            {
                File.Copy(
                    file,
                    Path.Combine(destination, Path.GetFileName(file)),
                    overwrite: true);
            }

            foreach (string directory in Directory.GetDirectories(source))
            {
                CopyDirectory(
                    directory,
                    Path.Combine(destination, new DirectoryInfo(directory).Name));
            }
        }
    }
}
