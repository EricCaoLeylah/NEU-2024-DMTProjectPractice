using System.Reflection;
using Dance.Contracts;
using Dance.Gameplay;
using Dance.Input;
using NUnit.Framework;
using UnityEngine;

namespace Dance.Tests
{
    public sealed class PoseDebugOverlayTests
    {
        private GameObject _gameObject;
        private PoseDebugOverlay _overlay;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("PoseDebugOverlayTests");
            _overlay = _gameObject.AddComponent<PoseDebugOverlay>();
            _overlay.StartOnPlay = false;
            _overlay.Port = 0;
            _overlay.CameraPreviewPort = 0;
        }

        [TearDown]
        public void TearDown()
        {
            if (_gameObject != null)
            {
                Object.DestroyImmediate(_gameObject);
            }
        }

        [Test]
        public void CalculateScreenRect_NormalizedValues_ReturnsPixelRectangle()
        {
            Rect result = PoseDebugOverlay.CalculateScreenRect(
                new Rect(0.5f, 0.1f, 0.25f, 0.4f),
                1000.0f,
                2000.0f);

            Assert.That(result, Is.EqualTo(new Rect(500.0f, 200.0f, 250.0f, 800.0f)));
        }

        [Test]
        public void RotateNormalizedPosition_RotatesClockwise()
        {
            Vector2 position = new Vector2(0.25f, 0.5f);

            Assert.That(
                PoseDebugOverlay.RotateNormalizedPosition(position, 0),
                Is.EqualTo(new Vector2(0.25f, 0.5f)));
            Assert.That(
                PoseDebugOverlay.RotateNormalizedPosition(position, 1),
                Is.EqualTo(new Vector2(0.5f, 0.25f)));
            Assert.That(
                PoseDebugOverlay.RotateNormalizedPosition(position, 2),
                Is.EqualTo(new Vector2(0.75f, 0.5f)));
            Assert.That(
                PoseDebugOverlay.RotateNormalizedPosition(position, 3),
                Is.EqualTo(new Vector2(0.5f, 0.75f)));
        }

        [Test]
        public void RotatePixelPosition_MatchesClockwiseNormalizedCoordinates()
        {
            const int sourceWidth = 320;
            const int sourceHeight = 180;

            Assert.That(
                PoseDebugOverlay.RotatePixelPosition(80, 45, sourceWidth, sourceHeight, 1),
                Is.EqualTo(new Vector2Int(45, 239)));
            Assert.That(
                PoseDebugOverlay.RotatePixelPosition(80, 45, sourceWidth, sourceHeight, 2),
                Is.EqualTo(new Vector2Int(239, 134)));
            Assert.That(
                PoseDebugOverlay.RotatePixelPosition(80, 45, sourceWidth, sourceHeight, 3),
                Is.EqualTo(new Vector2Int(134, 80)));
        }

        [Test]
        public void RotateCamera_WrapsAfterFourClicks()
        {
            for (int i = 0; i < 4; i++)
            {
                _overlay.RotateCamera();
            }

            Assert.That(_overlay.CameraRotation, Is.Zero);
        }

        [Test]
        public void CalculatePreviewHeight_MatchesCameraAspect()
        {
            float landscape = PoseDebugOverlay.CalculatePreviewHeight(320.0f, 320, 180, 44.0f);
            float portrait = PoseDebugOverlay.CalculatePreviewHeight(320.0f, 180, 320, 44.0f);

            Assert.That(landscape, Is.EqualTo(224.0f).Within(0.001f));
            Assert.That(portrait, Is.EqualTo(44.0f + 320.0f * 320.0f / 180.0f).Within(0.001f));
        }

        [Test]
        public void CalculateAspectRect_PreservesCameraAspectAndCentersImage()
        {
            Rect result = PoseDebugOverlay.CalculateAspectRect(
                new Rect(100.0f, 200.0f, 320.0f, 800.0f),
                320,
                180);

            Assert.That(result.width, Is.EqualTo(320.0f).Within(0.001f));
            Assert.That(result.height, Is.EqualTo(180.0f).Within(0.001f));
            Assert.That(result.x, Is.EqualTo(100.0f).Within(0.001f));
            Assert.That(result.y, Is.EqualTo(510.0f).Within(0.001f));
        }

        [Test]
        public void ProjectJoint_MirrorSetting_FlipsOnlyHorizontalCoordinate()
        {
            Rect target = new Rect(100.0f, 200.0f, 400.0f, 600.0f);
            Vector2 position = new Vector2(0.25f, 0.5f);

            Vector2 normal = PoseDebugOverlay.ProjectJoint(position, target, mirrorX: false);
            Vector2 mirrored = PoseDebugOverlay.ProjectJoint(position, target, mirrorX: true);

            Assert.That(normal, Is.EqualTo(new Vector2(200.0f, 500.0f)));
            Assert.That(mirrored, Is.EqualTo(new Vector2(400.0f, 500.0f)));
        }

        [Test]
        public void CountReliableJoints_FiltersLowConfidenceAndInvalidPositions()
        {
            PoseFrame frame = CreateReliableFrame(1234.0);
            frame.SetJoint(JointId.LeftShoulder, new Vector2(0.5f, 0.5f), 0.2f);
            frame.SetJoint(JointId.RightShoulder, new Vector2(1.2f, 0.5f), 1.0f);
            frame.SetJoint(JointId.LeftElbow, new Vector2(float.NaN, 0.5f), 1.0f);

            int count = PoseDebugOverlay.CountReliableJoints(frame, 0.5f);

            Assert.That(count, Is.EqualTo(PoseFrame.JointCount - 3));
        }

        [Test]
        public void SetPoseSource_FakeSource_DisplaysLatestFrame()
        {
            PoseFrame frame = CreateReliableFrame(1234.0);
            FakePoseSource source = new FakePoseSource(new[] { frame }, framesPerSecond: 10.0);

            _overlay.SetPoseSource(source);
            source.Advance(100.0);

            Assert.That(_overlay.PoseSource, Is.SameAs(source));
            Assert.That(_overlay.OwnsPoseSource, Is.False);
            Assert.That(_overlay.UdpSource, Is.Null);
            Assert.That(_overlay.StatusText, Does.Contain("1234").And.Contain("12/12"));
        }

        [Test]
        public void Start_WithBackendLauncher_UsesBackendPort()
        {
            VisionBackendLauncher backendLauncher = _gameObject.AddComponent<VisionBackendLauncher>();
            backendLauncher.StartOnPlay = false;
            backendLauncher.Port = 0;
            _overlay.StartOnPlay = true;

            typeof(PoseDebugOverlay)
                .GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_overlay, null);

            Assert.That(_overlay.UdpSource, Is.Not.Null);
            Assert.That(_overlay.UdpSource.Port, Is.Zero);
            Assert.That(_overlay.UdpSource.IsRunning, Is.True);
            Assert.That(_overlay.IsCameraPreviewRunning, Is.True);
        }

        [Test]
        public void StartDefaultSource_CalledTwice_ReusesSource()
        {
            _overlay.StartDefaultSource();
            IPoseSource source = _overlay.PoseSource;
            UdpPoseSource udpSource = _overlay.UdpSource;

            _overlay.StartDefaultSource();

            Assert.That(_overlay.PoseSource, Is.SameAs(source));
            Assert.That(_overlay.UdpSource, Is.SameAs(udpSource));
            Assert.That(_overlay.OwnsPoseSource, Is.True);
            Assert.That(udpSource.IsRunning, Is.True);
        }

        [Test]
        public void StopCameraPreview_StopsReceiver()
        {
            _overlay.StartCameraPreview();

            _overlay.StopCameraPreview();

            Assert.That(_overlay.IsCameraPreviewRunning, Is.False);
        }

        [Test]
        public void StopPoseSource_OwnedUdp_StopsReceiver()
        {
            _overlay.StartDefaultSource();
            UdpPoseSource udpSource = _overlay.UdpSource;

            _overlay.StopPoseSource();

            Assert.That(udpSource.IsRunning, Is.False);
            Assert.That(_overlay.PoseSource, Is.Null);
            Assert.That(_overlay.UdpSource, Is.Null);
            Assert.That(_overlay.OwnsPoseSource, Is.False);
        }

        [Test]
        public void SetPoseSource_ReplacingOwnedSource_StopsPreviousReceiver()
        {
            _overlay.StartDefaultSource();
            UdpPoseSource udpSource = _overlay.UdpSource;
            FakePoseSource replacement = new FakePoseSource(new[] { CreateReliableFrame(0.0) });

            _overlay.SetPoseSource(replacement);

            Assert.That(udpSource.IsRunning, Is.False);
            Assert.That(_overlay.PoseSource, Is.SameAs(replacement));
            Assert.That(_overlay.OwnsPoseSource, Is.False);
        }

        [Test]
        public void SetPoseSource_SameOwnedSource_DoesNotStopReceiver()
        {
            _overlay.StartDefaultSource();
            IPoseSource source = _overlay.PoseSource;
            UdpPoseSource udpSource = _overlay.UdpSource;

            _overlay.SetPoseSource(source);

            Assert.That(_overlay.PoseSource, Is.SameAs(source));
            Assert.That(_overlay.UdpSource, Is.SameAs(udpSource));
            Assert.That(_overlay.OwnsPoseSource, Is.True);
            Assert.That(udpSource.IsRunning, Is.True);
        }

        [Test]
        public void Destroy_ExternalUdp_LeavesReceiverRunning()
        {
            UdpPoseSource externalSource = new UdpPoseSource(port: 0);

            try
            {
                externalSource.Start();
                _overlay.SetPoseSource(externalSource);

                Object.DestroyImmediate(_gameObject);
                _gameObject = null;
                _overlay = null;

                Assert.That(externalSource.IsRunning, Is.True);
            }
            finally
            {
                externalSource.Dispose();
            }
        }

        [Test]
        public void CreateRoundedTexture_CornerTransparentCenterOpaque()
        {
            Color tint = new Color(0.1f, 0.2f, 0.3f, 0.8f);
            Texture2D texture = PoseDebugOverlay.CreateRoundedTexture(40, 7, tint);

            try
            {
                Color corner = texture.GetPixel(0, 0);
                Color center = texture.GetPixel(20, 20);
                Assert.That(corner.a, Is.Zero);
                Assert.That(center.r, Is.EqualTo(tint.r).Within(0.002f));
                Assert.That(center.g, Is.EqualTo(tint.g).Within(0.002f));
                Assert.That(center.b, Is.EqualTo(tint.b).Within(0.002f));
                Assert.That(center.a, Is.EqualTo(tint.a).Within(0.002f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void ToggleCollapsed_SwitchesWindowState()
        {
            Assert.That(_overlay.Collapsed, Is.False);

            _overlay.ToggleCollapsed();
            Assert.That(_overlay.Collapsed, Is.True);

            _overlay.ToggleCollapsed();
            Assert.That(_overlay.Collapsed, Is.False);
        }

        [Test]
        public void ShouldDisplay_WithController_RequiresPlayingOrPausedState()
        {
            _gameObject.AddComponent<SongVideoPlayer>();
            DanceGameController controller = _gameObject.AddComponent<DanceGameController>();
            typeof(DanceGameController)
                .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(controller, null);
            typeof(PoseDebugOverlay)
                .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_overlay, null);
            PoseFrame[] frames = { new PoseFrame(0.0) };
            FakePoseSource poseSource = new FakePoseSource(frames);
            DanceGameFlow flow = controller.StartSong(
                "overlay_test",
                "Songs/missing.mp4",
                frames,
                poseSource);

            Assert.That(_overlay.ShouldDisplay, Is.False);

            typeof(DanceGameFlow)
                .GetField("<State>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(flow, GameState.Playing);
            Assert.That(_overlay.ShouldDisplay, Is.True);

            typeof(DanceGameFlow)
                .GetField("<State>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(flow, GameState.Paused);
            Assert.That(_overlay.ShouldDisplay, Is.True);

            controller.StopSong();
            Assert.That(_overlay.ShouldDisplay, Is.False);
        }

        private static PoseFrame CreateReliableFrame(double captureTimeMs)
        {
            PoseFrame frame = new PoseFrame(captureTimeMs);

            for (int i = 0; i < PoseFrame.JointCount; i++)
            {
                frame.SetJoint((JointId)i, new Vector2(0.5f, 0.5f), 1.0f);
            }

            return frame;
        }
    }
}
