using System;
using System.IO;
using System.Runtime.InteropServices;
using Dance.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace JustDanceLab.NeonDemo
{
    /// <summary>
    /// 铺满 Game 画面的视频背景。视频先输出到和源视频同宽高比的 RenderTexture，
    /// 再用居中的 uvRect 裁掉多余部分，因此任何屏幕比例都不会被拉伸。
    /// 所有 HUD 都是 Canvas 里排在它后面的兄弟节点，会自动叠在视频上方。
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    [RequireComponent(typeof(VideoPlayer))]
    [RequireComponent(typeof(AudioSource))]
    public sealed class FullscreenVideoBackdrop : MonoBehaviour, IPointerClickHandler
    {
        [Header("画面（搭建菜单会自动绑定）")]
        [Tooltip("全屏 RawImage。VideoPlayer 渲染到运行时创建的 RenderTexture，再显示在这里。")]
        public RawImage surface;

        [Tooltip("视频可见时才显示的柔和暗角：压暗顶部、左侧和底部，让评语、星星、领舞小人仍然清楚。")]
        public RawImage readabilityShade;

        [Header("默认视频")]
        [Tooltip("默认播放的示例/舞曲 VideoClip。当前界面已移除更换视频按钮，由场景/流程决定播放哪段视频。")]
        public VideoClip defaultClip;

        [Header("界面（搭建菜单会自动绑定）")]
        public GameObject statusBadge;
        public Image statusPanel;
        public TMP_Text statusLabel;

        [Header("播放")]
        public bool loop = true;

        [Tooltip("为 false 时载入并准备好首帧，但停在暂停状态；由整局流程在倒计时结束后调用 Replay() 开始播放。")]
        public bool startPlayback = true;

        [NonSerialized] public bool inputEnabled = true;
        public bool externallyControlled;
        public event Action<Vector2> PlaybackClicked;
        public event Action PlaybackExitRequested;

        [Tooltip("压暗画面，保证星星、评语和领舞小人清楚。0 = 原始亮度，0.14 = 稍微压暗。")]
        [Range(0f, 0.6f)]
        public float dimAmount = 0.14f;

        [Tooltip("RenderTexture 最长边的上限。3840 可保留 4K 横屏视频铺满竖屏后所需的细节，显存不足可调低。")]
        [Range(720, 4096)]
        public int maxTextureLongEdge = 3840;

        [Tooltip("记住这个工程上次成功打开的视频路径，下次 Play 自动播放。")]
        public bool rememberLastFile = true;

        const string PrefKeyPrefix = "JustDanceLab.FullscreenVideo.LastPath.";
        const int MaxPath = 4096;

        static readonly Color NormalLabelColor = new Color(0.88f, 0.97f, 1f, 1f);
        static readonly Color ErrorLabelColor = new Color(1f, 0.46f, 0.51f, 1f);

        enum State
        {
            Idle,
            Loading,
            Playing,
            Paused,
            Error
        }

        VideoPlayer player;
        AudioSource audioSource;
        RenderTexture videoTexture;
        State state = State.Idle;
        bool started;
        bool usingFile;
        bool fallbackAttempted;
        bool pickerOpen;
        bool listenersBound;
        bool corePlaybackActionVisible;
        bool corePlaybackActionPaused;
        RawImage actionIcon;
        Texture2D pauseIcon;
        Texture2D playIcon;
        Texture2D exitIcon;
        GameObject exitButton;
        string currentFile = "";
        string lastDirectory = "";
        Vector2 lastFittedRectSize;
        string noticeText = "";
        bool noticeIsError;

        /// <summary>当前是否有可继续播放的画面（加载中不算）。</summary>
        public bool HasPlayableVideo
        {
            get { return state == State.Playing || state == State.Paused; }
        }

        /// <summary>当前视频尺寸和屏幕显示尺寸下，实际写入 RawImage.uvRect 的裁剪区域。冒烟测试可读。</summary>
        public Rect AppliedUvRect
        {
            get { return surface != null ? surface.uvRect : new Rect(0f, 0f, 1f, 1f); }
        }

        public bool IsPaused
        {
            get { return state == State.Paused; }
        }

        public bool IsSurfaceVisible
        {
            get { return surface != null && surface.enabled && surface.texture != null; }
        }

        public RenderTexture ActiveRenderTexture
        {
            get { return videoTexture; }
        }

        public string CurrentFile
        {
            get { return currentFile; }
        }

        public static string LastFilePrefKey
        {
            get
            {
                // 不同工程副本（_unity_test_project）不要共用上一次文件，避免测试路径污染正式工程。
                string path = (Application.dataPath ?? "JustDanceLab").ToLowerInvariant();
                uint hash = 2166136261u;
                for (int i = 0; i < path.Length; i++)
                {
                    hash ^= path[i];
                    hash *= 16777619u;
                }
                return PrefKeyPrefix + hash.ToString("x8");
            }
        }

        void Awake()
        {
            player = GetComponent<VideoPlayer>();
            audioSource = GetComponent<AudioSource>();
            if (surface == null) surface = GetComponent<RawImage>();

            ConfigurePlayer();
            BindListeners();
            HideSurfaceAndReleaseTexture();

            pauseIcon = DanceIconTexture.CreatePause();
            playIcon = DanceIconTexture.CreatePlay();
            exitIcon = DanceIconTexture.CreateExit();

            if (statusBadge != null)
            {
                RectTransform badgeRect = statusBadge.GetComponent<RectTransform>();
                badgeRect.sizeDelta = new Vector2(88.0f, 88.0f);
                Button actionButton = statusBadge.GetComponent<Button>();
                if (actionButton == null) actionButton = statusBadge.AddComponent<Button>();
                actionButton.targetGraphic = statusPanel;
                actionButton.onClick.AddListener(OnPlaybackActionButtonClicked);
                if (statusPanel != null) statusPanel.raycastTarget = true;

                if (statusLabel != null)
                {
                    GameObject iconObject = new GameObject(
                        "ActionIcon",
                        typeof(RectTransform),
                        typeof(CanvasRenderer),
                        typeof(RawImage));
                    iconObject.transform.SetParent(statusBadge.transform, false);
                    actionIcon = iconObject.GetComponent<RawImage>();
                    actionIcon.raycastTarget = false;
                    actionIcon.rectTransform.anchorMin = Vector2.zero;
                    actionIcon.rectTransform.anchorMax = Vector2.one;
                    actionIcon.rectTransform.offsetMin = new Vector2(10.0f, 10.0f);
                    actionIcon.rectTransform.offsetMax = new Vector2(-10.0f, -10.0f);
                    statusLabel.gameObject.SetActive(false);
                }

                CreateExitButton();
            }

            RefreshUi();
        }

        void Start()
        {
            started = true;

            if (rememberLastFile)
            {
                string saved = PlayerPrefs.GetString(LastFilePrefKey, "");
                if (!string.IsNullOrEmpty(saved))
                {
                    if (File.Exists(saved) && IsSupportedVideoFile(saved))
                    {
                        PlayFile(saved);
                        return;
                    }
                    PlayerPrefs.DeleteKey(LastFilePrefKey);
                    PlayerPrefs.Save();
                }
            }

            if (defaultClip != null)
            {
                PlayClip(defaultClip);
                return;
            }

            state = State.Idle;
            RefreshUi();
        }

        void OnDestroy()
        {
            if (player != null)
            {
                player.prepareCompleted -= OnPrepareCompleted;
                player.errorReceived -= OnVideoError;
                player.Stop();
                if (player.targetTexture == videoTexture) player.targetTexture = null;
            }
            if (pauseIcon != null) Destroy(pauseIcon);
            if (playIcon != null) Destroy(playIcon);
            if (exitIcon != null) Destroy(exitIcon);
            ReleaseTexture();
        }

        void ConfigurePlayer()
        {
            player.playOnAwake = false;
            player.isLooping = loop;
            player.waitForFirstFrame = true;
            player.skipOnDrop = true;
            player.playbackSpeed = 1f;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.aspectRatio = VideoAspectRatio.Stretch;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;

            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;
            audioSource.volume = 1f;
            audioSource.mute = false;
            player.SetTargetAudioSource(0, audioSource);
        }

        void BindListeners()
        {
            if (listenersBound) return;
            listenersBound = true;
            player.prepareCompleted += OnPrepareCompleted;
            player.errorReceived += OnVideoError;
        }

        /// <summary>播放工程里已导入的 VideoClip（例如 Project 窗口中的 mp4 资源）。</summary>
        public void PlayClip(VideoClip clip)
        {
            if (clip == null)
            {
                ShowPickerNotice("NO VIDEO SELECTED", true);
                return;
            }

            usingFile = false;
            currentFile = "";
            fallbackAttempted = false;
            noticeText = "";
            noticeIsError = false;
            BeginRequest(VideoSource.VideoClip, clip, "");
        }

        /// <summary>
        /// 直接播放电脑上的视频文件，不复制、不修改原文件。
        /// 返回 false 时不会打断当前正在播放的画面。
        /// </summary>
        public bool PlayFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(path);
            }
            catch (Exception)
            {
                return false;
            }

            if (!File.Exists(fullPath))
            {
                if (File.Exists(path)) fullPath = path;
                else
                {
                    ShowPickerNotice("FILE NOT FOUND\nCHOOSE ANOTHER FILE", true);
                    return false;
                }
            }

            if (!IsSupportedVideoFile(fullPath))
            {
                ShowPickerNotice("UNSUPPORTED FILE\nUSE MP4 (H.264)", true);
                return false;
            }

            usingFile = true;
            currentFile = fullPath;
            lastDirectory = Path.GetDirectoryName(fullPath);
            fallbackAttempted = false;
            noticeText = "";
            noticeIsError = false;
            BeginRequest(VideoSource.Url, null, fullPath);
            return true;
        }

        void BeginRequest(VideoSource source, VideoClip clip, string url)
        {
            if (player == null) player = GetComponent<VideoPlayer>();
            if (player == null) player = gameObject.AddComponent<VideoPlayer>();
            if (audioSource == null) audioSource = GetComponent<AudioSource>();

            state = State.Loading;
            player.Stop();
            if (audioSource != null) audioSource.Stop();
            if (player.targetTexture != null) player.targetTexture = null;
            ReleaseTexture();

            if (surface != null)
            {
                surface.texture = null;
                surface.enabled = false;
                surface.uvRect = new Rect(0f, 0f, 1f, 1f);
            }
            SetShadeVisible(false);

            RefreshUi();

            player.source = source;
            if (source == VideoSource.Url)
            {
                player.clip = null;
                player.url = url;
            }
            else
            {
                player.url = "";
                player.clip = clip;
            }

            player.Prepare();
        }

        void OnPrepareCompleted(VideoPlayer source)
        {
            if ((!externallyControlled && state != State.Loading) || !source.isPrepared) return;

            int width = checked((int)source.width);
            int height = checked((int)source.height);
            if (width <= 0 || height <= 0)
            {
                HandlePlaybackFailure("没有拿到有效的视频宽高");
                return;
            }

            int rtWidth;
            int rtHeight;
            CalculateTextureSize(width, height, maxTextureLongEdge, out rtWidth, out rtHeight);

            RenderTexture rt = new RenderTexture(rtWidth, rtHeight, 0, RenderTextureFormat.ARGB32);
            rt.name = "FullscreenVideoRT_" + rtWidth + "x" + rtHeight;
            rt.useMipMap = false;
            rt.autoGenerateMips = false;
            rt.filterMode = FilterMode.Bilinear;
            rt.wrapMode = TextureWrapMode.Clamp;
            rt.hideFlags = HideFlags.DontSave;
            if (!rt.Create())
            {
                Destroy(rt);
                HandlePlaybackFailure("无法创建视频 RenderTexture");
                return;
            }

            videoTexture = rt;
            source.targetTexture = rt;
            source.aspectRatio = VideoAspectRatio.Stretch;

            if (source.audioTrackCount > 0)
            {
                source.EnableAudioTrack(0, true);
                source.SetTargetAudioSource(0, audioSource);
                source.audioOutputMode = VideoAudioOutputMode.AudioSource;
            }

            surface.texture = rt;
            surface.color = new Color(1f - dimAmount, 1f - dimAmount, 1f - dimAmount, 1f);
            surface.enabled = true;
            SetShadeVisible(true);
            lastFittedRectSize = new Vector2(-1f, -1f);
            FitToScreen();

            if (startPlayback)
            {
                source.Play();
                state = State.Playing;
            }
            else
            {
                // 供大厅/倒计时流程使用：视频先Prepare好并保持暂停，进入跳舞时 Replay() 再真正播放。
                state = State.Paused;
            }
            RefreshUi();

            if (usingFile && rememberLastFile && !string.IsNullOrEmpty(currentFile))
            {
                PlayerPrefs.SetString(LastFilePrefKey, currentFile);
                PlayerPrefs.Save();
            }

            Debug.Log("[FullscreenVideo] PLAYING " + (usingFile ? currentFile : (source.clip != null ? source.clip.name : "(clip)")) +
                      " source=" + width + "x" + height + " texture=" + rtWidth + "x" + rtHeight);
        }

        void OnVideoError(VideoPlayer source, string message)
        {
            Debug.LogWarning("[FullscreenVideo] 无法播放视频: " + message + " source=" +
                             (usingFile ? currentFile : (source.clip != null ? source.clip.name : "(unknown)")));
            if (externallyControlled || state == State.Loading || state == State.Playing || state == State.Paused)
            {
                HandlePlaybackFailure(message);
            }
        }

        void HandlePlaybackFailure(string reason)
        {
            player.Stop();
            if (player.targetTexture != null) player.targetTexture = null;
            ReleaseTexture();
            if (surface != null)
            {
                surface.texture = null;
                surface.enabled = false;
                surface.uvRect = new Rect(0f, 0f, 1f, 1f);
            }
            SetShadeVisible(false);

            noticeText = "";
            noticeIsError = false;

            if (usingFile && rememberLastFile)
            {
                // 下次 Play 不再反复尝试这个坏文件。
                PlayerPrefs.DeleteKey(LastFilePrefKey);
                PlayerPrefs.Save();
            }

            // 文件失败时，如果场景配了默认视频，就退回默认视频，避免只剩黑背景。
            if (usingFile && defaultClip != null && !fallbackAttempted)
            {
                fallbackAttempted = true;
                usingFile = false;
                currentFile = "";
                BeginRequest(VideoSource.VideoClip, defaultClip, "");
                noticeText = "DEMO VIDEO PLAYING\nTHAT FILE DIDN'T WORK";
                noticeIsError = false;
                RefreshUi();
                return;
            }

            state = State.Error;
            RefreshUi();
        }

        void ReleaseTexture()
        {
            if (videoTexture != null)
            {
                if (player != null && player.targetTexture == videoTexture) player.targetTexture = null;
                videoTexture.Release();
                if (Application.isPlaying) Destroy(videoTexture);
                else DestroyImmediate(videoTexture);
                videoTexture = null;
            }
        }

        void HideSurfaceAndReleaseTexture()
        {
            if (surface != null)
            {
                surface.texture = null;
                surface.enabled = false;
                surface.uvRect = new Rect(0f, 0f, 1f, 1f);
            }
            SetShadeVisible(false);
            ReleaseTexture();
        }

        void SetShadeVisible(bool visible)
        {
            if (readabilityShade != null && readabilityShade.gameObject.activeSelf != visible)
                readabilityShade.gameObject.SetActive(visible);
        }

        void Update()
        {
            if (!started) return;

            if (surface != null && surface.enabled)
            {
                Rect rect = surface.rectTransform.rect;
                if (Mathf.Abs(rect.width - lastFittedRectSize.x) > 0.01f ||
                    Mathf.Abs(rect.height - lastFittedRectSize.y) > 0.01f)
                {
                    FitToScreen();
                }
            }

            if (!inputEnabled) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                TogglePause();
            }
            if (keyboard.rKey.wasPressedThisFrame)
            {
                Replay();
            }
        }

        /// <summary>
        /// 将视频居中铺满整个 RawImage：保持宽高比，屏幕比视频“瘦”就裁左右，比视频“宽”就裁上下。
        /// 不拉伸、不留黑边。
        /// </summary>
        void FitToScreen()
        {
            if (surface == null || videoTexture == null) return;
            Rect rect = surface.rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;

            float screenAspect = rect.width / rect.height;
            float videoAspect = videoTexture.width / (float)videoTexture.height;
            Rect uv = new Rect(0f, 0f, 1f, 1f);

            if (screenAspect > videoAspect)
            {
                // 屏幕更宽：左右保持全宽，裁掉上下。
                float visibleHeight = videoAspect / screenAspect;
                uv = new Rect(0f, (1f - visibleHeight) * 0.5f, 1f, visibleHeight);
            }
            else if (screenAspect < videoAspect)
            {
                // 屏幕更瘦（例如把 16:9 视频放进 9:16）：上下保持全高，裁掉左右。
                float visibleWidth = screenAspect / videoAspect;
                uv = new Rect((1f - visibleWidth) * 0.5f, 0f, visibleWidth, 1f);
            }

            surface.uvRect = uv;
            lastFittedRectSize = new Vector2(rect.width, rect.height);
        }

        static void CalculateTextureSize(int sourceWidth, int sourceHeight, int maxLongEdge, out int width, out int height)
        {
            int limit = Mathf.Clamp(maxLongEdge, 720, 8192);
            float scale = Mathf.Min(1f, limit / (float)Mathf.Max(sourceWidth, sourceHeight));
            width = Mathf.Max(2, Mathf.RoundToInt(sourceWidth * scale));
            height = Mathf.Max(2, Mathf.RoundToInt(sourceHeight * scale));
        }

        /// <summary>打开 Windows 文件选择框；选中后直接全屏播放，不复制文件。</summary>
        public void OpenPicker()
        {
            if (pickerOpen) return;
            pickerOpen = true;
            try
            {
                string initialDirectory = lastDirectory;
                if (string.IsNullOrEmpty(initialDirectory) || !Directory.Exists(initialDirectory))
                {
                    initialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
                }
                if (string.IsNullOrEmpty(initialDirectory) || !Directory.Exists(initialDirectory))
                {
                    initialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                }

                string chosen = NativeVideoPicker.PickFile(initialDirectory, "选择要全屏播放的舞蹈视频");
                if (!string.IsNullOrEmpty(chosen))
                {
                    PlayFile(chosen);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[FullscreenVideo] 打开文件选择框失败: " + e);
                ShowPickerNotice("COULDN'T OPEN PICKER\nUSE O TO TRY AGAIN", true);
            }
            finally
            {
                pickerOpen = false;
            }
        }

        /// <summary>空格键或点击事件：暂停 / 继续；外部控制模式转发给核心流程。</summary>
        public void TogglePause()
        {
            if (player == null) return;
            if (state == State.Playing)
            {
                player.Pause();
                // AudioSource 输出模式下，部分 Unity 版本只暂停视频时钟，要再暂停目标 AudioSource，声音才会同步停住。
                if (audioSource != null && audioSource.isPlaying) audioSource.Pause();
                state = State.Paused;
                noticeText = "";
                noticeIsError = false;
                RefreshUi();
            }
            else if (state == State.Paused)
            {
                player.Play();
                if (audioSource != null) audioSource.UnPause();
                state = State.Playing;
                noticeText = "";
                noticeIsError = false;
                RefreshUi();
            }
        }

        /// <summary>R 键：回到 0 秒重新播放当前视频。</summary>
        public void Replay()
        {
            if (player == null || (state != State.Playing && state != State.Paused)) return;
            noticeText = "";
            noticeIsError = false;
            player.time = 0d;
            player.Play();
            if (audioSource != null && !audioSource.isPlaying) audioSource.UnPause();
            state = State.Playing;
            RefreshUi();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData == null || eventData.button != PointerEventData.InputButton.Left) return;
            if (state != State.Playing && state != State.Paused) return;

            if (externallyControlled)
            {
                PlaybackClicked?.Invoke(eventData.position);
                return;
            }

            TogglePause();
        }

        void ShowPickerNotice(string text, bool error)
        {
            noticeText = text;
            noticeIsError = error;
            RefreshUi();
        }

        void CreateExitButton()
        {
            RectTransform badgeRect = statusBadge.GetComponent<RectTransform>();
            exitButton = new GameObject(
                "ExitDanceButton",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));
            exitButton.layer = statusBadge.layer;
            exitButton.transform.SetParent(statusBadge.transform.parent, false);

            RectTransform exitRect = exitButton.GetComponent<RectTransform>();
            exitRect.anchorMin = badgeRect.anchorMin;
            exitRect.anchorMax = badgeRect.anchorMax;
            exitRect.pivot = badgeRect.pivot;
            exitRect.anchoredPosition = badgeRect.anchoredPosition + new Vector2(100.0f, 0.0f);
            exitRect.sizeDelta = badgeRect.sizeDelta;

            Image background = exitButton.GetComponent<Image>();
            background.sprite = statusPanel.sprite;
            background.type = statusPanel.type;
            background.color = statusPanel.color;
            Button button = exitButton.GetComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(OnExitButtonClicked);

            GameObject iconObject = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            iconObject.transform.SetParent(exitButton.transform, false);
            RectTransform iconRect = iconObject.GetComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(10.0f, 10.0f);
            iconRect.offsetMax = new Vector2(-10.0f, -10.0f);
            RawImage icon = iconObject.GetComponent<RawImage>();
            icon.texture = exitIcon;
            icon.raycastTarget = false;
        }

        void OnExitButtonClicked()
        {
            if (externallyControlled)
            {
                PlaybackExitRequested?.Invoke();
                return;
            }

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnPlaybackActionButtonClicked()
        {
            if (externallyControlled)
            {
                PlaybackClicked?.Invoke(Vector2.zero);
                return;
            }

            TogglePause();
        }

        public void SetCorePlaybackAction(bool visible, bool paused)
        {
            corePlaybackActionVisible = visible;
            corePlaybackActionPaused = paused;
            RefreshUi();
        }

        void RefreshUi()
        {
            if (externallyControlled)
            {
                if (statusBadge != null) statusBadge.SetActive(corePlaybackActionVisible);
                if (exitButton != null) exitButton.SetActive(corePlaybackActionVisible);
                if (actionIcon != null)
                {
                    actionIcon.enabled = true;
                    actionIcon.texture = corePlaybackActionPaused ? playIcon : pauseIcon;
                }
                return;
            }

            string status = "";
            bool error = false;
            if (!string.IsNullOrEmpty(noticeText))
            {
                status = noticeText;
                error = noticeIsError;
            }
            else if (state == State.Paused)
            {
                status = "PAUSED\nSPACE TO CONTINUE";
            }
            else if (state == State.Error)
            {
                status = "CAN'T PLAY THIS VIDEO\nTRY ANOTHER FILE";
                error = true;
            }

            bool showStatus = !string.IsNullOrEmpty(status);
            if (statusBadge != null) statusBadge.SetActive(showStatus);
            if (exitButton != null) exitButton.SetActive(showStatus);
            if (actionIcon != null) actionIcon.enabled = false;
            if (statusLabel != null)
            {
                statusLabel.gameObject.SetActive(true);
                statusLabel.enabled = true;
                statusLabel.text = status;
                statusLabel.color = error ? ErrorLabelColor : NormalLabelColor;
            }
            if (statusPanel != null)
            {
                statusPanel.color = Color.white;
            }
        }

        static bool IsSupportedVideoFile(string path)
        {
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext)) return false;
            switch (ext.ToLowerInvariant())
            {
                case ".mp4":
                case ".m4v":
                case ".mov":
                case ".webm":
                case ".avi":
                case ".wmv":
                    return true;
                default:
                    return false;
            }
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        static class NativeVideoPicker
        {
            [StructLayout(LayoutKind.Sequential)]
            struct OpenFileNameNative
            {
                public int lStructSize;
                public IntPtr hwndOwner;
                public IntPtr hInstance;
                public IntPtr lpstrFilter;
                public IntPtr lpstrCustomFilter;
                public int nMaxCustFilter;
                public int nFilterIndex;
                public IntPtr lpstrFile;
                public int nMaxFile;
                public IntPtr lpstrFileTitle;
                public int nMaxFileTitle;
                public IntPtr lpstrInitialDir;
                public IntPtr lpstrTitle;
                public int Flags;
                public short nFileOffset;
                public short nFileExtension;
                public IntPtr lpstrDefExt;
                public IntPtr lCustData;
                public IntPtr lpfnHook;
                public IntPtr lpTemplateName;
                public IntPtr pvReserved;
                public int dwReserved;
                public int FlagsEx;
            }

            [DllImport("user32.dll")]
            static extern IntPtr GetActiveWindow();

            [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            static extern bool GetOpenFileNameW(ref OpenFileNameNative ofn);

            const int OFN_HIDEREADONLY = 0x00000004;
            const int OFN_NOCHANGEDIR = 0x00000008;
            const int OFN_PATHMUSTEXIST = 0x00000800;
            const int OFN_FILEMUSTEXIST = 0x00001000;
            const int OFN_EXPLORER = 0x00080000;

            public static string PickFile(string initialDirectory, string title)
            {
                IntPtr filterPtr = IntPtr.Zero;
                IntPtr filePtr = IntPtr.Zero;
                IntPtr titlePtr = IntPtr.Zero;
                IntPtr initialDirPtr = IntPtr.Zero;
                IntPtr defExtPtr = IntPtr.Zero;
                try
                {
                    string filter =
                        "视频文件 (*.mp4;*.m4v;*.mov;*.webm;*.avi;*.wmv)\0*.mp4;*.m4v;*.mov;*.webm;*.avi;*.wmv\0" +
                        "所有文件 (*.*)\0*.*\0";
                    filterPtr = Marshal.StringToHGlobalUni(filter);
                    titlePtr = string.IsNullOrEmpty(title) ? IntPtr.Zero : Marshal.StringToHGlobalUni(title);
                    initialDirPtr = string.IsNullOrEmpty(initialDirectory) ? IntPtr.Zero : Marshal.StringToHGlobalUni(initialDirectory);
                    defExtPtr = Marshal.StringToHGlobalUni("mp4");

                    filePtr = Marshal.AllocHGlobal(MaxPath * 2);
                    // 清空文件名缓冲区；Marshal.WriteInt16 只写两个字节，不会越过缓冲区。
                    Marshal.WriteInt16(filePtr, 0, 0);

                    OpenFileNameNative ofn = new OpenFileNameNative();
                    ofn.lStructSize = Marshal.SizeOf(typeof(OpenFileNameNative));
                    ofn.hwndOwner = GetActiveWindow();
                    ofn.lpstrFilter = filterPtr;
                    ofn.nFilterIndex = 1;
                    ofn.lpstrFile = filePtr;
                    ofn.nMaxFile = MaxPath;
                    ofn.lpstrInitialDir = initialDirPtr;
                    ofn.lpstrTitle = titlePtr;
                    ofn.lpstrDefExt = defExtPtr;
                    ofn.Flags = OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR | OFN_HIDEREADONLY;

                    if (!GetOpenFileNameW(ref ofn)) return null;
                    return Marshal.PtrToStringUni(filePtr);
                }
                finally
                {
                    if (filterPtr != IntPtr.Zero) Marshal.FreeHGlobal(filterPtr);
                    if (filePtr != IntPtr.Zero) Marshal.FreeHGlobal(filePtr);
                    if (titlePtr != IntPtr.Zero) Marshal.FreeHGlobal(titlePtr);
                    if (initialDirPtr != IntPtr.Zero) Marshal.FreeHGlobal(initialDirPtr);
                    if (defExtPtr != IntPtr.Zero) Marshal.FreeHGlobal(defExtPtr);
                }
            }
        }
#else
        static class NativeVideoPicker
        {
            public static string PickFile(string initialDirectory, string title)
            {
                Debug.LogWarning("[FullscreenVideo] 当前平台的系统文件选择框还没接入，请在 Inspector 的 default Clip 里指定已导入的 VideoClip。");
                return null;
            }
        }
#endif
    }
}
