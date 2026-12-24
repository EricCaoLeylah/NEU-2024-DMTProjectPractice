using System;
using UnityEngine;

namespace Dance.Contracts
{
    [Serializable]
    public sealed class PoseFrame
    {
        public const int JointCount = 12;

        public double CaptureTimeMs;
        public PoseJoint[] Joints;

        public PoseFrame()
            : this(0.0)
        {
        }

        public PoseFrame(double captureTimeMs)
        {
            CaptureTimeMs = captureTimeMs;
            Joints = new PoseJoint[JointCount];
        }

        public PoseJoint GetJoint(JointId jointId)
        {
            return Joints[(int)jointId];
        }

        public void SetJoint(JointId jointId, Vector2 position, float confidence)
        {
            Joints[(int)jointId] = new PoseJoint(position, confidence);
        }
    }
}
