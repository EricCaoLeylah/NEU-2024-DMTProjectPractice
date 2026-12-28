using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Dance.Editor
{
    public static class DanceProjectScaffolding
    {
        private const string CoreDemoScenePath = "Assets/Scenes/Development/B_CoreDemo.unity";

        [MenuItem("Dance/Create B Core Demo")]
        public static void CreateCoreDemo()
        {
            if (File.Exists(CoreDemoScenePath))
            {
                throw new InvalidOperationException($"Scene already exists: {CoreDemoScenePath}");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(CoreDemoScenePath));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // TODO: B06 添加 DanceGameController、SongVideoPlayer、VisionBackendLauncher 和 PoseDebugOverlay。
            // TODO: B06 添加 FakeDanceDemo，并配置开发用 RenderTexture 和临时显示界面。
            // TODO: B24 场景内容稳定后，将正式主场景加入 Editor Build Settings。

            EditorSceneManager.SaveScene(scene, CoreDemoScenePath);
        }
    }
}
