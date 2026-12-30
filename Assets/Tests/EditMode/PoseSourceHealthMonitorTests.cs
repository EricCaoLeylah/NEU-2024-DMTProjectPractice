using Dance.Contracts;
using Dance.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Dance.Tests
{
    public sealed class PoseSourceHealthMonitorTests
    {
        private PoseSourceHealthMonitor _monitor;

        [SetUp]
        public void SetUp()
        {
            _monitor = new PoseSourceHealthMonitor
            {
                FirstFrameTimeoutMs = 1000.0,
                FrameTimeoutMs = 500.0,
                InvalidPacketThreshold = 3
            };
        }

        [Test]
        public void Update_NoFirstFrame_TimesOut()
        {
            Assert.That(_monitor.Update(999.0, null),
                Is.EqualTo(PoseHealthStatus.WaitingForFirstFrame));
            Assert.That(_monitor.Update(1.0, null),
                Is.EqualTo(PoseHealthStatus.FirstFrameTimeout));
            Assert.That(_monitor.ShouldPause, Is.False);
        }

        [Test]
        public void Update_NewValidFrame_ReportsHealthy()
        {
            PoseFrame frame = CreateFrame(100.0, 1.0f);

            PoseHealthStatus status = _monitor.Update(16.0, frame);

            Assert.That(status, Is.EqualTo(PoseHealthStatus.Healthy));
            Assert.That(_monitor.TimeWithoutNewFrameMs, Is.Zero);
            Assert.That(_monitor.ShouldPause, Is.False);
        }

        [Test]
        public void Update_NewFramesWithoutPlayer_ReportsWaitingWithoutPausing()
        {
            PoseFrame frame = CreateFrame(100.0, 0.1f);

            PoseHealthStatus status = _monitor.Update(16.0, frame);

            Assert.That(status, Is.EqualTo(PoseHealthStatus.WaitingForPlayer));
            Assert.That(_monitor.ShouldPause, Is.False);
        }

        [Test]
        public void Update_StalledFrame_PausesThenRecoversWithNewFrame()
        {
            PoseFrame first = CreateFrame(100.0, 1.0f);
            _monitor.Update(16.0, first);

            Assert.That(_monitor.Update(499.0, first),
                Is.EqualTo(PoseHealthStatus.Healthy));
            Assert.That(_monitor.Update(1.0, first),
                Is.EqualTo(PoseHealthStatus.FrameStalled));
            Assert.That(_monitor.ShouldPause, Is.True);

            PoseFrame recovered = CreateFrame(200.0, 1.0f);
            Assert.That(_monitor.Update(16.0, recovered),
                Is.EqualTo(PoseHealthStatus.Healthy));
            Assert.That(_monitor.TimeWithoutNewFrameMs, Is.Zero);
        }

        [Test]
        public void Update_InvalidPacketsAccumulateWithoutValidFrame()
        {
            Assert.That(_monitor.Update(16.0, null, invalidPacketCount: 1),
                Is.EqualTo(PoseHealthStatus.WaitingForFirstFrame));
            Assert.That(_monitor.Update(16.0, null, invalidPacketCount: 2),
                Is.EqualTo(PoseHealthStatus.WaitingForFirstFrame));
            Assert.That(_monitor.Update(16.0, null, invalidPacketCount: 3),
                Is.EqualTo(PoseHealthStatus.InvalidPackets));
        }

        [Test]
        public void Update_CaptureTimeRollback_ReportsError()
        {
            _monitor.Update(16.0, CreateFrame(200.0, 1.0f));

            PoseHealthStatus status = _monitor.Update(16.0, CreateFrame(100.0, 1.0f));

            Assert.That(status, Is.EqualTo(PoseHealthStatus.CaptureTimeRegressed));
            Assert.That(_monitor.ShouldPause, Is.True);
        }

        [Test]
        public void Update_BackendExited_TakesPriority()
        {
            PoseHealthStatus status = _monitor.Update(
                16.0,
                CreateFrame(100.0, 1.0f),
                backendRunning: false);

            Assert.That(status, Is.EqualTo(PoseHealthStatus.BackendExited));
            Assert.That(_monitor.Message, Does.Contain("后端"));
        }

        [Test]
        public void Reset_ClearsHistoryAndReturnsToWaiting()
        {
            _monitor.Update(16.0, CreateFrame(100.0, 1.0f));
            _monitor.Update(500.0, null, invalidPacketCount: 3);

            _monitor.Reset();

            Assert.That(_monitor.Status, Is.EqualTo(PoseHealthStatus.WaitingForFirstFrame));
            Assert.That(_monitor.TimeWithoutNewFrameMs, Is.Zero);
            Assert.That(_monitor.Update(16.0, CreateFrame(50.0, 1.0f)),
                Is.EqualTo(PoseHealthStatus.Healthy));
        }

        [Test]
        public void Update_InvalidDeltaOrPacketCount_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => _monitor.Update(-1.0, null));
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                _monitor.Update(1.0, null, invalidPacketCount: -1));
        }

        private static PoseFrame CreateFrame(double captureTimeMs, float confidence)
        {
            PoseFrame frame = new PoseFrame(captureTimeMs);

            for (int i = 0; i < PoseFrame.JointCount; i++)
                frame.SetJoint((JointId)i, new Vector2(0.5f, 0.5f), confidence);

            return frame;
        }
    }
}
