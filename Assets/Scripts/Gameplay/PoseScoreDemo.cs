using Dance.Contracts;
using Dance.Input;
using Dance.Scoring;
using UnityEngine;

namespace Dance.Gameplay
{
    public sealed class PoseScoreDemo : MonoBehaviour
    {
        private IPoseComparer _comparer;
        private IPoseSource _poseSource;
        private FakePoseSource _fakePoseSource;
        private PoseFrame _reference;
        private long _lastScoredFrameCount;

        private void Start()
        {
            _comparer = new BoneCosinePoseComparer();
            _reference = CreateStandingPose(0.0);

            PoseFrame changedFrame = CreateStandingPose(500.0);
            changedFrame.SetJoint(
                JointId.LeftWrist,
                new Vector2(0.4f, 0.4f),
                1.0f);

            PoseFrame missingFrame = CreateStandingPose(1000.0);

            for (int i = 0; i < PoseFrame.JointCount; i++)
            {
                PoseJoint joint = missingFrame.Joints[i];
                missingFrame.Joints[i] = new PoseJoint(joint.Position, 0.1f);
            }

            _fakePoseSource = new FakePoseSource(
                new[] { CreateStandingPose(0.0), changedFrame, missingFrame },
                framesPerSecond: 2.0,
                loop: true);
            _poseSource = _fakePoseSource;
        }

        private void Update()
        {
            if (_fakePoseSource == null)
            {
                return;
            }

            _fakePoseSource.Advance(Time.deltaTime * 1000.0);

            if (_fakePoseSource.EmittedFrameCount == _lastScoredFrameCount)
            {
                return;
            }

            _lastScoredFrameCount = _fakePoseSource.EmittedFrameCount;
            PoseFrame current = _poseSource.Latest;

            if (current == null)
            {
                return;
            }

            PoseComparison comparison = _comparer.Compare(current, _reference);
            Debug.Log(
                $"[连续假数据] time={current.CaptureTimeMs}ms, " +
                $"similarity={comparison.Similarity:0.000}, " +
                $"validWeight={comparison.ValidWeight:0.000}, " +
                $"coverage={comparison.HasEnoughCoverage}");
        }

        private static PoseFrame CreateStandingPose(double captureTimeMs)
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
