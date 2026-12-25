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
        private ReferencePoseTimeline _timeline;
        private ScoreSession _scoreSession;
        private long _lastScoredFrameCount;
        private double _songTimeMs;

        private void Start()
        {
            _comparer = new BoneCosinePoseComparer();
            _scoreSession = new ScoreSession();
            _timeline = new ReferencePoseTimeline(
                new[]
                {
                    CreateStandingPose(0.0),
                    CreateStandingPose(500.0),
                    CreateStandingPose(1000.0)
                },
                _comparer);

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

            double deltaMs = Time.deltaTime * 1000.0;
            _songTimeMs += deltaMs;
            _fakePoseSource.Advance(deltaMs);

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

            PoseMatch match = _timeline.FindBestMatch(current, _songTimeMs);
            DanceGrade grade = _scoreSession.Record(
                match.HasMatch ? match.Comparison : PoseComparison.Invalid);
            Debug.Log(
                $"[逐拍假数据] songTime={_songTimeMs:0}ms, captureTime={current.CaptureTimeMs:0}ms, " +
                $"reference={(match.HasMatch ? match.ReferenceTimeMs.ToString("0") : "none")}, " +
                $"similarity={match.Comparison.Similarity:0.000}, " +
                $"grade={grade}, combo={_scoreSession.Combo}, " +
                $"score={_scoreSession.TotalScore}");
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
