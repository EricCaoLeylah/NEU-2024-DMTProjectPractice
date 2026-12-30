using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Dance.Contracts;
using Dance.Gameplay;
using Dance.Gameplay.Songs;
using Dance.Input;
using Dance.Scoring;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;

namespace Dance.Tests
{
    public sealed class DanceGameControllerTests
    {
        private GameObject _gameObject;
        private DanceGameController _controller;
        private VisionBackendLauncher _backendLauncher;
        private PoseDebugOverlay _debugOverlay;
        private FakePoseSource _poseSource;
        private PoseFrame[] _referenceFrames;
        private string _tempStreamingAssetsRoot;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("DanceGameControllerTests");
            _gameObject.AddComponent<SongVideoPlayer>();
            _debugOverlay = _gameObject.AddComponent<PoseDebugOverlay>();
            _controller = _gameObject.AddComponent<DanceGameController>();
            typeof(DanceGameController)
                .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_controller, null);
            _backendLauncher = _gameObject.GetComponent<VisionBackendLauncher>();
            _backendLauncher.StartOnPlay = false;
            _referenceFrames = new[] { new PoseFrame(0.0) };
            _poseSource = new FakePoseSource(_referenceFrames);
        }

        [TearDown]
        public void TearDown()
        {
            typeof(DanceGameController)
                .GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_controller, null);
            _backendLauncher.StopBackend();
            UnityEngine.Object.DestroyImmediate(_gameObject);

            if (!string.IsNullOrEmpty(_tempStreamingAssetsRoot) &&
                Directory.Exists(_tempStreamingAssetsRoot))
            {
                Directory.Delete(_tempStreamingAssetsRoot, true);
            }
        }

        [Test]
        public void StartSong_WithFakeSource_StartsCountdown()
        {
            DanceGameFlow flow = StartSong();

            Assert.That(flow, Is.SameAs(_controller.CurrentSong));
            Assert.That(flow.State, Is.EqualTo(GameState.Countdown));
            Assert.That(flow.CountdownRemainingMs, Is.EqualTo(3000.0));
        }

        [Test]
        public void Tick_MissingVideoAfterCountdown_ReportsErrorAndReturnsReady()
        {
            DanceGameFlow flow = StartSong();
            string error = null;
            _controller.SongPlaybackFailed += message => error = message;

            _controller.Tick(3000.0);

            Assert.That(error, Is.Not.Null.And.Contains("missing.mp4"));
            Assert.That(flow.State, Is.EqualTo(GameState.Ready));
            Assert.That(flow.Score.JudgedCount, Is.Zero);
        }

        [Test]
        public void StopSong_FromCountdown_ClearsCurrentSong()
        {
            _controller.StartSong("song_01", "Songs/missing.mp4", _referenceFrames, _poseSource);

            _controller.StopSong();

            Assert.That(_controller.CurrentSong, Is.Null);
        }

        [Test]
        public void StartSong_WhileSongIsActive_Throws()
        {
            StartSong();

            Assert.Throws<InvalidOperationException>(() => StartSong());
        }

        [Test]
        public void StartSong_NullReferenceFrames_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _controller.StartSong(
                "song_01",
                "Songs/missing.mp4",
                null,
                _poseSource));
        }

        [Test]
        public void StartSong_WithFakeSource_DoesNotStartBackend()
        {
            _backendLauncher.BackendDirectory = Path.Combine(
                Path.GetTempPath(),
                Guid.NewGuid().ToString("N"));

            DanceGameFlow flow = StartSong();

            Assert.That(flow.State, Is.EqualTo(GameState.Countdown));
            Assert.That(_backendLauncher.IsRunning, Is.False);
        }

        [Test]
        public void StartSong_WithDefaultSource_StartsRealBackend()
        {
            string backendDirectory = CreateSleepingBackend();
            _backendLauncher.BackendDirectory = backendDirectory;
            _backendLauncher.PythonExecutable = "python";

            try
            {
                DanceGameFlow flow = _controller.StartSong(
                    "song_01",
                    "Songs/missing.mp4",
                    _referenceFrames);

                Assert.That(flow.State, Is.EqualTo(GameState.Countdown));
                Assert.That(_backendLauncher.IsRunning, Is.True);
                Assert.That(_debugOverlay.PoseSource, Is.SameAs(_controller.CurrentPoseSource));
                Assert.That(_debugOverlay.UdpSource, Is.Not.Null);
                Assert.That(_debugOverlay.OwnsPoseSource, Is.False);
            }
            finally
            {
                _backendLauncher.StopBackend();
                Directory.Delete(backendDirectory, true);
            }
        }

        [Test]
        public void StartSong_BackendCannotStart_ReportsFailureAndStaysReady()
        {
            _backendLauncher.BackendDirectory = Path.Combine(
                Path.GetTempPath(),
                Guid.NewGuid().ToString("N"));
            _backendLauncher.PythonExecutable = "python";
            string error = null;
            _controller.BackendStartupFailed += message => error = message;

            Assert.Throws<DirectoryNotFoundException>(() => _controller.StartSong(
                "song_01",
                "Songs/missing.mp4",
                _referenceFrames));

            Assert.That(error, Is.Not.Null.And.Contains(_backendLauncher.BackendDirectory));
            Assert.That(_controller.CurrentSong, Is.Null);
        }

        [Test]
        public void StartSong_ExistingLeaderboard_LoadsScores()
        {
            string songId = "controller_" + Guid.NewGuid().ToString("N");
            LocalLeaderboard leaderboard = new LocalLeaderboard(songId);
            leaderboard.Submit(new SongResult
            {
                SongId = songId,
                TotalScore = 3200,
                CompletedAtUtcTicks = 100
            });

            try
            {
                DanceGameFlow flow = _controller.StartSong(
                    songId,
                    "Songs/missing.mp4",
                    _referenceFrames,
                    _poseSource);

                Assert.That(flow.State, Is.EqualTo(GameState.Countdown));
                Assert.That(_controller.LastResult, Is.Null);
                Assert.That(_controller.Leaderboard.Count, Is.EqualTo(1));
                Assert.That(_controller.Leaderboard[0].TotalScore, Is.EqualTo(3200));
            }
            finally
            {
                leaderboard.Clear();
            }
        }

        [Test]
        public void Complete_CurrentSong_SavesResultAndRaisesEvent()
        {
            string songId = "controller_" + Guid.NewGuid().ToString("N");
            LocalLeaderboard leaderboard = new LocalLeaderboard(songId);
            DanceGameFlow flow = _controller.StartSong(
                songId,
                "Songs/missing.mp4",
                _referenceFrames,
                _poseSource);
            SongResult eventResult = null;
            _controller.SongCompleted += result => eventResult = result;
            typeof(DanceGameFlow)
                .GetField("<State>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(flow, GameState.Playing);

            try
            {
                flow.Complete();

                Assert.That(eventResult, Is.SameAs(flow.Result));
                Assert.That(_controller.LastResult, Is.SameAs(flow.Result));
                Assert.That(_controller.Leaderboard.Count, Is.EqualTo(1));
                Assert.That(_controller.LoadLeaderboard(songId)[0].SongId, Is.EqualTo(songId));
            }
            finally
            {
                leaderboard.Clear();
            }
        }

        [Test]
        public void StartSong_CustomBackendPort_UsesSamePortForUdpAndOverlay()
        {
            string backendDirectory = CreateSleepingBackend();
            int port = GetFreeUdpPort();
            _backendLauncher.BackendDirectory = backendDirectory;
            _backendLauncher.PythonExecutable = "python";
            _backendLauncher.Port = port;

            try
            {
                _controller.StartSong("song_01", "Songs/missing.mp4", _referenceFrames);

                UdpPoseSource udpSource = _debugOverlay.UdpSource;
                Assert.That(udpSource, Is.Not.Null);
                Assert.That(udpSource.Port, Is.EqualTo(port));
                Assert.That(udpSource.BoundPort, Is.EqualTo(port));
                Assert.That(_debugOverlay.Port, Is.EqualTo(port));
                Assert.That(_debugOverlay.PoseSource, Is.SameAs(_controller.CurrentPoseSource));
            }
            finally
            {
                _backendLauncher.StopBackend();
                Directory.Delete(backendDirectory, true);
            }
        }

        [Test]
        public void Awake_WithDebugOverlay_DisablesStandaloneSourceStartup()
        {
            Assert.That(_debugOverlay.StartOnPlay, Is.False);
        }

        [Test]
        public void StartSong_WithFakeSource_SharesSourceWithDebugOverlay()
        {
            StartSong();

            Assert.That(_controller.CurrentPoseSource, Is.SameAs(_poseSource));
            Assert.That(_debugOverlay.PoseSource, Is.SameAs(_poseSource));
            Assert.That(_debugOverlay.OwnsPoseSource, Is.False);
        }

        [Test]
        public void StartSong_DebugOverlayAlreadyRunning_ReusesItsSingleUdpSource()
        {
            string backendDirectory = CreateSleepingBackend();
            _backendLauncher.BackendDirectory = backendDirectory;
            _backendLauncher.PythonExecutable = "python";
            int port = GetFreeUdpPort();
            _backendLauncher.Port = port;
            _debugOverlay.Port = port;
            _debugOverlay.StartDefaultSource();
            IPoseSource sharedSource = _debugOverlay.PoseSource;
            UdpPoseSource sharedUdp = _debugOverlay.UdpSource;

            try
            {
                _controller.StartSong("song_01", "Songs/missing.mp4", _referenceFrames);

                Assert.That(_controller.CurrentPoseSource, Is.SameAs(sharedSource));
                Assert.That(_debugOverlay.PoseSource, Is.SameAs(sharedSource));
                Assert.That(_debugOverlay.UdpSource, Is.SameAs(sharedUdp));
                Assert.That(_debugOverlay.OwnsPoseSource, Is.True);
                Assert.That(sharedUdp.IsRunning, Is.True);
            }
            finally
            {
                _backendLauncher.StopBackend();
                Directory.Delete(backendDirectory, true);
            }
        }

        [Test]
        public void StartSong_ById_LoadsDefinitionChartAndJudgementInterval()
        {
            string root = CreateSongFiles("catalog_song", 250.0);
            SongCatalog catalog = SongCatalog.Load(Path.Combine(
                root,
                SongCatalog.DefaultCatalogRelativePath));
            _controller.ConfigureSongs(catalog, root);

            DanceGameFlow flow = _controller.StartSong("CATALOG_SONG", _poseSource);

            Assert.That(flow.State, Is.EqualTo(GameState.Countdown));
            Assert.That(flow.SongId, Is.EqualTo("catalog_song"));
            Assert.That(flow.JudgementIntervalMs, Is.EqualTo(250.0));
            Assert.That(_controller.CurrentReferenceAspect, Is.EqualTo(0.75f).Within(0.00001f));
            Assert.That(_controller.PlayerAspect, Is.EqualTo(1280.0f / 720.0f).Within(0.00001f));
            Assert.That(_controller.CurrentSongDefinition.DisplayName, Is.EqualTo("目录歌曲"));
            Assert.That(
                _controller.CurrentVideoRelativePath,
                Is.EqualTo("Songs/catalog_song/video.mp4"));
            Assert.That(_controller.CurrentPoseSource, Is.SameAs(_poseSource));
            Assert.That(_backendLauncher.IsRunning, Is.False);

            _controller.StopSong();
            Assert.That(_controller.CurrentSongDefinition, Is.Null);
            Assert.That(_controller.CurrentVideoRelativePath, Is.Null);
        }

        [Test]
        public void StartSong_ByIdWithUnknownId_DoesNotStartBackend()
        {
            string root = CreateSongFiles("catalog_song", 500.0);
            _controller.ConfigureSongs(SongCatalog.Load(Path.Combine(
                root,
                SongCatalog.DefaultCatalogRelativePath)), root);

            Assert.Throws<KeyNotFoundException>(() => _controller.StartSong("unknown", _poseSource));
            Assert.That(_controller.CurrentSong, Is.Null);
            Assert.That(_backendLauncher.IsRunning, Is.False);
        }

        [Test]
        public void ConfigureSongs_WhileSongIsActive_Throws()
        {
            StartSong();
            string root = CreateSongFiles("catalog_song", 500.0);
            SongCatalog catalog = SongCatalog.Load(Path.Combine(
                root,
                SongCatalog.DefaultCatalogRelativePath));

            Assert.Throws<InvalidOperationException>(() => _controller.ConfigureSongs(catalog, root));
        }

        [Test]
        public void PauseAndResume_DuringCountdown_DoNotAdvanceTime()
        {
            DanceGameFlow flow = StartSong();
            int pausedCount = 0;
            int resumedCount = 0;
            _controller.SongPaused += () => pausedCount++;
            _controller.SongResumed += () => resumedCount++;
            _controller.Tick(1000.0);

            _controller.PauseSong();
            _controller.Tick(500.0);

            Assert.That(flow.State, Is.EqualTo(GameState.Paused));
            Assert.That(flow.CountdownRemainingMs, Is.EqualTo(2000.0));

            _controller.ResumeSong();
            _controller.Tick(500.0);

            Assert.That(flow.State, Is.EqualTo(GameState.Countdown));
            Assert.That(flow.CountdownRemainingMs, Is.EqualTo(1500.0));
            Assert.That(pausedCount, Is.EqualTo(1));
            Assert.That(resumedCount, Is.EqualTo(1));
            Assert.That(_backendLauncher.IsRunning, Is.False);
        }

        [Test]
        public void RestartSong_ResetsScoreAndReusesPoseSource()
        {
            DanceGameFlow flow = StartSong();
            typeof(DanceGameFlow)
                .GetField("<State>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(flow, GameState.Playing);
            flow.JudgeTo(0.0);
            string videoPath = _controller.CurrentVideoRelativePath;

            _controller.RestartSong();

            Assert.That(_controller.CurrentSong, Is.Not.SameAs(flow));
            Assert.That(_controller.CurrentSong.State, Is.EqualTo(GameState.Countdown));
            Assert.That(_controller.CurrentSong.Score.JudgedCount, Is.Zero);
            Assert.That(_controller.CurrentSong.Score.TotalScore, Is.Zero);
            Assert.That(_controller.CurrentPoseSource, Is.SameAs(_poseSource));
            Assert.That(_controller.CurrentVideoRelativePath, Is.EqualTo(videoPath));
            Assert.That(_controller.LastResult, Is.Null);
        }

        [Test]
        public void NextSong_CyclesThroughCatalogAndResetsSession()
        {
            string root = CreateSongFiles("catalog_song", 250.0);
            SongDefinition first = new SongDefinition
            {
                SongId = "catalog_song",
                DisplayName = "第一首",
                VideoRelativePath = "Songs/catalog_song/video.mp4",
                ChartRelativePath = "Songs/catalog_song/chart.json",
                JudgementIntervalMs = 250.0
            };
            SongDefinition second = new SongDefinition
            {
                SongId = "catalog_next",
                DisplayName = "第二首",
                VideoRelativePath = "Songs/catalog_next/video.mp4",
                ChartRelativePath = "Songs/catalog_song/chart.json",
                JudgementIntervalMs = 400.0
            };
            SongCatalog catalog = SongCatalog.FromJson(JsonConvert.SerializeObject(new
            {
                Songs = new[] { first, second }
            }));
            _controller.ConfigureSongs(catalog, root);
            _controller.StartSong(first.SongId, _poseSource);

            _controller.NextSong();

            Assert.That(_controller.CurrentSong.SongId, Is.EqualTo(second.SongId));
            Assert.That(_controller.CurrentSong.JudgementIntervalMs, Is.EqualTo(400.0));
            Assert.That(_controller.CurrentSong.State, Is.EqualTo(GameState.Countdown));
            Assert.That(_controller.CurrentSong.Score.TotalScore, Is.Zero);
            Assert.That(_controller.CurrentPoseSource, Is.SameAs(_poseSource));

            _controller.NextSong();
            Assert.That(_controller.CurrentSong.SongId, Is.EqualTo(first.SongId));
        }

        [Test]
        public void ExitToSongSelection_StopsBackendAndReleasesUdp()
        {
            string backendDirectory = CreateSleepingBackend();
            _backendLauncher.BackendDirectory = backendDirectory;
            _backendLauncher.PythonExecutable = "python";
            _backendLauncher.Port = GetFreeUdpPort();
            int exitedCount = 0;
            _controller.ExitedToSongSelection += () => exitedCount++;

            try
            {
                _controller.StartSong("song_01", "Songs/missing.mp4", _referenceFrames);
                UdpPoseSource udpSource = _debugOverlay.UdpSource;
                Assert.That(udpSource.IsRunning, Is.True);
                Assert.That(_backendLauncher.IsRunning, Is.True);

                _controller.ExitToSongSelection();

                Assert.That(_controller.CurrentSong, Is.Null);
                Assert.That(_controller.CurrentPoseSource, Is.Null);
                Assert.That(_debugOverlay.PoseSource, Is.Null);
                Assert.That(_backendLauncher.IsRunning, Is.False);
                Assert.That(udpSource.IsRunning, Is.False);
                Assert.That(exitedCount, Is.EqualTo(1));
            }
            finally
            {
                _backendLauncher.StopBackend();
                Directory.Delete(backendDirectory, true);
            }
        }

        [Test]
        public void Tick_StalledPose_PausesSongAndRaisesHealthEvent()
        {
            _poseSource.Advance(1000.0);
            DanceGameFlow flow = StartSong();
            typeof(DanceGameFlow)
                .GetField("<State>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(flow, GameState.Playing);
            _controller.PoseHealth.FrameTimeoutMs = 100.0;
            PoseHealthStatus? reported = null;
            _controller.PoseHealthChanged += (status, message) => reported = status;

            _controller.Tick(50.0);
            Assert.That(flow.State, Is.EqualTo(GameState.Playing));
            _controller.Tick(100.0);

            Assert.That(flow.State, Is.EqualTo(GameState.Paused));
            Assert.That(_controller.PoseHealth.Status, Is.EqualTo(PoseHealthStatus.FrameStalled));
            Assert.That(reported, Is.EqualTo(PoseHealthStatus.FrameStalled));
            Assert.Throws<InvalidOperationException>(() => _controller.ResumeSong());
        }

        [Test]
        public void Tick_FirstFrameTimeoutThenRecovery_ContinuesWithoutInterruption()
        {
            _referenceFrames[0].SetJoint(JointId.LeftShoulder, new Vector2(0.5f, 0.5f), 1.0f);
            DanceGameFlow flow = StartSong();
            _controller.PoseHealth.FirstFrameTimeoutMs = 100.0;
            _controller.Tick(100.0);

            Assert.That(flow.State, Is.EqualTo(GameState.Countdown));
            Assert.That(_controller.PoseHealth.Status, Is.EqualTo(PoseHealthStatus.FirstFrameTimeout));

            _poseSource.Advance(1000.0);
            _controller.Tick(16.0);

            Assert.That(_controller.PoseHealth.Status, Is.EqualTo(PoseHealthStatus.Healthy));
            Assert.That(flow.State, Is.EqualTo(GameState.Countdown));
        }

        private string CreateSongFiles(string songId, double judgementIntervalMs)
        {
            _tempStreamingAssetsRoot = Path.Combine(
                Path.GetTempPath(),
                "DanceGameControllerSongTests",
                Guid.NewGuid().ToString("N"));
            string songDirectory = Path.Combine(
                _tempStreamingAssetsRoot,
                "Songs",
                songId);
            Directory.CreateDirectory(songDirectory);
            SongDefinition definition = new SongDefinition
            {
                SongId = songId,
                DisplayName = "目录歌曲",
                VideoRelativePath = $"Songs/{songId}/video.mp4",
                ChartRelativePath = $"Songs/{songId}/chart.json",
                JudgementIntervalMs = judgementIntervalMs
            };
            File.WriteAllText(
                Path.Combine(_tempStreamingAssetsRoot, SongCatalog.DefaultCatalogRelativePath),
                JsonConvert.SerializeObject(new { Songs = new[] { definition } }));
            PoseFrame chartFrame = new PoseFrame(0.0);

            for (int i = 0; i < PoseFrame.JointCount; i++)
            {
                chartFrame.SetJoint((JointId)i, new Vector2(0.5f, 0.5f), 1.0f);
            }

            File.WriteAllText(
                Path.Combine(songDirectory, "chart.json"),
                JsonUtility.ToJson(new ChartData
                {
                    Frames = new[] { chartFrame },
                    VideoWidth = 1080,
                    VideoHeight = 1440
                }));
            return _tempStreamingAssetsRoot;
        }

        [Serializable]
        private sealed class ChartData
        {
            public PoseFrame[] Frames;
            public int VideoWidth;
            public int VideoHeight;
        }

        private static int GetFreeUdpPort()
        {
            using (UdpClient client = new UdpClient(0))
            {
                return ((IPEndPoint)client.Client.LocalEndPoint).Port;
            }
        }

        private static string CreateSleepingBackend()
        {
            string backendDirectory = Path.Combine(
                Path.GetTempPath(),
                "DanceGameControllerBackendTests",
                Guid.NewGuid().ToString("N"));
            string mainDirectory = Path.Combine(backendDirectory, "src", "live");
            Directory.CreateDirectory(mainDirectory);
            File.WriteAllText(
                Path.Combine(mainDirectory, "main.py"),
                "import time\ntime.sleep(30)\n");
            return backendDirectory;
        }

        private DanceGameFlow StartSong()
        {
            return _controller.StartSong(
                "song_01",
                "Songs/missing.mp4",
                _referenceFrames,
                _poseSource);
        }
    }
}
