using System;
using Dance.Scoring;
using NUnit.Framework;

namespace Dance.Tests
{
    public sealed class SongResultTests
    {
        [TestCase(0.9f, "S")]
        [TestCase(0.8f, "A")]
        [TestCase(0.6f, "B")]
        [TestCase(0.599f, "C")]
        public void ScoreRank_AccuracyThresholds_ReturnExpectedRank(
            float accuracy,
            string expected)
        {
            Assert.That(ScoreRank.FromAccuracy(accuracy), Is.EqualTo(expected));
        }

        [Test]
        public void CreateResult_MixedGrades_CalculatesSummary()
        {
            ScoreSession session = new ScoreSession();
            session.Record(new PoseComparison(0.9f, 1f, true));
            session.Record(new PoseComparison(0.75f, 1f, true));
            session.Record(new PoseComparison(0.6f, 1f, true));
            session.Record(new PoseComparison(0.2f, 1f, true));
            DateTime completedAt = new DateTime(2026, 12, 24, 13, 30, 0, DateTimeKind.Utc);

            SongResult result = session.CreateResult("song_01", completedAt);

            Assert.That(result.SongId, Is.EqualTo("song_01"));
            Assert.That(result.TotalScore, Is.EqualTo(220));
            Assert.That(result.MaxCombo, Is.EqualTo(3));
            Assert.That(result.JudgedCount, Is.EqualTo(4));
            Assert.That(result.PerfectCount, Is.EqualTo(1));
            Assert.That(result.GoodCount, Is.EqualTo(1));
            Assert.That(result.OkCount, Is.EqualTo(1));
            Assert.That(result.MissCount, Is.EqualTo(1));
            Assert.That(result.Accuracy, Is.EqualTo(0.55f).Within(0.00001f));
            Assert.That(result.Rank, Is.EqualTo("C"));
            Assert.That(result.CompletedAtUtcTicks, Is.EqualTo(completedAt.Ticks));
        }

        [Test]
        public void CreateResult_NoJudgedFrames_ReturnsZeroAccuracy()
        {
            ScoreSession session = new ScoreSession();

            SongResult result = session.CreateResult("song_01");

            Assert.That(result.Accuracy, Is.Zero);
            Assert.That(result.Rank, Is.EqualTo("C"));
            Assert.That(result.TotalScore, Is.Zero);
        }
    }
}
