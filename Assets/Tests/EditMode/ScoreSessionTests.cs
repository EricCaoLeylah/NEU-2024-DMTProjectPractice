using Dance.Scoring;
using NUnit.Framework;

namespace Dance.Tests
{
    public sealed class ScoreSessionTests
    {
        [TestCase(0.85f, DanceGrade.Perfect)]
        [TestCase(0.70f, DanceGrade.Good)]
        [TestCase(0.55f, DanceGrade.Ok)]
        [TestCase(0.549f, DanceGrade.Miss)]
        public void GetGrade_SimilarityThresholds_ReturnExpectedGrade(
            float similarity,
            DanceGrade expected)
        {
            PoseComparison comparison = new PoseComparison(similarity, 1f, true);

            DanceGrade result = ScoreSession.GetGrade(comparison);

            Assert.That(result, Is.EqualTo(expected));
        }

        [Test]
        public void GetGrade_InsufficientCoverage_ReturnsMiss()
        {
            PoseComparison comparison = new PoseComparison(1f, 0.2f, false);

            DanceGrade result = ScoreSession.GetGrade(comparison);

            Assert.That(result, Is.EqualTo(DanceGrade.Miss));
        }

        [Test]
        public void Record_ValidGrades_AccumulatesScoreComboAndCounts()
        {
            ScoreSession session = new ScoreSession();

            session.Record(new PoseComparison(0.9f, 1f, true));
            session.Record(new PoseComparison(0.75f, 1f, true));
            session.Record(new PoseComparison(0.6f, 1f, true));

            Assert.That(session.TotalScore, Is.EqualTo(220));
            Assert.That(session.Combo, Is.EqualTo(3));
            Assert.That(session.MaxCombo, Is.EqualTo(3));
            Assert.That(session.JudgedCount, Is.EqualTo(3));
            Assert.That(session.GetCount(DanceGrade.Perfect), Is.EqualTo(1));
            Assert.That(session.GetCount(DanceGrade.Good), Is.EqualTo(1));
            Assert.That(session.GetCount(DanceGrade.Ok), Is.EqualTo(1));
            Assert.That(session.GetCount(DanceGrade.Miss), Is.Zero);
        }

        [Test]
        public void Record_Miss_ResetsComboButKeepsMaxCombo()
        {
            ScoreSession session = new ScoreSession();
            session.Record(new PoseComparison(0.9f, 1f, true));
            session.Record(new PoseComparison(0.75f, 1f, true));

            DanceGrade result = session.Record(new PoseComparison(0.2f, 1f, true));

            Assert.That(result, Is.EqualTo(DanceGrade.Miss));
            Assert.That(session.TotalScore, Is.EqualTo(170));
            Assert.That(session.Combo, Is.Zero);
            Assert.That(session.MaxCombo, Is.EqualTo(2));
            Assert.That(session.JudgedCount, Is.EqualTo(3));
            Assert.That(session.GetCount(DanceGrade.Miss), Is.EqualTo(1));
        }
    }
}
