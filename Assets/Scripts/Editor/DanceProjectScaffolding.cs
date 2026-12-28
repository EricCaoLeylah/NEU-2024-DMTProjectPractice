using System.IO;
using Dance.Gameplay;
using Dance.Gameplay.Development;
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

            // TODO: B24 场景内容稳定后，将正式主场景加入 Editor Build Settings。
        }

        private static void ConfigureCamera()
        {
            Camera camera = Object.FindFirstObjectByType<Camera>();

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
