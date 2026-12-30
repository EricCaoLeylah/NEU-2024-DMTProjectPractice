using System;
using System.IO;
using Dance.Gameplay;
using Dance.Gameplay.Development;
using JustDanceLab.NeonDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace Dance.Editor
{
    public static class DanceProjectScaffolding
    {
        private const string CoreDemoScenePath = "Assets/Scenes/Development/B_CoreDemo.unity";
        private const string UiDemoScenePath = "Assets/NeonDemo/CoachCueDemo.unity";

        [MenuItem("Dance/Create or Configure B Core Demo")]
        public static void CreateCoreDemo()
        {
            ConfigureCoreDemo();
        }

        public static void ConfigureCoreDemo()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CoreDemoScenePath));
            Scene scene = File.Exists(CoreDemoScenePath)
                ? EditorSceneManager.OpenScene(CoreDemoScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureCamera();
            GameObject root = GetOrCreateRoot(scene);
            VideoPlayer videoPlayer = GetOrAddComponent<VideoPlayer>(root);
            SongVideoPlayer songVideoPlayer = GetOrAddComponent<SongVideoPlayer>(root);
            VisionBackendLauncher backendLauncher = GetOrAddComponent<VisionBackendLauncher>(root);
            PoseDebugOverlay debugOverlay = GetOrAddComponent<PoseDebugOverlay>(root);
            DanceGameController controller = GetOrAddComponent<DanceGameController>(root);
            FakeDanceDemo demo = GetOrAddComponent<FakeDanceDemo>(root);

            videoPlayer.playOnAwake = false;
            videoPlayer.isLooping = false;
            videoPlayer.waitForFirstFrame = true;
            videoPlayer.skipOnDrop = true;
            backendLauncher.StartOnPlay = false;
            debugOverlay.StartOnPlay = false;
            demo.PlayOnStart = true;

            EditorUtility.SetDirty(videoPlayer);
            EditorUtility.SetDirty(songVideoPlayer);
            EditorUtility.SetDirty(backendLauncher);
            EditorUtility.SetDirty(debugOverlay);
            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(demo);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, CoreDemoScenePath);

            // 正式主场景由 DanceReleaseBuilder 在 Windows 发布构建时写入 Editor Build Settings。
        }

        [MenuItem("Dance/Configure UI Core Integration")]
        public static void ConfigureUiDemo()
        {
            if (!File.Exists(UiDemoScenePath))
            {
                throw new FileNotFoundException("The UI demo scene was not found.", UiDemoScenePath);
            }

            Scene scene = EditorSceneManager.OpenScene(UiDemoScenePath, OpenSceneMode.Single);
            JustDanceGameFlow flow = UnityEngine.Object.FindAnyObjectByType<JustDanceGameFlow>();

            if (flow == null)
            {
                throw new InvalidOperationException("JustDanceGameFlow is missing from the UI demo scene.");
            }

            if (flow.cueStrip == null && flow.cueDemo != null)
                flow.cueStrip = flow.cueDemo.GetComponent<CoachCueStrip>();
            ConfigureCoreUi(flow);
            EditorUtility.SetDirty(flow);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, UiDemoScenePath);
        }

        public static void ConfigureCoreUi(JustDanceGameFlow flow)
        {
            if (flow == null) throw new ArgumentNullException(nameof(flow));
            if (flow.videoBackdrop == null)
                throw new InvalidOperationException("A FullscreenVideoBackdrop is required.");

            GameObject videoObject = flow.videoBackdrop.gameObject;
            SongVideoPlayer songVideoPlayer = GetOrAddComponent<SongVideoPlayer>(videoObject);
            VisionBackendLauncher backendLauncher = GetOrAddComponent<VisionBackendLauncher>(videoObject);
            PoseDebugOverlay debugOverlay = GetOrAddComponent<PoseDebugOverlay>(videoObject);
            DanceGameController controller = GetOrAddComponent<DanceGameController>(videoObject);
            backendLauncher.StartOnPlay = false;
            debugOverlay.StartOnPlay = false;
            flow.useCoreGameplay = true;
            flow.coreController = controller;
            flow.videoBackdrop.defaultClip = null;
            flow.videoBackdrop.loop = false;
            flow.videoBackdrop.rememberLastFile = false;
            flow.videoBackdrop.startPlayback = false;
            flow.videoBackdrop.inputEnabled = false;
            flow.videoBackdrop.externallyControlled = true;
            if (flow.cueStrip != null) flow.cueStrip.scrollSpeed = 2.4f;
            if (flow.cueDemo != null) flow.cueDemo.cueInterval = 0.5f;
            JustDanceLab.NeonDemo.EditorTools.GameFlowUiBuilder.BuildCoreStatusPanel(flow);
            EditorUtility.SetDirty(songVideoPlayer);
            EditorUtility.SetDirty(backendLauncher);
            EditorUtility.SetDirty(debugOverlay);
            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(flow.videoBackdrop);
            EditorUtility.SetDirty(flow);
        }

        private static void ConfigureCamera()
        {
            Camera camera = UnityEngine.Object.FindAnyObjectByType<Camera>();

            if (camera == null)
            {
                GameObject cameraObject = new GameObject("Development Camera");
                camera = cameraObject.AddComponent<Camera>();
            }

            camera.tag = "MainCamera";
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.035f, 0.06f, 1.0f);
            camera.transform.position = new Vector3(0.0f, 0.0f, -10.0f);
            EditorUtility.SetDirty(camera);
        }

        private static GameObject GetOrCreateRoot(Scene scene)
        {
            foreach (GameObject candidate in scene.GetRootGameObjects())
            {
                if (candidate.name == "B_CoreDemo")
                {
                    return candidate;
                }
            }

            GameObject root = new GameObject("B_CoreDemo");
            SceneManager.MoveGameObjectToScene(root, scene);
            return root;
        }

        private static T GetOrAddComponent<T>(GameObject gameObject) where T : Component
        {
            T component = gameObject.GetComponent<T>();
            return component != null ? component : gameObject.AddComponent<T>();
        }
    }
}
