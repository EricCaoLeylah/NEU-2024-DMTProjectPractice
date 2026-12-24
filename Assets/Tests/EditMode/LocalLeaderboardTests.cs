using System;
using System.Collections.Generic;
using Dance.Gameplay;
using Dance.Scoring;
using NUnit.Framework;

namespace Dance.Tests
{
    public sealed class LocalLeaderboardTests
    {
        private string _songId;
        private LocalLeaderboard _leaderboard;
        private LocalLeaderboard _otherLeaderboard;

        [SetUp]
        public void SetUp()
        {
            _songId = "test_" + Guid.NewGuid().ToString("N");
            _leaderboard = new LocalLeaderboard(_songId);
        }

        [TearDown]
        public void TearDown()
        {
            _leaderboard.Clear();
            _otherLeaderboard?.Clear();
        }

        [Test]
        public void Load_BeforeAnySubmit_IsEmpty()
        {
            Assert.That(_leaderboard.Load(), Is.Empty);
        }

        [Test]
        public void Submit_ThenLoad_PersistsResultFields()
        {
            SongResult result = CreateResult(220, 100);
            result.MaxCombo = 3;
            result.Accuracy = 0.55f;
            result.Rank = "C";

            _leaderboard.Submit(result);
            IReadOnlyList<SongResult> loaded = _leaderboard.Load();

            Assert.That(loaded.Count, Is.EqualTo(1));
            Assert.That(loaded[0].SongId, Is.EqualTo(_songId));
            Assert.That(loaded[0].TotalScore, Is.EqualTo(220));
            Assert.That(loaded[0].MaxCombo, Is.EqualTo(3));
            Assert.That(loaded[0].Accuracy, Is.EqualTo(0.55f).Within(0.00001f));
            Assert.That(loaded[0].Rank, Is.EqualTo("C"));
            Assert.That(loaded[0].CompletedAtUtcTicks, Is.EqualTo(100));
        }

        [Test]
        public void Submit_SortsByDescendingScore()
        {
            _leaderboard.Submit(CreateResult(100, 1));
            _leaderboard.Submit(CreateResult(400, 2));
            _leaderboard.Submit(CreateResult(200, 3));

            IReadOnlyList<SongResult> results = _leaderboard.Load();

            Assert.That(results[0].TotalScore, Is.EqualTo(400));
            Assert.That(results[1].TotalScore, Is.EqualTo(200));
            Assert.That(results[2].TotalScore, Is.EqualTo(100));
        }

        [Test]
        public void Submit_EqualScores_PrefersEarlierResult()
        {
            _leaderboard.Submit(CreateResult(300, 20));
            _leaderboard.Submit(CreateResult(300, 10));

            IReadOnlyList<SongResult> results = _leaderboard.Load();

            Assert.That(results[0].CompletedAtUtcTicks, Is.EqualTo(10));
            Assert.That(results[1].CompletedAtUtcTicks, Is.EqualTo(20));
        }

        [Test]
        public void Submit_AboveCapacity_KeepsHighestScores()
        {
            LocalLeaderboard leaderboard = new LocalLeaderboard(_songId, 3);
            leaderboard.Submit(CreateResult(100, 1));
            leaderboard.Submit(CreateResult(400, 2));
            leaderboard.Submit(CreateResult(200, 3));
            leaderboard.Submit(CreateResult(300, 4));

            IReadOnlyList<SongResult> results = leaderboard.Load();

            Assert.That(results.Count, Is.EqualTo(3));
            Assert.That(results[0].TotalScore, Is.EqualTo(400));
            Assert.That(results[1].TotalScore, Is.EqualTo(300));
            Assert.That(results[2].TotalScore, Is.EqualTo(200));
        }

        [Test]
        public void Submit_ResultFromDifferentSong_Throws()
        {
            SongResult result = CreateResult(100, 1);
            result.SongId = "another_song";

            Assert.Throws<ArgumentException>(() => _leaderboard.Submit(result));
            Assert.That(_leaderboard.Load(), Is.Empty);
        }

        [Test]
        public void DifferentSongs_HaveSeparateLeaderboards()
        {
            _otherLeaderboard = new LocalLeaderboard(_songId + "_other");
            _leaderboard.Submit(CreateResult(100, 1));

            SongResult otherResult = CreateResult(200, 2);
            otherResult.SongId += "_other";
            _otherLeaderboard.Submit(otherResult);

            Assert.That(_leaderboard.Load().Count, Is.EqualTo(1));
            Assert.That(_leaderboard.Load()[0].TotalScore, Is.EqualTo(100));
            Assert.That(_otherLeaderboard.Load().Count, Is.EqualTo(1));
            Assert.That(_otherLeaderboard.Load()[0].TotalScore, Is.EqualTo(200));
        }

        private SongResult CreateResult(int totalScore, long completedAtTicks)
        {
            return new SongResult
            {
                SongId = _songId,
                TotalScore = totalScore,
                CompletedAtUtcTicks = completedAtTicks
            };
        }
    }
}
