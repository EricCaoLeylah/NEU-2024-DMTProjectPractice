using System;
using System.Collections;
using Dance.Gameplay;
using Dance.Gameplay.Development;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

namespace Dance.Tests.PlayMode
{
    public sealed class DanceGameFlowPlayTests
    {
#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator CoreDemoScene_FakeDataCompletesAndRestartsWithoutBackend()
        {
            string songId = "playmode_demo_" + Guid.NewGuid().ToString("N");
            LocalLeaderboard leaderboard = new LocalLeaderboard(songId);
            FakeDanceDemo demo = null;

            try
            {
                EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/Scenes/Development/B_CoreDemo.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;

                demo = UnityEngine.Object.FindFirstObjectByType<FakeDanceDemo>();
                Assert.That(demo, Is.Not.Null);
                demo.StopDemo();
                demo.PlayOnStart = false;
                demo.enabled = false;
                demo.SongId = songId;
                demo.CountdownMs = 100.0;
                demo.DurationMs = 1000.0;
                demo.JudgementIntervalMs = 500.0;
                demo.FramesPerSecond = 10.0;

                demo.StartDemo();
                VisionBackendLauncher backend = demo.GetComponent<VisionBackendLauncher>();
                PoseDebugOverlay overlay = demo.GetComponent<PoseDebugOverlay>();
                Assert.That(backend.StartOnPlay, Is.False);
                Assert.That(backend.IsRunning, Is.False);
                Assert.That(overlay.UdpSource, Is.Null);
                Assert.That(overlay.PoseSource, Is.SameAs(demo.PoseSource));

                demo.Tick(100.0);
                Assert.That(demo.State, Is.EqualTo(GameState.WaitingForSong));
                demo.Tick(99.0);
                Assert.That(demo.State, Is.EqualTo(GameState.WaitingForSong));
                demo.Tick(1.0);
                Assert.That(demo.State, Is.EqualTo(GameState.Playing));

                demo.Tick(500.0);
                demo.Tick(500.0);
                Assert.That(demo.State, Is.EqualTo(GameState.Completed));
                Assert.That(demo.LastResult.TotalScore, Is.EqualTo(300));
                Assert.That(demo.Leaderboard.Count, Is.EqualTo(1));
                Assert.That(backend.IsRunning, Is.False);

                demo.StartDemo();
                Assert.That(demo.State, Is.EqualTo(GameState.Countdown));
                Assert.That(demo.LastResult, Is.Null);
                Assert.That(demo.TotalScore, Is.Zero);
                Assert.That(demo.Leaderboard.Count, Is.EqualTo(1));
            }
            finally
            {
                leaderboard.Clear();

                if (demo != null)
                {
                    UnityEngine.Object.Destroy(demo.gameObject);
                }
            }

            yield return null;
        }
#endif

        // TODO: B09 验证暂停、继续、重开、退出选歌和下一首的资源状态。
        // TODO: B10 使用一首真实歌曲完成端到端测试，并核对谱面与视频时间。
        // TODO: B16 连续播放全部歌曲，检查音画漂移和跨歌曲状态残留。
    }
}
