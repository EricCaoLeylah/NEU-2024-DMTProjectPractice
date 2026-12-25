using System;
using Dance.Contracts;
using Dance.Scoring;
using NUnit.Framework;
using UnityEngine;

namespace Dance.Tests
{
    public sealed class ReferencePoseTimelineTests
    {
        private BoneCosinePoseComparer _comparer;

        [SetUp]
        public void SetUp()
        {
            _comparer = new BoneCosinePoseComparer();
        }

        [Test]
        public void FindBestMatch_AtReferenceTime_ReturnsIdenticalPose()
        {
            ReferencePoseTimeline timeline = new ReferencePoseTimeline(
                new[] { CreatePose(500.0) },
                _comparer);

            PoseMatch result = timeline.FindBestMatch(CreatePose(), 500.0);

            Assert.That(result.HasMatch, Is.True);
            Assert.That(result.ReferenceTimeMs, Is.EqualTo(500.0));
            Assert.That(result.Comparison.Similarity, Is.EqualTo(1f).Within(0.00001f));
        }

        [Test]
        public void FindBestMatch_CaptureTimeDiffersFromSongTime_UsesSongTime()
        {
            ReferencePoseTimeline timeline = new ReferencePoseTimeline(
                new[] { CreatePose(500.0) },
                _comparer);
            PoseFrame player = CreatePose(90000.0);

            PoseMatch result = timeline.FindBestMatch(player, 500.0);

            Assert.That(result.HasMatch, Is.True);
            Assert.That(result.ReferenceTimeMs, Is.EqualTo(500.0));
            Assert.That(player.CaptureTimeMs, Is.EqualTo(90000.0));
        }

        [Test]
        public void FindBestMatch_NearestPoseIsWrong_ReturnsBestWithinWindow()
        {
            ReferencePoseTimeline timeline = new ReferencePoseTimeline(
                new[]
                {
                    CreatePose(0.0),
                    CreatePose(200.0, true)
                },
                _comparer);

            PoseMatch result = timeline.FindBestMatch(CreatePose(), 180.0);

            Assert.That(result.HasMatch, Is.True);
            Assert.That(result.ReferenceTimeMs, Is.Zero);
            Assert.That(result.Comparison.Similarity, Is.EqualTo(1f).Within(0.00001f));
        }

        [Test]
        public void FindBestMatch_OutsideTimeWindow_ReturnsNoMatch()
        {
            ReferencePoseTimeline timeline = new ReferencePoseTimeline(
                new[] { CreatePose(0.0) },
                _comparer);

            PoseMatch result = timeline.FindBestMatch(CreatePose(), 251.0);

            Assert.That(result.HasMatch, Is.False);
            Assert.That(result.Comparison.HasEnoughCoverage, Is.False);
        }

        [Test]
        public void FindBestMatch_AtTimeWindowBoundary_ReturnsMatch()
        {
            ReferencePoseTimeline timeline = new ReferencePoseTimeline(
                new[] { CreatePose(0.0) },
                _comparer);

            PoseMatch result = timeline.FindBestMatch(CreatePose(), 250.0);

            Assert.That(result.HasMatch, Is.True);
            Assert.That(result.ReferenceTimeMs, Is.Zero);
        }

        [Test]
        public void FindBestMatch_EqualSimilarity_PrefersNearestReference()
        {
            ReferencePoseTimeline timeline = new ReferencePoseTimeline(
                new[] { CreatePose(0.0), CreatePose(200.0) },
                _comparer);

            PoseMatch result = timeline.FindBestMatch(CreatePose(), 140.0);

            Assert.That(result.HasMatch, Is.True);
            Assert.That(result.ReferenceTimeMs, Is.EqualTo(200.0));
        }

        [Test]
        public void FindBestMatch_InsufficientCoverage_ReturnsNoMatch()
        {
            ReferencePoseTimeline timeline = new ReferencePoseTimeline(
                new[] { CreatePose(0.0) },
                _comparer);
            PoseFrame player = CreatePose();

            for (int i = 0; i < PoseFrame.JointCount; i++)
            {
                PoseJoint joint = player.Joints[i];
                player.Joints[i] = new PoseJoint(joint.Position, 0.1f);
            }

            PoseMatch result = timeline.FindBestMatch(player, 0.0);

            Assert.That(result.HasMatch, Is.False);
        }

        [Test]
        public void Constructor_UnsortedReferenceFrames_Throws()
        {
            Assert.Throws<ArgumentException>(() => new ReferencePoseTimeline(
                new[] { CreatePose(500.0), CreatePose(0.0) },
                _comparer));
        }

        private static PoseFrame CreatePose(
            double captureTimeMs = 0.0,
            bool reverseLimbs = false)
        {
            PoseFrame frame = new PoseFrame(captureTimeMs);

            frame.SetJoint(JointId.LeftShoulder, new Vector2(0.4f, 0.2f), 1.0f);
            frame.SetJoint(JointId.RightShoulder, new Vector2(0.6f, 0.2f), 1.0f);
            frame.SetJoint(
                JointId.LeftElbow,
                new Vector2(reverseLimbs ? 0.5f : 0.3f, 0.2f),
                1.0f);
            frame.SetJoint(
                JointId.RightElbow,
                new Vector2(reverseLimbs ? 0.5f : 0.7f, 0.2f),
                1.0f);
            frame.SetJoint(
                JointId.LeftWrist,
                new Vector2(reverseLimbs ? 0.6f : 0.2f, 0.2f),
                1.0f);
            frame.SetJoint(
                JointId.RightWrist,
                new Vector2(reverseLimbs ? 0.4f : 0.8f, 0.2f),
                1.0f);
            frame.SetJoint(JointId.LeftHip, new Vector2(0.45f, 0.5f), 1.0f);
            frame.SetJoint(JointId.RightHip, new Vector2(0.55f, 0.5f), 1.0f);
            frame.SetJoint(
                JointId.LeftKnee,
                new Vector2(0.45f, reverseLimbs ? 0.3f : 0.7f),
                1.0f);
            frame.SetJoint(
                JointId.RightKnee,
                new Vector2(0.55f, reverseLimbs ? 0.3f : 0.7f),
                1.0f);
            frame.SetJoint(
                JointId.LeftAnkle,
                new Vector2(0.45f, reverseLimbs ? 0.1f : 0.9f),
                1.0f);
            frame.SetJoint(
                JointId.RightAnkle,
                new Vector2(0.55f, reverseLimbs ? 0.1f : 0.9f),
                1.0f);

            return frame;
        }
    }
}
