using System;
using UnityEngine;

namespace Dance.Contracts
{
    [Serializable]
    public struct PoseJoint
    {
        public Vector2 Position;
        public float Confidence;

        public PoseJoint(Vector2 position, float confidence)
        {
            Position = position;
            Confidence = confidence;
        }
    }
}
