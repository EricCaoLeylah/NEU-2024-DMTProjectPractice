using System;
using System.Collections.Generic;
using Dance.Gameplay;
using Dance.Gameplay.Development;
using Dance.Scoring;
using NUnit.Framework;
using UnityEngine;

namespace Dance.Tests
{
    public sealed class FakeDanceDemoTests
    {
        private GameObject _gameObject;
        private FakeDanceDemo _demo;
        private LocalLeaderboard _leaderboard;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("FakeDanceDemoTests");
            PoseDebugOverlay overlay = _gameObject.AddComponent<PoseDebugOverlay>();
            overlay.StartOnPlay = false;
            _demo = _gameObject.AddComponent<FakeDanceDemo>();
            _demo.PlayOnStart = false;
            _demo.SongId = "test_demo_" + Guid.NewGuid().ToString("N");
            _demo.CountdownMs = 1000.0;
            _demo.DurationMs = 2000.0;
            _demo.JudgementIntervalMs = 500.0;
            _demo.FramesPerSecond = 10.0;
            _leaderboard = new LocalLeaderboard(_demo.SongId);
        }

        [TearDown]
        public void TearDown()
        {
            _leaderboard.Clear();

            if (_gameObject != null)
            {
                UnityEngine.Object.DestroyImmediate(_gameObject);
            }
        }

        [Test]
        public void Tick_CountdownAndFirstFrame_StartsOnlyAfterPoseArrives()
        {
            _demo.StartDemo();

            Assert.That(_demo.State, Is.EqualTo(GameState.Countdown));
            Assert.That(_demo.PoseSource.Latest, Is.Null);

            _demo.Tick(999.0);
            Assert.That(_demo.State, Is.EqualTo(GameState.Countdown));
            Assert.That(_demo.CurrentFlow.CountdownRemainingMs, Is.EqualTo(1.0));

            _demo.Tick(1.0);
            Assert.That(_demo.State, Is.EqualTo(GameState.WaitingForSong));

            _demo.Tick(99.0);
            Assert.That(_demo.State, Is.EqualTo(GameState.WaitingForSong));

            _demo.Tick(1.0);
            Assert.That(_demo.State, Is.EqualTo(GameState.Playing));
            Assert.That(_demo.PoseSource.Latest.CaptureTimeMs, Is.Zero);
            Assert.That(_demo.LatestJudgement.Grade, Is.EqualTo(DanceGrade.Perfect));
            Assert.That(_demo.TotalScore, Is.EqualTo(100));
        }

        [Test]
        public void Tick_ToDuration_CompletesAndPersistsLeaderboard()
        {
            List<PoseJudgement> judgements = new List<PoseJudgement>();
            SongResult completedResult = null;
            _demo.Judged += judgements.Add;
            _demo.DemoCompleted += result => completedResult = result;
            _demo.StartDemo();
            _demo.Tick(1000.0);
            _demo.Tick(100.0);

            for (int i = 0; i < 4; i++)
            {
                _demo.Tick(500.0);
            }

            Assert.That(_demo.State, Is.EqualTo(GameState.Completed));
            Assert.That(_demo.SongTimeMs, Is.EqualTo(2000.0));
            Assert.That(judgements.Count, Is.EqualTo(5));
            Assert.That(judgements.TrueForAll(item => item.Grade == DanceGrade.Perfect), Is.True);
            Assert.That(completedResult, Is.SameAs(_demo.LastResult));
            Assert.That(_demo.LastResult.TotalScore, Is.EqualTo(500));
            Assert.That(_demo.LastResult.JudgedCount, Is.EqualTo(5));
            Assert.That(_demo.Leaderboard.Count, Is.EqualTo(1));
            Assert.That(_leaderboard.Load()[0].TotalScore, Is.EqualTo(500));

            _demo.Tick(1000.0);
            Assert.That(_demo.LastResult.TotalScore, Is.EqualTo(500));
            Assert.That(_demo.Leaderboard.Count, Is.EqualTo(1));
        }

        [Test]
        public void StartDemo_AfterCompletion_ResetsSessionAndAccumulatesHistory()
        {
            CompleteDemo();
            SongResult firstResult = _demo.LastResult;

            _demo.StartDemo();

            Assert.That(_demo.State, Is.EqualTo(GameState.Countdown));
            Assert.That(_demo.LastResult, Is.Null);
            Assert.That(_demo.LatestJudgement, Is.Null);
            Assert.That(_demo.SongTimeMs, Is.Zero);
            Assert.That(_demo.TotalScore, Is.Zero);
            Assert.That(_demo.Combo, Is.Zero);
            Assert.That(_demo.PoseSource.Latest, Is.Null);
            Assert.That(_demo.Leaderboard.Count, Is.EqualTo(1));
            Assert.That(
                _demo.Leaderboard[0].CompletedAtUtcTicks,
                Is.EqualTo(firstResult.CompletedAtUtcTicks));

            CompleteDemo();
            Assert.That(_demo.Leaderboard.Count, Is.EqualTo(2));
        }

        [Test]
        public void StartDemo_ConnectsOverlayToExternalFakeSource()
        {
            PoseDebugOverlay overlay = _gameObject.GetComponent<PoseDebugOverlay>();

            _demo.StartDemo();

            Assert.That(overlay.PoseSource, Is.SameAs(_demo.PoseSource));
            Assert.That(overlay.OwnsPoseSource, Is.False);
            Assert.That(overlay.UdpSource, Is.Null);
        }

        [Test]
        public void StartDemo_WhileActive_Throws()
        {
            _demo.StartDemo();

            Assert.Throws<InvalidOperationException>(() => _demo.StartDemo());
        }

        [Test]
        public void StopDemo_ClearsTransientState()
        {
            _demo.StartDemo();
            _demo.Tick(1100.0);

            _demo.StopDemo();

            Assert.That(_demo.State, Is.EqualTo(GameState.Ready));
            Assert.That(_demo.CurrentFlow, Is.Null);
            Assert.That(_demo.PoseSource, Is.Null);
            Assert.That(_demo.SongTimeMs, Is.Zero);
            Assert.That(_demo.TotalScore, Is.Zero);
            Assert.That(_demo.LastResult, Is.Null);
            Assert.That(_demo.Leaderboard, Is.Empty);
        }

        [Test]
        public void Tick_NegativeDelta_Throws()
        {
            _demo.StartDemo();

            Assert.Throws<ArgumentOutOfRangeException>(() => _demo.Tick(-1.0));
        }

        private void CompleteDemo()
        {
            if (_demo.State == GameState.Ready || _demo.State == GameState.Completed)
            {
                _demo.StartDemo();
            }

            _demo.Tick(1000.0);
            _demo.Tick(100.0);
            for (int i = 0; i < 4; i++)
            {
                _demo.Tick(500.0);
            }
        }
    }
}
