using System;
using Dance.Contracts;
using Dance.Gameplay;
using Dance.Input;
using NUnit.Framework;
using UnityEngine;

namespace Dance.Tests
{
    public sealed class DanceGameControllerTests
    {
        private GameObject _gameObject;
        private DanceGameController _controller;
        private FakePoseSource _poseSource;
        private PoseFrame[] _referenceFrames;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("DanceGameControllerTests");
            _gameObject.AddComponent<SongVideoPlayer>();
            _controller = _gameObject.AddComponent<DanceGameController>();
            _referenceFrames = new[] { new PoseFrame(0.0) };
            _poseSource = new FakePoseSource(_referenceFrames);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_gameObject);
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
