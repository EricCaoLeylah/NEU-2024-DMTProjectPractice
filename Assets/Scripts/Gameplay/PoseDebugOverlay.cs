using System;
using Dance.Contracts;
using Dance.Input;
using Dance.Gameplay.Development;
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
        [SerializeField] private int _cameraPreviewPort = 5056;

        private IPoseSource _poseSource;
        private UdpPoseSource _udpSource;
        private bool _ownsPoseSource;
        private Texture2D _windowTexture;
        private GUIStyle _windowStyle;
        private GUIStyle _titleStyle;
        private DanceGameController _danceGameController;
        private FakeDanceDemo _fakeDanceDemo;
        private UdpCameraPreviewReceiver _cameraPreview;
        private Texture2D _cameraTexture;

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

        public int CameraPreviewPort
        {
            get => _cameraPreviewPort;
            set => _cameraPreviewPort = value;
        }

        public bool IsCameraPreviewRunning => _cameraPreview != null && _cameraPreview.IsRunning;
        public long CameraPreviewFrameCount => _cameraPreview?.ReceivedFrameCount ?? 0;

        public IPoseSource PoseSource => _poseSource;
        public UdpPoseSource UdpSource => _udpSource;
        public bool OwnsPoseSource => _ownsPoseSource;
        public string StatusText => BuildStatusText(_poseSource?.Latest);
        public bool Collapsed { get; private set; }

        public bool ShouldDisplay
        {
            get
            {
                if (_danceGameController == null)
                {
                    return true;
                }

                if (_danceGameController.CurrentSong != null)
                {
                    return IsPlayingState(_danceGameController.CurrentSong.State);
                }

                return _fakeDanceDemo != null && _fakeDanceDemo.CurrentFlow != null &&
                    IsPlayingState(_fakeDanceDemo.State);
            }
        }

        private void Awake()
        {
            _danceGameController = GetComponent<DanceGameController>();
            _fakeDanceDemo = GetComponent<FakeDanceDemo>();
        }

        public void ToggleCollapsed()
        {
            Collapsed = !Collapsed;
        }

        private static bool IsPlayingState(GameState state)
        {
            return state == GameState.Playing || state == GameState.Paused;
        }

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

            StartCameraPreview();
        }

        public void StartCameraPreview()
        {
            if (_cameraPreview != null)
            {
                return;
            }

            UdpCameraPreviewReceiver receiver = new UdpCameraPreviewReceiver(_cameraPreviewPort);

            try
            {
                receiver.Start();
                _cameraPreview = receiver;
            }
            catch
            {
                receiver.Dispose();
                throw;
            }
        }

        public void StopCameraPreview()
        {
            if (_cameraPreview != null)
            {
                _cameraPreview.Dispose();
                _cameraPreview = null;
            }

            if (_cameraTexture != null)
            {
                Destroy(_cameraTexture);
                _cameraTexture = null;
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

        public static Rect CalculateAspectRect(Rect targetRect, int textureWidth, int textureHeight)
        {
            if (targetRect.width <= 0.0f || targetRect.height <= 0.0f)
                throw new ArgumentOutOfRangeException(nameof(targetRect));
            if (textureWidth <= 0 || textureHeight <= 0)
                throw new ArgumentOutOfRangeException(nameof(textureWidth));

            float textureAspect = (float)textureWidth / textureHeight;
            float targetAspect = targetRect.width / targetRect.height;
            float width = targetRect.width;
            float height = targetRect.height;

            if (targetAspect > textureAspect)
                width = height * textureAspect;
            else
                height = width / textureAspect;

            return new Rect(
                targetRect.x + (targetRect.width - width) * 0.5f,
                targetRect.y + (targetRect.height - height) * 0.5f,
                width,
                height);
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

        private void EnsureGuiStyles()
        {
            if (_windowStyle != null)
            {
                return;
            }

            const int radius = 7;
            _windowTexture = CreateRoundedTexture(
                40,
                radius,
                new Color(0.02f, 0.03f, 0.05f, 0.88f));
            _windowStyle = new GUIStyle(GUI.skin.box);
            _windowStyle.normal.background = _windowTexture;
            _windowStyle.border = new RectOffset(radius, radius, radius, radius);
            _titleStyle = new GUIStyle(GUI.skin.label);
            _titleStyle.fontSize = 24;
            _titleStyle.fontStyle = FontStyle.Bold;
            _titleStyle.alignment = TextAnchor.MiddleCenter;
            _titleStyle.normal.textColor = new Color(0.65f, 0.90f, 1.0f, 1.0f);
        }

        public static Texture2D CreateRoundedTexture(int size, int radius, Color color)
        {
            if (size < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(size));
            }

            if (radius <= 0 || radius >= size / 2)
            {
                throw new ArgumentOutOfRangeException(nameof(radius));
            }

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(
                        0.0f,
                        Mathf.Abs(x - (size - 1) * 0.5f) - (size * 0.5f - radius));
                    float dy = Mathf.Max(
                        0.0f,
                        Mathf.Abs(y - (size - 1) * 0.5f) - (size * 0.5f - radius));
                    float alpha = dx * dx + dy * dy <= radius * radius ? color.a : 0.0f;
                    pixels[y * size + x] = new Color(color.r, color.g, color.b, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.DontSave;
            return texture;
        }

        private void OnGUI()
        {
            if (!ShouldDisplay)
            {
                return;
            }

            EnsureGuiStyles();
            Rect targetRect = CalculateScreenRect(
                _previewRect, Screen.width, Screen.height);
            const float titleHeight = 36.0f;
            float collapsedWidth = Mathf.Min(170.0f, targetRect.width);
            Rect titleRect = Collapsed
                ? new Rect(targetRect.x + targetRect.width - collapsedWidth, targetRect.y, collapsedWidth, titleHeight)
                : new Rect(targetRect.x, targetRect.y, targetRect.width, titleHeight);

            if (Collapsed)
            {
                GUI.Box(titleRect, GUIContent.none, _windowStyle);
                if (GUI.Button(titleRect, "实时姿态", _titleStyle))
                {
                    ToggleCollapsed();
                }

                return;
            }

            GUI.Box(targetRect, GUIContent.none, _windowStyle);

            if (GUI.Button(titleRect, "实时姿态", _titleStyle))
            {
                ToggleCollapsed();
            }

            if (_cameraPreview != null && _cameraPreview.TryConsumeLatest(out byte[] jpeg))
            {
                if (_cameraTexture == null)
                {
                    _cameraTexture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    _cameraTexture.hideFlags = HideFlags.DontSave;
                }

                _cameraTexture.LoadImage(jpeg, false);
            }

            Rect contentRect = new Rect(
                targetRect.x,
                targetRect.y + titleHeight,
                targetRect.width,
                targetRect.height - titleHeight);
            Rect skeletonRect = contentRect;

            if (_cameraTexture != null)
            {
                skeletonRect = CalculateAspectRect(
                    contentRect,
                    _cameraTexture.width,
                    _cameraTexture.height);
                DrawCameraPreview(skeletonRect);
            }

            PoseFrame frame = _poseSource?.Latest;

            if (frame != null)
            {
                DrawSkeleton(frame, skeletonRect);
            }
        }

        private void DrawCameraPreview(Rect targetRect)
        {
            Matrix4x4 previousMatrix = GUI.matrix;

            if (_mirrorX)
            {
                GUIUtility.ScaleAroundPivot(
                    new Vector2(-1.0f, 1.0f),
                    new Vector2(targetRect.x + targetRect.width * 0.5f, targetRect.y));
            }

            GUI.DrawTexture(targetRect, _cameraTexture, ScaleMode.StretchToFill);
            GUI.matrix = previousMatrix;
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
            StopCameraPreview();
        }

        private void OnDestroy()
        {
            StopPoseSource();
            StopCameraPreview();

            if (_windowTexture != null)
            {
                Destroy(_windowTexture);
                _windowTexture = null;
            }
        }
    }
}
