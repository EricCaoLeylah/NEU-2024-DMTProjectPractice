using System;
using Dance.Contracts;
using UnityEngine;

namespace Dance.Scoring
{
    public sealed class BoneCosinePoseComparer : IPoseComparer
    {
        // TODO: B13 用左右不对称动作验证参考谱面与顶置摄像头的镜像和坐标方向一致。
        // TODO: B14 实机校准上下肢权重、置信度和有效肢体覆盖率，并迁移到 DanceTuning。
        private static readonly Bone[] Bones =
        {
            new Bone(JointId.LeftShoulder, JointId.LeftElbow, 0.20f),
            new Bone(JointId.RightShoulder, JointId.RightElbow, 0.20f),
            new Bone(JointId.LeftElbow, JointId.LeftWrist, 0.125f),
            new Bone(JointId.RightElbow, JointId.RightWrist, 0.125f),
            new Bone(JointId.LeftHip, JointId.LeftKnee, 0.10f),
            new Bone(JointId.RightHip, JointId.RightKnee, 0.10f),
            new Bone(JointId.LeftKnee, JointId.LeftAnkle, 0.075f),
            new Bone(JointId.RightKnee, JointId.RightAnkle, 0.075f)
        };

        private readonly float _confidenceThreshold;
        private readonly float _minimumCoverage;
        private readonly float _playerAspect;
        private readonly float _referenceAspect;

        public BoneCosinePoseComparer(
            float confidenceThreshold = 0.5f,
            float minimumCoverage = 0.6f,
            float playerAspect = 1.0f,
            float referenceAspect = 1.0f)
        {
            if (!IsPositiveFinite(playerAspect))
                throw new ArgumentOutOfRangeException(nameof(playerAspect));
            if (!IsPositiveFinite(referenceAspect))
                throw new ArgumentOutOfRangeException(nameof(referenceAspect));

            _confidenceThreshold = Mathf.Clamp01(confidenceThreshold);
            _minimumCoverage = Mathf.Clamp01(minimumCoverage);
            _playerAspect = playerAspect;
            _referenceAspect = referenceAspect;
        }

        public PoseComparison Compare(PoseFrame player, PoseFrame reference)
        {
            if (!HasValidJoints(player) || !HasValidJoints(reference))
            {
                return PoseComparison.Invalid;
            }

            float weightedSimilarity = 0f;
            float validWeight = 0f;

            foreach (Bone bone in Bones)
            {
                PoseJoint playerStart = player.GetJoint(bone.Start);
                PoseJoint playerEnd = player.GetJoint(bone.End);
                PoseJoint referenceStart = reference.GetJoint(bone.Start);
                PoseJoint referenceEnd = reference.GetJoint(bone.End);

                if (!HasConfidence(
                        playerStart,
                        playerEnd,
                        referenceStart,
                        referenceEnd))
                {
                    continue;
                }

                Vector2 playerDirection = playerEnd.Position - playerStart.Position;
                Vector2 referenceDirection = referenceEnd.Position - referenceStart.Position;
                playerDirection.x *= _playerAspect;
                referenceDirection.x *= _referenceAspect;

                if (playerDirection.sqrMagnitude < 0.000001f ||
                    referenceDirection.sqrMagnitude < 0.000001f)
                {
                    continue;
                }

                float dot = Vector2.Dot(
                    playerDirection.normalized,
                    referenceDirection.normalized);
                float similarity = Mathf.Clamp01((dot + 1f) * 0.5f);

                weightedSimilarity += similarity * bone.Weight;
                validWeight += bone.Weight;
            }

            bool hasEnoughCoverage = validWeight >= _minimumCoverage;
            float result = hasEnoughCoverage && validWeight > 0f
                ? weightedSimilarity / validWeight
                : 0f;

            return new PoseComparison(result, validWeight, hasEnoughCoverage);
        }

        private bool HasConfidence(
            PoseJoint first,
            PoseJoint second,
            PoseJoint third,
            PoseJoint fourth)
        {
            return first.Confidence >= _confidenceThreshold &&
                   second.Confidence >= _confidenceThreshold &&
                   third.Confidence >= _confidenceThreshold &&
                   fourth.Confidence >= _confidenceThreshold;
        }

        private static bool HasValidJoints(PoseFrame frame)
        {
            return frame?.Joints != null && frame.Joints.Length == PoseFrame.JointCount;
        }

        private static bool IsPositiveFinite(float value)
        {
            return value > 0.0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private readonly struct Bone
        {
            public JointId Start { get; }
            public JointId End { get; }
            public float Weight { get; }

            public Bone(JointId start, JointId end, float weight)
            {
                Start = start;
                End = end;
                Weight = weight;
            }
        }
    }
}
