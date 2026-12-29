using System;
using Dance.Contracts;

namespace Dance.Gameplay
{
    public enum PoseHealthStatus
    {
        WaitingForFirstFrame,
        Healthy,
        WaitingForPlayer,
        FirstFrameTimeout,
        FrameStalled,
        InvalidPackets,
        CaptureTimeRegressed,
        BackendExited
    }

    public sealed class PoseSourceHealthMonitor
    {
        private double _firstFrameTimeoutMs = 5000.0;
        private double _frameTimeoutMs = 1500.0;
        private long _invalidPacketThreshold = 10;
        private PoseFrame _lastFrame;
        private double _lastCaptureTimeMs;
        private long _lastInvalidPacketCount;
        private long _invalidPacketStreak;
        private bool _hasReceivedFrame;
        private bool _currentFrameHasPlayer;

        public event Action<PoseHealthStatus> StatusChanged;

        public PoseHealthStatus Status { get; private set; } = PoseHealthStatus.WaitingForFirstFrame;
        public double TimeWithoutNewFrameMs { get; private set; }

        public double FirstFrameTimeoutMs
        {
            get => _firstFrameTimeoutMs;
            set => _firstFrameTimeoutMs = ValidateTimeout(value, nameof(value));
        }

        public double FrameTimeoutMs
        {
            get => _frameTimeoutMs;
            set => _frameTimeoutMs = ValidateTimeout(value, nameof(value));
        }

        public long InvalidPacketThreshold
        {
            get => _invalidPacketThreshold;
            set
            {
                if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
                _invalidPacketThreshold = value;
            }
        }

        public bool ShouldPause => Status == PoseHealthStatus.FirstFrameTimeout ||
            Status == PoseHealthStatus.FrameStalled ||
            Status == PoseHealthStatus.InvalidPackets ||
            Status == PoseHealthStatus.CaptureTimeRegressed ||
            Status == PoseHealthStatus.BackendExited;

        public string Message
        {
            get
            {
                switch (Status)
                {
                    case PoseHealthStatus.Healthy:
                        return "姿态输入正常";
                    case PoseHealthStatus.WaitingForPlayer:
                        return "未检测到有效玩家，请进入摄像头画面";
                    case PoseHealthStatus.FirstFrameTimeout:
                        return "摄像头首帧超时，请检查后端与设备";
                    case PoseHealthStatus.FrameStalled:
                        return "姿态数据已停滞，请检查摄像头与后端";
                    case PoseHealthStatus.InvalidPackets:
                        return "持续收到无效 UDP 数据包";
                    case PoseHealthStatus.CaptureTimeRegressed:
                        return "采集时间戳发生回退";
                    case PoseHealthStatus.BackendExited:
                        return "视觉后端已退出";
                    default:
                        return "等待摄像头首帧";
                }
            }
        }

        public void Reset()
        {
            _lastFrame = null;
            _lastCaptureTimeMs = 0.0;
            _lastInvalidPacketCount = 0;
            _invalidPacketStreak = 0;
            _hasReceivedFrame = false;
            _currentFrameHasPlayer = false;
            TimeWithoutNewFrameMs = 0.0;
            SetStatus(PoseHealthStatus.WaitingForFirstFrame);
        }

        public PoseHealthStatus Update(
            double deltaMs,
            PoseFrame frame,
            bool? backendRunning = null,
            long invalidPacketCount = 0)
        {
            if (!IsFinite(deltaMs) || deltaMs < 0.0)
                throw new ArgumentOutOfRangeException(nameof(deltaMs));
            if (invalidPacketCount < 0)
                throw new ArgumentOutOfRangeException(nameof(invalidPacketCount));

            if (backendRunning == false)
            {
                SetStatus(PoseHealthStatus.BackendExited);
                return Status;
            }

            UpdateInvalidPackets(invalidPacketCount);
            bool hasNewFrame = frame != null && !ReferenceEquals(frame, _lastFrame);

            if (hasNewFrame)
            {
                bool regressed = _hasReceivedFrame && frame.CaptureTimeMs < _lastCaptureTimeMs;
                _lastFrame = frame;
                _lastCaptureTimeMs = frame.CaptureTimeMs;
                _hasReceivedFrame = true;
                _currentFrameHasPlayer = HasReliableJoint(frame);
                TimeWithoutNewFrameMs = 0.0;
                _invalidPacketStreak = 0;

                if (regressed)
                {
                    SetStatus(PoseHealthStatus.CaptureTimeRegressed);
                    return Status;
                }
            }
            else
            {
                TimeWithoutNewFrameMs += deltaMs;
            }

            if (_invalidPacketStreak >= _invalidPacketThreshold)
            {
                SetStatus(PoseHealthStatus.InvalidPackets);
            }
            else if (hasNewFrame)
            {
                SetStatus(_currentFrameHasPlayer
                    ? PoseHealthStatus.Healthy
                    : PoseHealthStatus.WaitingForPlayer);
            }
            else if (_hasReceivedFrame && TimeWithoutNewFrameMs >= _frameTimeoutMs)
            {
                SetStatus(PoseHealthStatus.FrameStalled);
            }
            else if (!_hasReceivedFrame && TimeWithoutNewFrameMs >= _firstFrameTimeoutMs)
            {
                SetStatus(PoseHealthStatus.FirstFrameTimeout);
            }
            else if (_hasReceivedFrame)
            {
                SetStatus(_currentFrameHasPlayer
                    ? PoseHealthStatus.Healthy
                    : PoseHealthStatus.WaitingForPlayer);
            }
            else
            {
                SetStatus(PoseHealthStatus.WaitingForFirstFrame);
            }

            return Status;
        }

        private void UpdateInvalidPackets(long invalidPacketCount)
        {
            if (invalidPacketCount < _lastInvalidPacketCount)
            {
                _lastInvalidPacketCount = invalidPacketCount;
                _invalidPacketStreak = 0;
                return;
            }

            long added = invalidPacketCount - _lastInvalidPacketCount;
            _invalidPacketStreak = added > 0 ? _invalidPacketStreak + added : 0;
            _lastInvalidPacketCount = invalidPacketCount;
        }

        private static bool HasReliableJoint(PoseFrame frame)
        {
            if (frame.Joints == null) return false;

            foreach (PoseJoint joint in frame.Joints)
            {
                if (joint.Confidence >= 0.5f &&
                    !float.IsNaN(joint.Position.x) && !float.IsInfinity(joint.Position.x) &&
                    !float.IsNaN(joint.Position.y) && !float.IsInfinity(joint.Position.y))
                    return true;
            }

            return false;
        }

        private void SetStatus(PoseHealthStatus status)
        {
            if (Status == status) return;
            Status = status;
            StatusChanged?.Invoke(status);
        }

        private static double ValidateTimeout(double value, string parameterName)
        {
            if (!IsFinite(value) || value <= 0.0)
                throw new ArgumentOutOfRangeException(parameterName);
            return value;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
