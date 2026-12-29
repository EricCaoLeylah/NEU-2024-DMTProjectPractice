using Dance.Contracts;
using Dance.Scoring;
using NUnit.Framework;
using UnityEngine;

namespace Dance.Tests
{
    public sealed class BoneCosinePoseComparerTests
    {
        private BoneCosinePoseComparer _comparer;

        [SetUp]
        public void SetUp()
        {
            _comparer = new BoneCosinePoseComparer();
        }

        [Test]
        public void Compare_IdenticalPoses_ReturnsOne()
        {
            PoseComparison result = _comparer.Compare(
                CreateStraightPose(),
                CreateStraightPose());

            Assert.That(result.Similarity, Is.EqualTo(1f).Within(0.00001f));
            Assert.That(result.ValidWeight, Is.EqualTo(1f).Within(0.00001f));
            Assert.That(result.HasEnoughCoverage, Is.True);
        }

        [Test]
        public void Compare_OppositePoses_ReturnsZero()
        {
            PoseComparison result = _comparer.Compare(
                CreateStraightPose(true),
                CreateStraightPose());

            Assert.That(result.Similarity, Is.Zero);
            Assert.That(result.ValidWeight, Is.EqualTo(1f).Within(0.00001f));
            Assert.That(result.HasEnoughCoverage, Is.True);
        }

        [Test]
        public void Compare_PerpendicularForearm_SubtractsOnlyItsWeight()
        {
            PoseFrame player = CreateStraightPose();
            player.SetJoint(
                JointId.LeftWrist,
                new Vector2(0.3f, 0.4f),
                1.0f);

            PoseComparison result = _comparer.Compare(
                player,
                CreateStraightPose());

            Assert.That(result.Similarity, Is.EqualTo(0.9375f).Within(0.00001f));
        }

        [Test]
        public void Compare_MissingLowerBody_UsesRemainingUpperBody()
        {
            PoseFrame player = CreateStraightPose();
            SetConfidence(player, 0.1f,
                JointId.LeftHip,
                JointId.RightHip,
                JointId.LeftKnee,
                JointId.RightKnee,
                JointId.LeftAnkle,
                JointId.RightAnkle);

            PoseComparison result = _comparer.Compare(
                player,
                CreateStraightPose());

            Assert.That(result.Similarity, Is.EqualTo(1f).Within(0.00001f));
            Assert.That(result.ValidWeight, Is.EqualTo(0.65f).Within(0.00001f));
            Assert.That(result.HasEnoughCoverage, Is.True);
        }

        [Test]
        public void Compare_OnlyOneArmVisible_ReturnsInsufficientCoverage()
        {
            PoseFrame player = CreateStraightPose();
            SetConfidence(player, 0.1f,
                JointId.RightShoulder,
                JointId.RightElbow,
                JointId.RightWrist,
                JointId.LeftHip,
                JointId.RightHip,
                JointId.LeftKnee,
                JointId.RightKnee,
                JointId.LeftAnkle,
                JointId.RightAnkle);

            PoseComparison result = _comparer.Compare(
                player,
                CreateStraightPose());

            Assert.That(result.Similarity, Is.Zero);
            Assert.That(result.ValidWeight, Is.EqualTo(0.325f).Within(0.00001f));
            Assert.That(result.HasEnoughCoverage, Is.False);
        }

        [Test]
        public void Compare_SamePhysicalPoseAcrossAspects_ReturnsOne()
        {
            const float playerAspect = 1280.0f / 720.0f;
            const float referenceAspect = 1080.0f / 1440.0f;
            PoseFrame player = CreateStraightPose();
            PoseFrame reference = CreateStraightPose();

            for (int i = 0; i < PoseFrame.JointCount; i++)
            {
                PoseJoint joint = player.Joints[i];
                player.SetJoint(
                    (JointId)i,
                    new Vector2(
                        joint.Position.x * referenceAspect / playerAspect,
                        joint.Position.y),
                    joint.Confidence);
            }

            BoneCosinePoseComparer aspectComparer = new BoneCosinePoseComparer(
                playerAspect: playerAspect,
                referenceAspect: referenceAspect);
            PoseComparison result = aspectComparer.Compare(player, reference);

            Assert.That(result.Similarity, Is.EqualTo(1.0f).Within(0.00001f));
            Assert.That(result.HasEnoughCoverage, Is.True);
        }

        [Test]
        public void Constructor_InvalidAspect_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                new BoneCosinePoseComparer(playerAspect: 0.0f));
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                new BoneCosinePoseComparer(referenceAspect: float.NaN));
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                new BoneCosinePoseComparer(playerAspect: float.PositiveInfinity));
        }

        private static PoseFrame CreateStraightPose(bool reverseLimbs = false)
        {
            PoseFrame frame = new PoseFrame();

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

        private static void SetConfidence(
            PoseFrame frame,
            float confidence,
            params JointId[] jointIds)
        {
            foreach (JointId jointId in jointIds)
            {
                PoseJoint joint = frame.GetJoint(jointId);
                frame.SetJoint(jointId, joint.Position, confidence);
            }
        }
    }
}
