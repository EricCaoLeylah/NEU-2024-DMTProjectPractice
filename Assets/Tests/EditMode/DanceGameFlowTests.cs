using System;
using System.Collections.Generic;
using Dance.Contracts;
using Dance.Gameplay;
using Dance.Input;
using Dance.Scoring;
using NUnit.Framework;
using UnityEngine;

namespace Dance.Tests
{
    public sealed class DanceGameFlowTests
    {
        private FakePoseSource _poseSource;
        private DanceGameFlow _flow;

        [SetUp]
        public void SetUp()
        {
            _poseSource = new FakePoseSource(
                new[] { CreatePose(0.0) },
                framesPerSecond: 2.0,
                loop: true);
            ReferencePoseTimeline timeline = new ReferencePoseTimeline(
                new[] { CreatePose(0.0) },
                new BoneCosinePoseComparer());
            _flow = new DanceGameFlow("song_01", _poseSource, timeline);
        }

        [Test]
        public void Countdown_WhenElapsed_MovesToWaitingForSong()
        {
            int completedCount = 0;
            _flow.CountdownCompleted += () => completedCount++;

            _flow.StartCountdown();
            _flow.AdvanceCountdown(1500.0);

            Assert.That(_flow.State, Is.EqualTo(GameState.Countdown));
            Assert.That(_flow.CountdownRemainingMs, Is.EqualTo(1500.0));

            _flow.AdvanceCountdown(1500.0);
            _flow.AdvanceCountdown(1500.0);

            Assert.That(_flow.State, Is.EqualTo(GameState.WaitingForSong));
            Assert.That(_flow.CountdownRemainingMs, Is.Zero);
            Assert.That(completedCount, Is.EqualTo(1));
        }

        [Test]
        public void BeginPlaying_BeforeCountdown_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => _flow.BeginPlaying());
        }

        [Test]
        public void TryBeginPlaying_WithoutPose_KeepsWaiting()
        {
            _flow.StartCountdown();
            _flow.AdvanceCountdown(3000.0);

            bool started = _flow.TryBeginPlaying();

            Assert.That(started, Is.False);
            Assert.That(_flow.State, Is.EqualTo(GameState.WaitingForSong));
            Assert.That(_flow.Score.JudgedCount, Is.Zero);
        }

        [Test]
        public void TryBeginPlaying_AfterFirstPose_StartsPlaying()
        {
            int startedCount = 0;
            _flow.SongStarted += () => startedCount++;
            _flow.StartCountdown();
            _flow.AdvanceCountdown(3000.0);
            _poseSource.Advance(500.0);

            bool started = _flow.TryBeginPlaying();

            Assert.That(started, Is.True);
            Assert.That(_flow.State, Is.EqualTo(GameState.Playing));
            Assert.That(startedCount, Is.EqualTo(1));
        }

        [Test]
        public void JudgeTo_FirstBeat_ReturnsPerfect()
        {
            StartPlaying();
            _poseSource.Advance(500.0);
            PoseJudgement judgement = null;
            _flow.Judged += result => judgement = result;

            int count = _flow.JudgeTo(0.0);

            Assert.That(count, Is.EqualTo(1));
            Assert.That(judgement.Grade, Is.EqualTo(DanceGrade.Perfect));
            Assert.That(judgement.SongTimeMs, Is.Zero);
            Assert.That(judgement.Combo, Is.EqualTo(1));
            Assert.That(judgement.TotalScore, Is.EqualTo(100));
            Assert.That(_flow.NextJudgementMs, Is.EqualTo(500.0));
        }

        [Test]
        public void JudgeTo_LargeTimeJump_CatchesUpWithoutReusingFrame()
        {
            StartPlaying();
            _poseSource.Advance(500.0);
            List<PoseJudgement> judgements = new List<PoseJudgement>();
            _flow.Judged += judgements.Add;

            int count = _flow.JudgeTo(1000.0);

            Assert.That(count, Is.EqualTo(3));
            Assert.That(judgements[0].Grade, Is.EqualTo(DanceGrade.Perfect));
            Assert.That(judgements[1].Grade, Is.EqualTo(DanceGrade.Miss));
            Assert.That(judgements[2].Grade, Is.EqualTo(DanceGrade.Miss));
            Assert.That(_flow.Score.TotalScore, Is.EqualTo(100));
            Assert.That(_flow.Score.JudgedCount, Is.EqualTo(3));
            Assert.That(_flow.NextJudgementMs, Is.EqualTo(1500.0));
        }

        [Test]
        public void JudgeTo_WithoutPose_RecordsMiss()
        {
            StartPlaying();
            DanceGrade grade = DanceGrade.Perfect;
            _flow.Judged += judgement => grade = judgement.Grade;

            int count = _flow.JudgeTo(0.0);

            Assert.That(count, Is.EqualTo(1));
            Assert.That(grade, Is.EqualTo(DanceGrade.Miss));
            Assert.That(_flow.Score.Combo, Is.Zero);
        }

        [Test]
        public void Complete_AndRestart_ResetsSession()
        {
            StartPlaying();
            _poseSource.Advance(500.0);
            _flow.JudgeTo(0.0);
            SongResult completedResult = null;
            _flow.Completed += result => completedResult = result;

            _flow.Complete();

            Assert.That(_flow.State, Is.EqualTo(GameState.Completed));
            Assert.That(completedResult, Is.SameAs(_flow.Result));
            Assert.That(_flow.Result.TotalScore, Is.EqualTo(100));
            Assert.That(_flow.Result.SongId, Is.EqualTo("song_01"));

            _flow.StartCountdown();

            Assert.That(_flow.State, Is.EqualTo(GameState.Countdown));
            Assert.That(_flow.Score.TotalScore, Is.Zero);
            Assert.That(_flow.Result, Is.Null);
        }

        [Test]
        public void JudgeTo_BackwardsSongTime_Throws()
        {
            StartPlaying();
            _flow.JudgeTo(500.0);

            Assert.Throws<ArgumentException>(() => _flow.JudgeTo(400.0));
        }

        [Test]
        public void AdvanceCountdown_NegativeDelta_Throws()
        {
            _flow.StartCountdown();

            Assert.Throws<ArgumentOutOfRangeException>(() => _flow.AdvanceCountdown(-1.0));
        }

        [Test]
        public void JudgeTo_BeforePlaying_ReturnsZero()
        {
            Assert.That(_flow.JudgeTo(1000.0), Is.Zero);
            Assert.That(_flow.Score.JudgedCount, Is.Zero);
        }

        [Test]
        public void Abort_FromPlaying_ReturnsReadyAndClearsScore()
        {
            StartPlaying();
            _poseSource.Advance(500.0);
            _flow.JudgeTo(0.0);

            _flow.Abort();

            Assert.That(_flow.State, Is.EqualTo(GameState.Ready));
            Assert.That(_flow.Score.TotalScore, Is.Zero);
            Assert.That(_flow.Result, Is.Null);
        }

        [Test]
        public void Pause_DuringCountdown_PreservesRemainingTime()
        {
            _flow.StartCountdown();
            _flow.AdvanceCountdown(1000.0);

            _flow.Pause();
            _flow.AdvanceCountdown(1000.0);

            Assert.That(_flow.State, Is.EqualTo(GameState.Paused));
            Assert.That(_flow.CountdownRemainingMs, Is.EqualTo(2000.0));
            Assert.That(_flow.Resume(), Is.EqualTo(GameState.Countdown));

            _flow.AdvanceCountdown(500.0);
            Assert.That(_flow.CountdownRemainingMs, Is.EqualTo(1500.0));
        }

        [Test]
        public void Pause_DuringPlaying_StopsJudgingAndResumesSameSession()
        {
            StartPlaying();
            _poseSource.Advance(500.0);

            _flow.Pause();
            int judgedWhilePaused = _flow.JudgeTo(5000.0);

            Assert.That(judgedWhilePaused, Is.Zero);
            Assert.That(_flow.Score.JudgedCount, Is.Zero);
            Assert.That(_flow.Resume(), Is.EqualTo(GameState.Playing));

            _flow.JudgeTo(0.0);
            Assert.That(_flow.Score.TotalScore, Is.EqualTo(100));
        }

        [Test]
        public void PauseOrResume_WhenStateDoesNotAllow_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => _flow.Pause());
            Assert.Throws<InvalidOperationException>(() => _flow.Resume());

            _flow.StartCountdown();
            _flow.Pause();
            Assert.Throws<InvalidOperationException>(() => _flow.StartCountdown());
        }

        [Test]
        public void Abort_FromPaused_ReturnsReady()
        {
            _flow.StartCountdown();
            _flow.Pause();

            _flow.Abort();

            Assert.That(_flow.State, Is.EqualTo(GameState.Ready));
            Assert.Throws<InvalidOperationException>(() => _flow.Resume());
        }

        private void StartPlaying()
        {
            _flow.StartCountdown();
            _flow.AdvanceCountdown(3000.0);
            _flow.BeginPlaying();
        }

        private static PoseFrame CreatePose(double captureTimeMs)
        {
            PoseFrame frame = new PoseFrame(captureTimeMs);
            frame.SetJoint(JointId.LeftShoulder, new Vector2(0.4f, 0.2f), 1.0f);
            frame.SetJoint(JointId.RightShoulder, new Vector2(0.6f, 0.2f), 1.0f);
            frame.SetJoint(JointId.LeftElbow, new Vector2(0.3f, 0.4f), 1.0f);
            frame.SetJoint(JointId.RightElbow, new Vector2(0.7f, 0.4f), 1.0f);
            frame.SetJoint(JointId.LeftWrist, new Vector2(0.2f, 0.6f), 1.0f);
            frame.SetJoint(JointId.RightWrist, new Vector2(0.8f, 0.6f), 1.0f);
            frame.SetJoint(JointId.LeftHip, new Vector2(0.45f, 0.5f), 1.0f);
            frame.SetJoint(JointId.RightHip, new Vector2(0.55f, 0.5f), 1.0f);
            frame.SetJoint(JointId.LeftKnee, new Vector2(0.45f, 0.7f), 1.0f);
            frame.SetJoint(JointId.RightKnee, new Vector2(0.55f, 0.7f), 1.0f);
            frame.SetJoint(JointId.LeftAnkle, new Vector2(0.45f, 0.9f), 1.0f);
            frame.SetJoint(JointId.RightAnkle, new Vector2(0.55f, 0.9f), 1.0f);
            return frame;
        }
    }
}
