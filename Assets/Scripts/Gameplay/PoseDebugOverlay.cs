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
        [SerializeField, Range(0, 3)] private int _cameraRotation;

        private IPoseSource _poseSource;
        private UdpPoseSource _udpSource;
        private bool _ownsPoseSource;
        private Texture2D _windowTexture;
        private Texture2D _iconButtonTexture;
        private Texture2D _iconButtonHoverTexture;
        private Texture2D _rotateIconTexture;
        private GUIStyle _windowStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _iconButtonStyle;
        private DanceGameController _danceGameController;
        private FakeDanceDemo _fakeDanceDemo;
        private UdpCameraPreviewReceiver _cameraPreview;
        private Texture2D _cameraTexture;
        private Texture2D _nextCameraTexture;
        private Texture2D _rotatedCameraTexture;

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

        public int CameraRotation
        {
            get => _cameraRotation;
            set => _cameraRotation = (value % 4 + 4) % 4;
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

        public void RotateCamera()
        {
            CameraRotation = (_cameraRotation + 1) % 4;
            UpdateRotatedCameraTexture();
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

            if (_nextCameraTexture != null)
            {
                Destroy(_nextCameraTexture);
                _nextCameraTexture = null;
            }

            if (_rotatedCameraTexture != null)
            {
                Destroy(_rotatedCameraTexture);
                _rotatedCameraTexture = null;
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

        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            Rect preview = CalculateScreenRect(_previewRect, Screen.width, Screen.height);
            Vector2 guiPosition = new Vector2(
                screenPosition.x,
                Screen.height - screenPosition.y);
            return preview.Contains(guiPosition);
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
            return ProjectJoint(normalizedPosition, targetRect, mirrorX, 0);
        }

        public static Vector2 ProjectJoint(
            Vector2 normalizedPosition,
            Rect targetRect,
            bool mirrorX,
            int cameraRotation)
        {
            Vector2 rotated = RotateNormalizedPosition(normalizedPosition, cameraRotation);
            float x = mirrorX ? 1.0f - rotated.x : rotated.x;
            return new Vector2(
                targetRect.x + x * targetRect.width,
                targetRect.y + rotated.y * targetRect.height);
        }

        public static Vector2 RotateNormalizedPosition(Vector2 position, int cameraRotation)
        {
            int rotation = (cameraRotation % 4 + 4) % 4;

            switch (rotation)
            {
                case 1:
                    return new Vector2(1.0f - position.y, position.x);
                case 2:
                    return new Vector2(1.0f - position.x, 1.0f - position.y);
                case 3:
                    return new Vector2(position.y, 1.0f - position.x);
                default:
                    return position;
            }
        }

        public static Vector2Int RotatePixelPosition(
            int x,
            int y,
            int sourceWidth,
            int sourceHeight,
            int cameraRotation)
        {
            int rotation = (cameraRotation % 4 + 4) % 4;

            switch (rotation)
            {
                case 1:
                    return new Vector2Int(y, sourceWidth - 1 - x);
                case 2:
                    return new Vector2Int(sourceWidth - 1 - x, sourceHeight - 1 - y);
                case 3:
                    return new Vector2Int(sourceHeight - 1 - y, x);
                default:
                    return new Vector2Int(x, y);
            }
        }

        public static float CalculatePreviewHeight(
            float width,
            int textureWidth,
            int textureHeight,
            float titleHeight)
        {
            if (width <= 0.0f)
                throw new ArgumentOutOfRangeException(nameof(width));
            if (textureWidth <= 0 || textureHeight <= 0)
                throw new ArgumentOutOfRangeException(nameof(textureWidth));

            return titleHeight + width * textureHeight / textureWidth;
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

            const int radius = 12;
            _windowTexture = CreateRoundedTexture(
                48,
                radius,
                new Color(0.02f, 0.05f, 0.08f, 0.94f));
            _iconButtonTexture = CreateRoundedTexture(
                48,
                radius,
                new Color(0.035f, 0.10f, 0.14f, 0.98f));
            _iconButtonHoverTexture = CreateRoundedTexture(
                48,
                radius,
                new Color(0.06f, 0.24f, 0.25f, 1.0f));
            _rotateIconTexture = DanceIconTexture.CreateRotate();
            _windowStyle = new GUIStyle(GUI.skin.box);
            _windowStyle.normal.background = _windowTexture;
            _windowStyle.border = new RectOffset(radius, radius, radius, radius);
            _titleStyle = new GUIStyle(GUI.skin.label);
            _titleStyle.fontSize = 20;
            _titleStyle.fontStyle = FontStyle.Bold;
            _titleStyle.alignment = TextAnchor.MiddleCenter;
            _titleStyle.normal.textColor = new Color(0.45f, 0.90f, 0.88f, 1.0f);
            _iconButtonStyle = new GUIStyle(GUI.skin.button);
            _iconButtonStyle.normal.background = _iconButtonTexture;
            _iconButtonStyle.hover.background = _iconButtonHoverTexture;
            _iconButtonStyle.active.background = _iconButtonHoverTexture;
            _iconButtonStyle.border = new RectOffset(radius, radius, radius, radius);
            _iconButtonStyle.padding = new RectOffset(5, 5, 4, 4);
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
            const float titleHeight = 44.0f;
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

            if (_cameraPreview != null && _cameraPreview.TryConsumeLatest(out byte[] jpeg))
            {
                if (_nextCameraTexture == null)
                {
                    _nextCameraTexture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    _nextCameraTexture.hideFlags = HideFlags.DontSave;
                }

                if (_nextCameraTexture.LoadImage(jpeg, false))
                {
                    Texture2D previousTexture = _cameraTexture;
                    _cameraTexture = _nextCameraTexture;
                    _nextCameraTexture = previousTexture;
                    UpdateRotatedCameraTexture();
                }
            }

            Texture2D displayTexture = _cameraRotation == 0
                ? _cameraTexture
                : _rotatedCameraTexture;

            if (displayTexture != null)
            {
                targetRect.height = CalculatePreviewHeight(
                    targetRect.width,
                    displayTexture.width,
                    displayTexture.height,
                    titleHeight);
            }

            GUI.Box(targetRect, GUIContent.none, _windowStyle);

            Rect collapseRect = new Rect(
                titleRect.x,
                titleRect.y,
                Mathf.Max(80.0f, titleRect.width - 96.0f),
                titleRect.height);
            Rect rotateRect = new Rect(
                titleRect.xMax - 48.0f,
                titleRect.y + 3.0f,
                44.0f,
                titleRect.height - 6.0f);

            if (GUI.Button(collapseRect, "实时姿态", _titleStyle))
            {
                ToggleCollapsed();
            }

            if (GUI.Button(rotateRect, new GUIContent(_rotateIconTexture), _iconButtonStyle))
            {
                RotateCamera();
            }

            Rect contentRect = new Rect(
                targetRect.x,
                targetRect.y + titleHeight,
                targetRect.width,
                targetRect.height - titleHeight);
            GUI.BeginGroup(contentRect);
            Rect localRect = new Rect(0.0f, 0.0f, contentRect.width, contentRect.height);
            Rect skeletonRect = localRect;

            if (displayTexture != null)
            {
                skeletonRect = CalculateAspectRect(
                    localRect,
                    displayTexture.width,
                    displayTexture.height);
                DrawCameraPreview(skeletonRect, displayTexture);
            }

            PoseFrame frame = _poseSource?.Latest;

            if (frame != null)
            {
                DrawSkeleton(frame, skeletonRect);
            }

            GUI.EndGroup();
        }

        private void UpdateRotatedCameraTexture()
        {
            if (_cameraTexture == null || _cameraRotation == 0)
            {
                if (_rotatedCameraTexture != null)
                {
                    Destroy(_rotatedCameraTexture);
                    _rotatedCameraTexture = null;
                }
                return;
            }

            int sourceWidth = _cameraTexture.width;
            int sourceHeight = _cameraTexture.height;
            bool swapDimensions = _cameraRotation % 2 != 0;
            int width = swapDimensions ? sourceHeight : sourceWidth;
            int height = swapDimensions ? sourceWidth : sourceHeight;
            Color[] source = _cameraTexture.GetPixels();
            Color[] rotated = new Color[source.Length];

            for (int y = 0; y < sourceHeight; y++)
            {
                for (int x = 0; x < sourceWidth; x++)
                {
                    Vector2Int destination = RotatePixelPosition(
                        x,
                        y,
                        sourceWidth,
                        sourceHeight,
                        _cameraRotation);
                    rotated[destination.y * width + destination.x] = source[y * sourceWidth + x];
                }
            }

            if (_rotatedCameraTexture == null ||
                _rotatedCameraTexture.width != width ||
                _rotatedCameraTexture.height != height)
            {
                if (_rotatedCameraTexture != null)
                {
                    Destroy(_rotatedCameraTexture);
                }

                _rotatedCameraTexture = new Texture2D(width, height, TextureFormat.RGB24, false);
                _rotatedCameraTexture.hideFlags = HideFlags.DontSave;
            }

            _rotatedCameraTexture.SetPixels(rotated);
            _rotatedCameraTexture.Apply();
        }

        private void DrawCameraPreview(Rect targetRect, Texture2D texture)
        {
            Matrix4x4 previousMatrix = GUI.matrix;
            Vector2 pivot = new Vector2(
                targetRect.x + targetRect.width * 0.5f,
                targetRect.y + targetRect.height * 0.5f);

            if (_mirrorX)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(-1.0f, 1.0f), pivot);
            }

            GUI.DrawTexture(targetRect, texture, ScaleMode.StretchToFill);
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
                    ProjectJoint(start.Position, targetRect, _mirrorX, _cameraRotation),
                    ProjectJoint(end.Position, targetRect, _mirrorX, _cameraRotation),
                    new Color(0.2f, 0.85f, 1.0f, 0.9f),
                    3.0f);
            }

            foreach (PoseJoint joint in frame.Joints)
            {
                if (!HasDrawablePosition(joint.Position))
                {
                    continue;
                }

                Vector2 point = ProjectJoint(joint.Position, targetRect, _mirrorX, _cameraRotation);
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
            if (_iconButtonTexture != null) Destroy(_iconButtonTexture);
            if (_iconButtonHoverTexture != null) Destroy(_iconButtonHoverTexture);
            if (_rotateIconTexture != null) Destroy(_rotateIconTexture);
        }
    }
}
