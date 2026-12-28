using System;
using Dance.Contracts;
using Dance.Input;
using UnityEngine;

namespace Dance.Gameplay
{
    public sealed class PoseDebugOverlay : MonoBehaviour
    {
        private static readonly JointId[] BoneStarts =
        {
            JointId.LeftShoulder,
            JointId.LeftShoulder,
            JointId.LeftElbow,
            JointId.RightShoulder,
            JointId.RightElbow,
            JointId.RightShoulder,
            JointId.LeftHip,
            JointId.LeftHip,
            JointId.LeftKnee,
            JointId.RightHip,
            JointId.RightKnee
        };

        private static readonly JointId[] BoneEnds =
        {
            JointId.RightShoulder,
            JointId.LeftElbow,
            JointId.LeftWrist,
            JointId.RightElbow,
            JointId.RightWrist,
            JointId.RightHip,
            JointId.RightHip,
            JointId.LeftKnee,
            JointId.LeftAnkle,
            JointId.RightKnee,
            JointId.RightAnkle
        };

        [SerializeField] private bool _startOnPlay = true;
        [SerializeField] private int _port = 5055;
        [SerializeField] private bool _mirrorX = true;
        [SerializeField, Range(0f, 1f)] private float _confidenceThreshold = 0.5f;
        [SerializeField] private Rect _previewRect = new Rect(0.68f, 0.02f, 0.30f, 0.42f);

        private IPoseSource _poseSource;
        private UdpPoseSource _udpSource;
        private bool _ownsPoseSource;

        public bool StartOnPlay
        {
            get => _startOnPlay;
            set => _startOnPlay = value;
        }

        public int Port
        {
            get => _port;
            set => _port = value;
        }

        public bool MirrorX
        {
            get => _mirrorX;
            set => _mirrorX = value;
        }

        public float ConfidenceThreshold
        {
            get => _confidenceThreshold;
            set => _confidenceThreshold = Mathf.Clamp01(value);
        }

        public Rect PreviewRect
        {
            get => _previewRect;
            set => _previewRect = value;
        }

        public IPoseSource PoseSource => _poseSource;
        public UdpPoseSource UdpSource => _udpSource;
        public bool OwnsPoseSource => _ownsPoseSource;
        public string StatusText => BuildStatusText(_poseSource?.Latest);

        private void Start()
        {
            VisionBackendLauncher backendLauncher = GetComponent<VisionBackendLauncher>();

            if (backendLauncher != null)
            {
                _port = backendLauncher.Port;
            }

            if (_startOnPlay)
            {
                StartDefaultSource();
            }
        }

        public void StartDefaultSource()
        {
            if (_poseSource != null)
            {
                return;
            }

            UdpPoseSource udpSource = new UdpPoseSource(_port);

            try
            {
                udpSource.Start();
                _udpSource = udpSource;
                _poseSource = new SmoothedPoseSource(udpSource, ownsSource: true);
                _ownsPoseSource = true;
            }
            catch
            {
                udpSource.Dispose();
                throw;
            }
        }

        public void SetPoseSource(IPoseSource poseSource)
        {
            if (poseSource == null)
            {
                throw new ArgumentNullException(nameof(poseSource));
            }

            if (ReferenceEquals(_poseSource, poseSource))
            {
                return;
            }

            StopPoseSource();
            _poseSource = poseSource;
            _udpSource = poseSource as UdpPoseSource ??
                (poseSource as SmoothedPoseSource)?.InnerSource as UdpPoseSource;

            if (_udpSource != null && _udpSource.IsRunning)
            {
                _port = _udpSource.BoundPort;
            }
        }

        public void StopPoseSource()
        {
            if (_ownsPoseSource && _poseSource is IDisposable disposable)
            {
                disposable.Dispose();
            }

            _poseSource = null;
            _udpSource = null;
            _ownsPoseSource = false;
        }

        public static Rect CalculateScreenRect(
            Rect normalizedRect,
            float screenWidth,
            float screenHeight)
        {
            return new Rect(
                Mathf.Clamp01(normalizedRect.x) * screenWidth,
                Mathf.Clamp01(normalizedRect.y) * screenHeight,
                Mathf.Clamp01(normalizedRect.width) * screenWidth,
                Mathf.Clamp01(normalizedRect.height) * screenHeight);
        }

        // TODO: B13 用实机左右手动作确认 MirrorX、Y 轴方向和评分坐标约定一致。
        public static Vector2 ProjectJoint(
            Vector2 normalizedPosition,
            Rect targetRect,
            bool mirrorX)
        {
            float x = mirrorX ? 1.0f - normalizedPosition.x : normalizedPosition.x;
            return new Vector2(
                targetRect.x + x * targetRect.width,
                targetRect.y + normalizedPosition.y * targetRect.height);
        }

        public static int CountReliableJoints(PoseFrame frame, float confidenceThreshold)
        {
            if (frame == null)
            {
                return 0;
            }

            int count = 0;

            foreach (PoseJoint joint in frame.Joints)
            {
                if (IsReliable(joint, confidenceThreshold))
                {
                    count++;
                }
            }

            return count;
        }

        private static bool IsReliable(PoseJoint joint, float confidenceThreshold)
        {
            return HasDrawablePosition(joint.Position) && joint.Confidence >= confidenceThreshold;
        }

        private static bool HasDrawablePosition(Vector2 position)
        {
            return !float.IsNaN(position.x) && !float.IsInfinity(position.x) &&
                !float.IsNaN(position.y) && !float.IsInfinity(position.y) &&
                position.x >= 0.0f && position.x <= 1.0f &&
                position.y >= 0.0f && position.y <= 1.0f;
        }

        private string BuildStatusText(PoseFrame frame)
        {
            string status = frame == null
                ? "等待姿态数据..."
                : $"采集 {frame.CaptureTimeMs:0} ms  |  有效关节 " +
                    $"{CountReliableJoints(frame, _confidenceThreshold)}/{PoseFrame.JointCount}";

            if (_udpSource != null)
            {
                status += $"\nUDP {_udpSource.BoundPort}  |  收帧 {_udpSource.ReceivedFrameCount}" +
                    $"  |  无效包 {_udpSource.InvalidPacketCount}";

                if (!string.IsNullOrEmpty(_udpSource.LastError))
                {
                    status += $"\n{_udpSource.LastError}";
                }
            }

            return status;
        }

        private void OnGUI()
        {
            Rect targetRect = CalculateScreenRect(_previewRect, Screen.width, Screen.height);
            Color previousColor = GUI.color;
            GUI.color = new Color(0.02f, 0.03f, 0.05f, 0.75f);
            GUI.DrawTexture(targetRect, Texture2D.whiteTexture);
            GUI.color = previousColor;
            GUI.Box(targetRect, "姿态调试");
            GUI.Label(
                new Rect(targetRect.x + 8.0f, targetRect.y + 20.0f, targetRect.width - 16.0f, 52.0f),
                StatusText);

            PoseFrame frame = _poseSource?.Latest;

            if (frame == null)
            {
                return;
            }

            DrawSkeleton(frame, targetRect);
        }

        private void DrawSkeleton(PoseFrame frame, Rect targetRect)
        {
            for (int i = 0; i < BoneStarts.Length; i++)
            {
                PoseJoint start = frame.GetJoint(BoneStarts[i]);
                PoseJoint end = frame.GetJoint(BoneEnds[i]);

                if (!IsReliable(start, _confidenceThreshold) ||
                    !IsReliable(end, _confidenceThreshold))
                {
                    continue;
                }

                DrawLine(
                    ProjectJoint(start.Position, targetRect, _mirrorX),
                    ProjectJoint(end.Position, targetRect, _mirrorX),
                    new Color(0.2f, 0.85f, 1.0f, 0.9f),
                    3.0f);
            }

            foreach (PoseJoint joint in frame.Joints)
            {
                if (!HasDrawablePosition(joint.Position))
                {
                    continue;
                }

                Vector2 point = ProjectJoint(joint.Position, targetRect, _mirrorX);
                DrawJoint(
                    point,
                    IsReliable(joint, _confidenceThreshold)
                        ? new Color(0.3f, 1.0f, 0.4f, 1.0f)
                        : new Color(1.0f, 0.55f, 0.15f, 1.0f));
            }
        }

        private static void DrawJoint(Vector2 center, Color color)
        {
            const float size = 9.0f;
            Color previousColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(
                new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size),
                Texture2D.whiteTexture);
            GUI.color = previousColor;
        }

        private static void DrawLine(Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            float length = delta.magnitude;

            if (length <= Mathf.Epsilon)
            {
                return;
            }

            Matrix4x4 previousMatrix = GUI.matrix;
            Color previousColor = GUI.color;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            GUIUtility.RotateAroundPivot(angle, start);
            GUI.color = color;
            GUI.DrawTexture(
                new Rect(start.x, start.y - thickness * 0.5f, length, thickness),
                Texture2D.whiteTexture);
            GUI.matrix = previousMatrix;
            GUI.color = previousColor;
        }

        private void OnApplicationQuit()
        {
            StopPoseSource();
        }

        private void OnDestroy()
        {
            StopPoseSource();
        }
    }
}
