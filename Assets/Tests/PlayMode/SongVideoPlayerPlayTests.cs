using System.Collections;
using System.IO;
using Dance.Contracts;
using Dance.Gameplay;
using Dance.Input;
using JustDanceLab.NeonDemo;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

namespace Dance.Tests.PlayMode
{
    public sealed class SongVideoPlayerPlayTests
    {
#if UNITY_EDITOR
        [UnityTest]
        [Explicit("Requires a focused Game view and a local dance_01.mp4 asset.")]
        public IEnumerator CoachDemo_CoreMode_PlaysPausesAndResumesRealVideo()
        {
            string videoPath = Path.Combine(
                Application.streamingAssetsPath,
                "Songs/dance_01/dance_01.mp4");
            if (!File.Exists(videoPath))
                Assert.Ignore("The local dance_01.mp4 integration asset is not installed.");
            if (Application.isBatchMode)
                Assert.Ignore("Real VideoPlayer playback verification requires a focused Editor.");

            DanceGameController core = null;

            try
            {
                EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/NeonDemo/CoachCueDemo.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;

                JustDanceGameFlow flow = Object.FindAnyObjectByType<JustDanceGameFlow>();
                Assert.That(flow, Is.Not.Null);
                Assert.That(flow.State, Is.EqualTo(JustDanceGameFlow.GameFlowState.Lobby));
                core = flow.coreController;
                Assert.That(core, Is.Not.Null);
                core.PoseHealth.FirstFrameTimeoutMs = 10000.0;
                core.PoseHealth.FrameTimeoutMs = 10000.0;

                FakePoseSource fakePose = new FakePoseSource(
                    new[] { CreatePose() },
                    framesPerSecond: 10.0);
                fakePose.Advance(100.0);
                flow.CorePoseSource = fakePose;
                flow.StartSelectedSong();

                float deadline = Time.realtimeSinceStartup + 25.0f;
                while (flow.State == JustDanceGameFlow.GameFlowState.Countdown &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;

                Assert.That(flow.State, Is.EqualTo(JustDanceGameFlow.GameFlowState.Dancing));
                Assert.That(core.CurrentSong.State, Is.EqualTo(GameState.Playing));
                Assert.That(core.CurrentPoseSource, Is.SameAs(fakePose));
                Assert.That(core.GetComponent<VisionBackendLauncher>().IsRunning, Is.False);
                SongVideoPlayer video = core.GetComponent<SongVideoPlayer>();

                while (video.SongTimeMs <= 0.0 && Time.realtimeSinceStartup < deadline)
                    yield return null;

                Assert.That(video.SongTimeMs, Is.GreaterThan(0.0),
                    $"playing={video.IsPlaying}, prepared={video.IsPrepared}, " +
                    $"targetNull={core.GetComponent<UnityEngine.Video.VideoPlayer>().targetTexture == null}, " +
                    $"surface={flow.videoBackdrop.surface.enabled}, core={core.CurrentSong.State}, " +
                    $"health={core.PoseHealth.Status}");
                Assert.That(video.IsPlaying, Is.True);

                flow.videoBackdrop.statusBadge.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
                double pausedAt = video.SongTimeMs;
                yield return new WaitForSecondsRealtime(0.3f);

                Assert.That(core.CurrentSong.State, Is.EqualTo(GameState.Paused));
                Assert.That(video.IsPlaying, Is.False);
                Assert.That(video.SongTimeMs, Is.EqualTo(pausedAt).Within(50.0));

                flow.videoBackdrop.statusBadge.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.3f);

                Assert.That(core.CurrentSong.State, Is.EqualTo(GameState.Playing));
                Assert.That(video.IsPlaying, Is.True);
                Assert.That(video.SongTimeMs, Is.GreaterThan(pausedAt));
            }
            finally
            {
                if (core != null) core.ExitToSongSelection();
            }

            yield return null;
        }
#endif

        private static PoseFrame CreatePose()
        {
            PoseFrame frame = new PoseFrame(0.0);

            for (int i = 0; i < PoseFrame.JointCount; i++)
                frame.SetJoint((JointId)i, new Vector2(0.5f, 0.5f), 1.0f);

            return frame;
        }

        // TODO: B05 验证完整曲终、音频输出和 1080×1920 竖屏显示效果。
        // TODO: B17 测试视频缺失、解码失败、重复停止和组件销毁。
    }
}
