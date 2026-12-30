using System;
using System.Collections.Generic;
using Dance.Contracts;
using Dance.Gameplay;
using Dance.Gameplay.Songs;
using Dance.Scoring;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace JustDanceLab.NeonDemo
{
    [Serializable]
    public sealed class GameFlowSong
    {
        public string id;
        public string title;
        public string artist;
        public string difficulty;
        public string bpm;
        public string durationLabel;
        public Color primaryColor = Color.cyan;
        public Color secondaryColor = Color.magenta;
        [Range(0f, 180f)] public float demoMaxRotation = 55f;
        public bool fullScoreDemo;
    }

    /// <summary>结算页/排行榜里的一行成绩；所有引用由 GameFlowUiBuilder 生成并绑定。</summary>
    [Serializable]
    public sealed class GameFlowRow
    {
        public GameObject root;
        public Image background;
        public Image accent;
        public TMP_Text rankText;
        public TMP_Text scoreText;
        public TMP_Text metaText;
    }

    /// <summary>
    /// 整局流程：选歌大厅 → 倒计时 → 跟跳 → 结算成绩单 → 本地排行榜。
    /// useCoreGameplay 开启时使用正式曲库、UDP、核心评分与核心排行榜；关闭时保留内置演示。
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public sealed class JustDanceGameFlow : MonoBehaviour
    {
        public enum GameFlowState
        {
            Lobby,
            Countdown,
            Dancing,
            Results
        }

        [Header("现有 HUD / 演示驱动（一键生成自动绑定）")]
        public FullscreenVideoBackdrop videoBackdrop;
        public CoachCueDemoAnimator cueDemo;
        public CoachCueStrip cueStrip;
        public StarRatingDemoAnimator starDemo;
        public StarRatingWidget starWidget;
        public RatingIslandWidget ratingIsland;
        public GameObject cueBackdrop;
        public GameObject cueViewport;
        public GameObject starRailRoot;
        public GameObject ratingIslandRoot;

        [Header("真实核心（启用后关闭演示驱动）")]
        public bool useCoreGameplay;
        public DanceGameController coreController;
        public IPoseSource CorePoseSource { get; set; }

        [Header("歌曲与流程")]
        public GameFlowSong[] songs = Array.Empty<GameFlowSong>();
        public Sprite[] songCovers = Array.Empty<Sprite>();
        [Min(1f)] public float countdownSeconds = 3f;

        [Header("流程总控")]
        public GameObject lobbyRoot;
        public GameObject countdownRoot;
        public GameObject resultRoot;
        public GameObject leaderboardRoot;
        public GameObject coreStatusRoot;
        public TMP_Text coreStatusLabel;
        public Button coreStatusButton;
        public TMP_Text coreStatusButtonLabel;

        [Header("选歌大厅")]
        public TMP_Text lobbyIndexLabel;
        public TMP_Text lobbyTitleLabel;
        public TMP_Text lobbyArtistLabel;
        public TMP_Text lobbyDifficultyLabel;
        public TMP_Text lobbyMetaLabel;
        public TMP_Text lobbyBestScoreLabel;
        public TMP_Text lobbyBestMetaLabel;
        public Image lobbyCoverImage;
        public Image lobbyCoverGlow;
        public Image lobbyHeroGlow;
        public Image lobbyHeroOutline;
        public Image lobbyDifficultyPill;
        public Image[] lobbyBestStars;
        public Button lobbyPrevButton;
        public Button lobbyNextButton;
        public Button lobbyStartButton;
        public Button lobbyLeaderboardButton;
        public Button[] lobbyTrackButtons;
        public Image[] lobbyTrackBackgrounds;
        public Image[] lobbyTrackOutlines;
        public TMP_Text[] lobbyTrackTitles;
        public TMP_Text[] lobbyTrackDifficultyLabels;
        public TMP_Text[] lobbyTrackBestLabels;

        [Header("3 秒倒计时")]
        public TMP_Text countdownIndexLabel;
        public TMP_Text countdownTitleLabel;
        public TMP_Text countdownMetaLabel;
        public TMP_Text countdownNumberLabel;
        public TMP_Text countdownHintLabel;
        public Image countdownCoverImage;
        public Image countdownCoverGlow;
        public Image countdownRing;
        public Image countdownGlow;
        public Image countdownDifficultyPill;
        public RectTransform countdownNumberRect;
        public RectTransform countdownRingRect;

        [Header("完整结算成绩单")]
        public RectTransform resultContent;
        public Image resultCoverImage;
        public Image resultAccent;
        public Image resultGradeRing;
        public Image resultGradeGlow;
        public TMP_Text resultSongTitle;
        public TMP_Text resultSongArtist;
        public TMP_Text resultMetaLabel;
        public TMP_Text resultGradeLabel;
        public TMP_Text resultScoreLabel;
        public TMP_Text resultRankLabel;
        public TMP_Text resultNewBestLabel;
        public Image[] resultStars;
        public TMP_Text[] resultStatValues;
        public TMP_Text resultMaxComboLabel;
        public TMP_Text resultLeaderboardTitle;
        public GameFlowRow[] resultRows;
        public GameFlowRow resultCurrentRow;
        public Button resultAgainButton;
        public Button resultSongsButton;

        [Header("本地排行榜页面")]
        public TMP_Text leaderboardTitleLabel;
        public TMP_Text leaderboardSubtitleLabel;
        public TMP_Text leaderboardEmptyLabel;
        public Button[] leaderboardTabButtons;
        public Image[] leaderboardTabBackgrounds;
        public TMP_Text[] leaderboardTabLabels;
        public GameFlowRow[] leaderboardRows;
        public TMP_Text leaderboardFooterLabel;
        public Button leaderboardBackButton;

        readonly Dictionary<string, Color> gradeColors = new Dictionary<string, Color>();
        DanceLeaderboard leaderboard;
        DanceGameFlow coreFlow;
        bool initialised;
        float countdownStartedAt;
        float resultStartedAt;
        float danceStartedAt;
        bool waitingForVideoStart;
        float coreStatusHideAfter;
        int lastPauseInputFrame = -1;
        int boardSongIndex;
        Color lastGradeColor = Color.white;

        public GameFlowState State { get; private set; }
        public int SelectedSongIndex { get; private set; }
        public int LeaderboardSongIndex { get { return boardSongIndex; } }
        public bool IsLeaderboardOpen { get; private set; }
        public DanceRunResult LastResult { get; private set; }
        public int LastRank { get; private set; }
        public bool LastWasNewBest { get; private set; }
        public float CountdownRemaining { get; private set; }
        public float DanceElapsed { get { return State == GameFlowState.Dancing ? Time.unscaledTime - danceStartedAt : 0f; } }
        public DanceLeaderboard Leaderboard { get { return leaderboard; } }
        public GameFlowSong CurrentSong { get { return songs != null && songs.Length > 0 ? songs[WrapSong(SelectedSongIndex)] : null; } }

        void Start()
        {
            if (useCoreGameplay && !InitializeCoreMode())
            {
                enabled = false;
                return;
            }

            if (songs == null || songs.Length == 0)
            {
                Debug.LogError("[JustDanceFlow] 没有配置演示曲目，流程无法启动。");
                enabled = false;
                return;
            }

            gradeColors["S"] = new Color(1.00f, 0.84f, 0.34f, 1f);
            gradeColors["A"] = new Color(0.42f, 0.90f, 1.00f, 1f);
            gradeColors["B"] = new Color(0.76f, 0.64f, 1.00f, 1f);
            gradeColors["C"] = new Color(1.00f, 0.47f, 0.58f, 1f);

            leaderboard = new DanceLeaderboard();
            SelectedSongIndex = 0;
            boardSongIndex = 0;
            LastRank = 0;

            // 在流程接管前，先把旧的自动演示停住；真正开始游玩时由 StartManagedRound / BeginManagedTimeline 重置。
            if (starDemo != null) starDemo.enabled = false;
            if (cueDemo != null) cueDemo.enabled = false;
            if (videoBackdrop != null)
            {
                videoBackdrop.startPlayback = false;
                videoBackdrop.inputEnabled = false;
            }

            BindButtons();
            initialised = true;
            EnterLobby();
            Debug.Log("[JustDanceFlow] READY state=Lobby songs=" + songs.Length +
                      " leaderboard=" + leaderboard.FilePath + " countdown=" + countdownSeconds.ToString("F2") +
                      " core=" + useCoreGameplay);
        }

        bool InitializeCoreMode()
        {
            if (coreController == null)
            {
                Debug.LogError("[JustDanceFlow] 真实核心模式缺少 DanceGameController。");
                return false;
            }

            try
            {
                SongCatalog catalog = SongCatalog.LoadFromStreamingAssets();
                coreController.ConfigureSongs(catalog, Application.streamingAssetsPath);
                songs = BuildCoreSongs(catalog);
                if (videoBackdrop != null)
                {
                    videoBackdrop.defaultClip = null;
                    videoBackdrop.loop = false;
                    videoBackdrop.rememberLastFile = false;
                    videoBackdrop.startPlayback = false;
                    videoBackdrop.inputEnabled = false;
                    videoBackdrop.externallyControlled = true;
                    videoBackdrop.PlaybackClicked += OnVideoBackdropClicked;
                    videoBackdrop.PlaybackExitRequested += ExitApplication;
                }
                coreController.SongPlaybackFailed += OnCoreFailure;
                coreController.BackendStartupFailed += OnCoreFailure;
                coreController.PoseHealthChanged += OnCoreHealthChanged;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError("[JustDanceFlow] 正式曲库初始化失败: " + exception.Message);
                return false;
            }
        }

        GameFlowSong[] BuildCoreSongs(SongCatalog catalog)
        {
            GameFlowSong[] templates = songs;
            GameFlowSong[] result = new GameFlowSong[catalog.Songs.Count];

            for (int i = 0; i < catalog.Songs.Count; i++)
            {
                SongDefinition definition = catalog.Songs[i];
                GameFlowSong template = templates != null && templates.Length > 0
                    ? templates[i % templates.Length]
                    : new GameFlowSong();
                string chartPath = SongCatalog.ResolveAssetPath(
                    Application.streamingAssetsPath,
                    definition.ChartRelativePath);
                IReadOnlyList<PoseFrame> frames = PoseChartLoader.Load(chartPath);
                double durationMs = frames[frames.Count - 1].CaptureTimeMs;
                TimeSpan duration = TimeSpan.FromMilliseconds(durationMs);
                result[i] = new GameFlowSong
                {
                    id = definition.SongId,
                    title = definition.DisplayName,
                    artist = "标准动作谱面",
                    difficulty = definition.Difficulty,
                    bpm = "LIVE",
                    durationLabel = (int)duration.TotalMinutes + ":" + duration.Seconds.ToString("00"),
                    primaryColor = template.primaryColor,
                    secondaryColor = template.secondaryColor
                };
            }

            return result;
        }

        public static CoachCueChart ToCueChart(
            IReadOnlyList<PoseFrame> frames,
            double sampleIntervalMs,
            float aspect)
        {
            if (frames == null) throw new ArgumentNullException(nameof(frames));
            if (frames.Count == 0) throw new ArgumentException("At least one frame is required.", nameof(frames));
            if (sampleIntervalMs <= 0.0) throw new ArgumentOutOfRangeException(nameof(sampleIntervalMs));

            List<CoachKeyframe> keyframes = new List<CoachKeyframe>();
            double lastTimeMs = frames[frames.Count - 1].CaptureTimeMs;

            for (double timeMs = 0.0; timeMs <= lastTimeMs; timeMs += sampleIntervalMs)
            {
                PoseFrame nearest = frames[0];

                for (int i = 1; i < frames.Count; i++)
                {
                    if (Math.Abs(frames[i].CaptureTimeMs - timeMs) >=
                        Math.Abs(nearest.CaptureTimeMs - timeMs)) break;
                    nearest = frames[i];
                }

                bool hasReliableJoint = false;
                foreach (PoseJoint joint in nearest.Joints)
                    if (joint.Confidence >= 0.5f) hasReliableJoint = true;
                if (!hasReliableJoint) continue;

                Joint[] joints = new Joint[PoseFrame.JointCount];
                for (int i = 0; i < joints.Length; i++)
                {
                    PoseJoint joint = nearest.Joints[i];
                    joints[i] = new Joint(joint.Position.x, joint.Position.y, joint.Confidence);
                }

                keyframes.Add(new CoachKeyframe
                {
                    time = (float)(nearest.CaptureTimeMs / 1000.0),
                    joints = joints
                });
            }

            return new CoachCueChart { aspect = aspect, keyframes = keyframes.ToArray() };
        }

        public static DanceRunResult ToRunResult(SongResult result, string songTitle)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            int score = Mathf.Clamp(Mathf.RoundToInt(result.Accuracy * 100f), 0, 100);
            return new DanceRunResult
            {
                runId = result.SongId + "_" + result.CompletedAtUtcTicks,
                songId = result.SongId,
                songTitle = songTitle,
                score = score,
                stars = DanceLeaderboard.StarsForScore(score),
                grade = string.IsNullOrEmpty(result.Rank)
                    ? DanceLeaderboard.GradeForScore(score)
                    : result.Rank,
                maxCombo = result.MaxCombo,
                perfectCount = result.PerfectCount,
                goodCount = result.GoodCount,
                okCount = result.OkCount,
                missCount = result.MissCount,
                playedAt = new DateTime(result.CompletedAtUtcTicks, DateTimeKind.Utc)
                    .ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                playedAtTicks = result.CompletedAtUtcTicks,
                demo = false
            };
        }

        public static float CalculateScoreProgress(
            int totalScore,
            double durationMs,
            double judgementIntervalMs)
        {
            if (durationMs <= 0.0 || judgementIntervalMs <= 0.0) return 0f;
            int judgementCount = (int)Math.Floor(durationMs / judgementIntervalMs) + 1;
            return Mathf.Clamp01(totalScore / (float)(judgementCount * 100));
        }

        void BindButtons()
        {
            BindClick(lobbyPrevButton, PreviousSong);
            BindClick(lobbyNextButton, NextSong);
            BindClick(lobbyStartButton, StartSelectedSong);
            BindClick(lobbyLeaderboardButton, OpenLeaderboard);
            BindClick(resultAgainButton, ReplaySelectedSong);
            BindClick(resultSongsButton, BackToLobby);
            BindClick(leaderboardBackButton, CloseLeaderboard);
            BindClick(coreStatusButton, OnCoreStatusAction);
            if (lobbyTrackButtons != null)
            {
                for (int i = 0; i < lobbyTrackButtons.Length; i++)
                {
                    int index = i;
                    BindClick(lobbyTrackButtons[i], () => SelectSong(index));
                }
            }
            if (leaderboardTabButtons != null)
            {
                for (int i = 0; i < leaderboardTabButtons.Length; i++)
                {
                    int index = i;
                    BindClick(leaderboardTabButtons[i], () => SelectLeaderboardSong(index));
                }
            }
        }

        static void BindClick(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null) return;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
        }

        void Update()
        {
            if (!initialised) return;
            float now = Time.unscaledTime;
            if (coreStatusHideAfter > 0f && now >= coreStatusHideAfter)
            {
                coreStatusHideAfter = 0f;
                SetActive(coreStatusRoot, false);
            }
            HandleShortcuts();

            if (State == GameFlowState.Lobby)
            {
                if (!IsLeaderboardOpen) AnimateLobby(now);
            }
            else if (State == GameFlowState.Countdown)
            {
                if (useCoreGameplay)
                {
                    UpdateCoreCountdown();
                    return;
                }

                float elapsed = now - countdownStartedAt;
                float seconds = Mathf.Max(0.5f, countdownSeconds);
                if (elapsed >= seconds)
                {
                    BeginDance();
                }
                else
                {
                    CountdownRemaining = seconds - elapsed;
                    UpdateCountdownVisual(elapsed, seconds);
                }
            }
            else if (State == GameFlowState.Dancing)
            {
                if (useCoreGameplay)
                {
                    UpdateCoreDance(now);
                    return;
                }

                if (waitingForVideoStart && videoBackdrop != null && videoBackdrop.HasPlayableVideo)
                {
                    videoBackdrop.Replay();
                    waitingForVideoStart = false;
                }
                if (starDemo != null && starDemo.IsShowingFinalResult)
                    FinishDance(now);
            }
            else if (State == GameFlowState.Results)
            {
                AnimateResults(now);
            }
        }

        void UpdateCoreCountdown()
        {
            if (coreFlow == null || coreController.CurrentSong == null)
            {
                AbortToLobby();
                return;
            }

            if (coreFlow.State == GameState.Playing)
            {
                BeginDance();
                return;
            }

            float seconds = Mathf.Max(0.5f, countdownSeconds);
            CountdownRemaining = (float)(coreFlow.CountdownRemainingMs / 1000.0);
            UpdateCountdownVisual(seconds - CountdownRemaining, seconds);
            if (coreFlow.State == GameState.WaitingForSong)
                SetText(countdownHintLabel, "等待摄像头与视频就绪");
        }

        void UpdateCoreDance(float now)
        {
            if (coreFlow == null) return;

            if (coreFlow.State == GameState.Completed)
            {
                FinishDance(now);
                return;
            }

            SongVideoPlayer songVideo = coreController.GetComponent<SongVideoPlayer>();
            if (cueStrip != null && songVideo != null)
                cueStrip.SetTime((float)(songVideo.SongTimeMs / 1000.0));
            if (starWidget != null && songVideo != null)
            {
                starWidget.ShowTotalScore(CalculateScoreProgress(
                    coreFlow.Score.TotalScore,
                    songVideo.DurationMs,
                    coreFlow.JudgementIntervalMs));
            }
        }

        void OnVideoBackdropClicked(Vector2 screenPosition)
        {
            if (!useCoreGameplay || State != GameFlowState.Dancing ||
                coreController == null || coreFlow == null ||
                lastPauseInputFrame == Time.frameCount) return;

            PoseDebugOverlay poseOverlay = coreController.GetComponent<PoseDebugOverlay>();
            if (poseOverlay != null && poseOverlay.ContainsScreenPoint(screenPosition)) return;

            lastPauseInputFrame = Time.frameCount;

            if (coreFlow.State == GameState.Paused)
            {
                if (!coreController.PoseHealth.ShouldPause)
                {
                    coreController.ResumeSong();
                    if (videoBackdrop != null) videoBackdrop.SetCorePlaybackAction(true, false);
                }
            }
            else if (coreFlow.State == GameState.Playing)
            {
                coreController.PauseSong();
                if (videoBackdrop != null) videoBackdrop.SetCorePlaybackAction(true, true);
            }
        }

        void HandleShortcuts()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (State == GameFlowState.Lobby)
            {
                if (IsLeaderboardOpen)
                {
                    if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame || kb.bKey.wasPressedThisFrame)
                        CloseLeaderboard();
                    return;
                }
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) PreviousSong();
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) NextSong();
                if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) StartSelectedSong();
            }
            else if (State == GameFlowState.Dancing)
            {
                if (kb.escapeKey.wasPressedThisFrame) AbortToLobby();
                if (useCoreGameplay && coreController != null && coreFlow != null)
                {
                    if (kb.spaceKey.wasPressedThisFrame)
                    {
                        if (coreFlow.State == GameState.Paused) coreController.ResumeSong();
                        else if (coreFlow.State == GameState.Playing) coreController.PauseSong();
                    }
                    if (kb.rKey.wasPressedThisFrame)
                    {
                        coreController.RestartSong();
                        SubscribeCoreFlow(coreController.CurrentSong);
                        EnterCountdown();
                    }
                }
            }
            else if (State == GameFlowState.Results)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) ReplaySelectedSong();
                else if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) BackToLobby();
            }
        }

        public void NextSong()
        {
            SelectSong(SelectedSongIndex + 1);
        }

        public void PreviousSong()
        {
            SelectSong(SelectedSongIndex - 1);
        }

        public void SelectSong(int index)
        {
            if (!initialised || State != GameFlowState.Lobby || IsLeaderboardOpen) return;
            SelectedSongIndex = WrapSong(index);
            ClearSelection();
            RefreshLobby();
        }

        public void StartSelectedSong()
        {
            if (!initialised || State != GameFlowState.Lobby || IsLeaderboardOpen) return;
            if (useCoreGameplay) StartCoreSong();
            else EnterCountdown();
        }

        public void ReplaySelectedSong()
        {
            if (!initialised || State != GameFlowState.Results) return;
            if (useCoreGameplay) StartCoreSong();
            else EnterCountdown();
        }

        void StartCoreSong()
        {
            SetActive(coreStatusRoot, false);
            try
            {
                SubscribeCoreFlow(coreController.StartSong(CurrentSong.id, CorePoseSource));
                EnterCountdown();
            }
            catch (Exception exception)
            {
                OnCoreFailure(exception.Message);
            }
        }

        void SubscribeCoreFlow(DanceGameFlow flow)
        {
            if (coreFlow != null) coreFlow.Judged -= OnCoreJudged;
            coreFlow = flow;
            if (coreFlow != null) coreFlow.Judged += OnCoreJudged;
        }

        void OnCoreJudged(PoseJudgement judgement)
        {
            if (ratingIsland != null) ratingIsland.ShowScore(judgement.Similarity);
        }

        void OnCoreFailure(string message)
        {
            Debug.LogError("[JustDanceFlow] 核心运行失败: " + message);
            if (coreController != null) coreController.ExitToSongSelection();
            SubscribeCoreFlow(null);
            EnterLobby();
            ShowCoreStatus("运行失败\n" + message);
        }

        void OnCoreHealthChanged(PoseHealthStatus status, string message)
        {
            if (status == PoseHealthStatus.FirstFrameTimeout)
                return;

            if (status == PoseHealthStatus.Healthy ||
                status == PoseHealthStatus.WaitingForFirstFrame)
            {
                if (Time.unscaledTime >= coreStatusHideAfter)
                    SetActive(coreStatusRoot, false);
            }
            else
                ShowCoreStatus(message, autoHide: true);
        }

        void ShowCoreStatus(string message, bool autoHide = false)
        {
            if (coreStatusRoot != null) coreStatusRoot.transform.SetAsLastSibling();
            SetActive(coreStatusRoot, true);
            SetText(coreStatusLabel, message);
            coreStatusHideAfter = autoHide ? Time.unscaledTime + 1.0f : 0f;
            bool canResume = coreFlow != null && coreFlow.State == GameState.Paused;
            SetText(coreStatusButtonLabel, canResume ? "继续" : "返回选歌");
        }

        void OnCoreStatusAction()
        {
            if (coreFlow != null && coreFlow.State == GameState.Paused)
            {
                if (coreController.PoseHealth.ShouldPause)
                {
                    SetText(coreStatusLabel, coreController.PoseHealth.Message + "\n等待输入恢复后继续");
                    return;
                }
                coreController.ResumeSong();
            }
            SetActive(coreStatusRoot, false);
        }

        public void BackToLobby()
        {
            if (!initialised) return;
            if (useCoreGameplay && coreController != null) coreController.ExitToSongSelection();
            SubscribeCoreFlow(null);
            EnterLobby();
        }

        public void AbortToLobby()
        {
            if (!initialised || State != GameFlowState.Dancing) return;
            if (useCoreGameplay && coreController != null) coreController.ExitToSongSelection();
            SubscribeCoreFlow(null);
            if (starDemo != null) starDemo.enabled = false;
            if (cueDemo != null) cueDemo.enabled = false;
            PauseVideoIfPlaying();
            Debug.Log("[JustDanceFlow] DANCE_ABORTED song=" + CurrentSong.id);
            EnterLobby();
        }

        public void OpenLeaderboard()
        {
            if (!initialised || State != GameFlowState.Lobby || IsLeaderboardOpen) return;
            IsLeaderboardOpen = true;
            boardSongIndex = SelectedSongIndex;
            SetActive(leaderboardRoot, true);
            RefreshLeaderboard();
            ClearSelection();
        }

        public void CloseLeaderboard()
        {
            if (!IsLeaderboardOpen) return;
            IsLeaderboardOpen = false;
            SetActive(leaderboardRoot, false);
            ClearSelection();
            RefreshLobby();
        }

        public void SelectLeaderboardSong(int index)
        {
            if (!IsLeaderboardOpen) return;
            boardSongIndex = WrapSong(index);
            ClearSelection();
            RefreshLeaderboard();
        }

        void EnterLobby()
        {
            State = GameFlowState.Lobby;
            IsLeaderboardOpen = false;
            waitingForVideoStart = false;
            if (starDemo != null) starDemo.enabled = false;
            if (cueDemo != null) cueDemo.enabled = false;
            if (videoBackdrop != null) videoBackdrop.inputEnabled = false;
            PauseVideoIfPlaying();
            SetVideoControlsVisible(false);
            SetActive(lobbyRoot, true);
            SetActive(countdownRoot, false);
            SetActive(resultRoot, false);
            SetActive(leaderboardRoot, false);
            SetActive(coreStatusRoot, false);
            HideAllHud();
            ClearSelection();
            RefreshLobby();
        }

        void EnterCountdown()
        {
            IsLeaderboardOpen = false;
            State = GameFlowState.Countdown;
            countdownStartedAt = Time.unscaledTime;
            CountdownRemaining = Mathf.Max(0.5f, countdownSeconds);
            if (starDemo != null) starDemo.enabled = false;
            if (cueDemo != null) cueDemo.enabled = false;
            if (videoBackdrop != null) videoBackdrop.inputEnabled = false;
            PauseVideoIfPlaying();
            SetVideoControlsVisible(false);
            SetActive(lobbyRoot, false);
            SetActive(resultRoot, false);
            SetActive(leaderboardRoot, false);
            SetActive(countdownRoot, true);
            SetActive(coreStatusRoot, false);
            HideAllHud();
            PrepareCountdownUi();
            UpdateCountdownVisual(0f, Mathf.Max(0.5f, countdownSeconds));
            ClearSelection();
            Debug.Log("[JustDanceFlow] COUNTDOWN_START song=" + CurrentSong.id + " seconds=" + countdownSeconds.ToString("F2"));
        }

        void PrepareCountdownUi()
        {
            GameFlowSong song = CurrentSong;
            Color primary = song.primaryColor;
            Color secondary = song.secondaryColor;
            SetText(countdownIndexLabel, "曲目 " + (SelectedSongIndex + 1).ToString("00") + " / " + songs.Length.ToString("00"));
            SetText(countdownTitleLabel, song.title);
            SetText(countdownMetaLabel, DifficultyLabel(song.difficulty) + "  ·  " + song.bpm + "  ·  " + song.durationLabel);
            SetText(countdownHintLabel, "准备好  ·  舞台属于你");
            SetText(countdownNumberLabel, Mathf.CeilToInt(Mathf.Max(0.5f, countdownSeconds)).ToString());
            SetSprite(countdownCoverImage, songCovers, SelectedSongIndex);
            if (countdownCoverGlow != null) countdownCoverGlow.color = WithAlpha(primary, 0.24f);
            if (countdownDifficultyPill != null) countdownDifficultyPill.color = WithAlpha(DifficultyColor(song.difficulty), 0.18f);
            if (countdownNumberLabel != null)
            {
                countdownNumberLabel.color = Color.Lerp(primary, Color.white, 0.45f);
                if (countdownNumberRect != null) countdownNumberRect.localScale = Vector3.one;
            }
            if (countdownRing != null) countdownRing.color = WithAlpha(primary, 0.88f);
            if (countdownGlow != null) countdownGlow.color = WithAlpha(primary, 0.24f);
            if (countdownTitleLabel != null) countdownTitleLabel.color = Color.Lerp(primary, Color.white, 0.74f);
        }

        void UpdateCountdownVisual(float elapsed, float seconds)
        {
            GameFlowSong song = CurrentSong;
            int number = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(0.01f, seconds - elapsed)), 1, 99);
            SetText(countdownNumberLabel, number.ToString());
            float p = Mathf.Repeat(elapsed, 1f);
            float pulse = Mathf.Pow(1f - p, 2.2f);
            if (countdownNumberRect != null)
                countdownNumberRect.localScale = Vector3.one * (1f + 0.23f * pulse);
            if (countdownRingRect != null)
                countdownRingRect.localRotation = Quaternion.Euler(0f, 0f, -elapsed * 105f);
            if (countdownRing != null) countdownRing.color = WithAlpha(song.primaryColor, 0.80f + 0.10f * pulse);
            if (countdownGlow != null) countdownGlow.color = WithAlpha(song.primaryColor, 0.18f + 0.10f * pulse);
            if (countdownNumberLabel != null)
                countdownNumberLabel.color = Color.Lerp(song.primaryColor, Color.white, 0.40f + 0.30f * pulse);
        }

        void BeginDance()
        {
            if (State != GameFlowState.Countdown) return;
            State = GameFlowState.Dancing;
            CountdownRemaining = 0f;
            danceStartedAt = Time.unscaledTime;
            SetActive(countdownRoot, false);
            SetActive(lobbyRoot, false);
            SetActive(resultRoot, false);
            SetActive(leaderboardRoot, false);
            ShowDanceHud();

            if (useCoreGameplay)
            {
                if (videoBackdrop != null)
                {
                    videoBackdrop.inputEnabled = false;
                    videoBackdrop.SetCorePlaybackAction(true, false);
                }
                if (starWidget != null) starWidget.ResetForNewRound();
                if (cueStrip != null)
                {
                    VideoPlayer player = videoBackdrop != null
                        ? videoBackdrop.GetComponent<VideoPlayer>()
                        : null;
                    float aspect = player != null && player.height > 0
                        ? player.width / (float)player.height
                        : 0.75f;
                    double cueIntervalMs = cueDemo != null
                        ? cueDemo.cueInterval * 1000.0
                        : coreFlow.JudgementIntervalMs;
                    cueStrip.SetChart(ToCueChart(
                        coreController.CurrentReferenceFrames,
                        cueIntervalMs,
                        aspect));
                    cueStrip.SetTime(0f);
                }
                ClearSelection();
                Debug.Log("[JustDanceFlow] CORE_DANCE_BEGIN song=" + CurrentSong.id);
                return;
            }

            if (videoBackdrop != null)
            {
                videoBackdrop.inputEnabled = true;
                SetVideoControlsVisible(true);
            }

            if (starWidget != null) starWidget.ResetForNewRound();
            if (starDemo != null)
            {
                starDemo.StartManagedRound(CurrentSong.fullScoreDemo, CurrentSong.demoMaxRotation);
                starDemo.enabled = true;
            }
            if (cueDemo != null)
            {
                cueDemo.BeginManagedTimeline();
                cueDemo.enabled = true;
            }
            waitingForVideoStart = videoBackdrop == null || !videoBackdrop.HasPlayableVideo;
            if (!waitingForVideoStart) videoBackdrop.Replay();
            ClearSelection();
            Debug.Log("[JustDanceFlow] DANCE_BEGIN song=" + CurrentSong.id +
                      " duration=" + (starDemo != null ? starDemo.roundDuration.ToString("F2") : "0") +
                      " rotation=" + CurrentSong.demoMaxRotation.ToString("F1") +
                      " fullScoreDemo=" + CurrentSong.fullScoreDemo);
        }

        void FinishDance(float now)
        {
            if (State != GameFlowState.Dancing) return;

            GameFlowSong song = CurrentSong;
            DanceRunResult entry;

            if (useCoreGameplay)
            {
                SongResult coreResult = coreController.LastResult;
                if (coreResult == null) return;
                entry = ToRunResult(coreResult, song.title);
                LastRank = coreController.Leaderboard.Count + 1;
                for (int i = 0; i < coreController.Leaderboard.Count; i++)
                {
                    if (coreController.Leaderboard[i].CompletedAtUtcTicks == coreResult.CompletedAtUtcTicks)
                    {
                        LastRank = i + 1;
                        break;
                    }
                }
                LastWasNewBest = LastRank == 1;
            }
            else
            {
                if (starDemo == null) return;
                float final01 = Mathf.Clamp01(starDemo.LastTotalScore01);
                int score = Mathf.Clamp(Mathf.RoundToInt(final01 * 100f), 0, 100);
                int oldBest = BestScoreForSong(song.id);
                entry = new DanceRunResult
                {
                    runId = Guid.NewGuid().ToString("N"),
                    songId = song.id,
                    songTitle = song.title,
                    score = score,
                    stars = DanceLeaderboard.StarsForScore(score),
                    grade = DanceLeaderboard.GradeForScore(score),
                    maxCombo = starDemo.LastMaxCombo,
                    perfectCount = starDemo.LastPerfectCount,
                    goodCount = starDemo.LastGoodCount,
                    okCount = starDemo.LastOkCount,
                    missCount = starDemo.LastMissCount,
                    playedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                    playedAtTicks = DateTime.Now.Ticks,
                    demo = true
                };
                LastRank = leaderboard.Add(entry);
                LastWasNewBest = entry.score > oldBest;
            }

            LastResult = entry;
            if (starDemo != null) starDemo.enabled = false;
            if (cueDemo != null) cueDemo.enabled = false;
            SetActive(cueBackdrop, false);
            SetActive(cueViewport, false);
            SetActive(starRailRoot, true);
            SetActive(ratingIslandRoot, true);
            if (videoBackdrop != null) videoBackdrop.inputEnabled = false;
            PauseVideoIfPlaying();
            SetVideoControlsVisible(false);

            if (useCoreGameplay)
            {
                float final01 = entry.score / 100f;
                if (starWidget != null)
                {
                    starWidget.ShowTotalScore(final01);
                    starWidget.PlaySettlementEffect();
                }
                if (ratingIsland != null)
                {
                    ratingIsland.ShowScore(final01);
                    ratingIsland.PlaySettlementPulse();
                }
            }

            State = GameFlowState.Results;
            resultStartedAt = now;
            SetActive(lobbyRoot, false);
            SetActive(countdownRoot, false);
            SetActive(leaderboardRoot, false);
            SetActive(resultRoot, true);
            SetActive(coreStatusRoot, false);
            PopulateResults();
            ClearSelection();

            Debug.Log("[JustDanceFlow] RUN_FINAL song=" + song.id + " score=" + entry.score + " stars=" + entry.stars +
                      " grade=" + entry.grade + " perfect=" + entry.perfectCount + " good=" + entry.goodCount +
                      " ok=" + entry.okCount + " miss=" + entry.missCount + " maxCombo=" + entry.maxCombo +
                      " rank=" + LastRank + " newBest=" + LastWasNewBest + " core=" + useCoreGameplay);
        }

        void PopulateResults()
        {
            if (LastResult == null || songs == null || songs.Length == 0) return;
            GameFlowSong song = songs[WrapSong(SelectedSongIndex)];
            DanceRunResult entry = LastResult;
            lastGradeColor = GradeColor(entry.grade);

            SetText(resultSongTitle, song.title);
            SetText(resultSongArtist, song.artist);
            SetText(resultMetaLabel, DifficultyLabel(song.difficulty) + "  ·  " + song.bpm + "  ·  " + song.durationLabel);
            SetText(resultGradeLabel, entry.grade);
            SetText(resultScoreLabel, entry.score.ToString());
            SetText(resultNewBestLabel, "刷新个人最佳");
            SetText(resultRankLabel, "第 " + LastRank + " 名  ·  " + LocalRunsLabel(RunCountForSong(song.id)));
            SetText(resultMaxComboLabel, "最大连击   " + entry.maxCombo);
            SetText(resultLeaderboardTitle, "最高分榜  ·  " + song.title);
            SetActive(resultNewBestLabel != null ? resultNewBestLabel.gameObject : null, LastWasNewBest);

            SetSprite(resultCoverImage, songCovers, SelectedSongIndex);
            if (resultAccent != null) resultAccent.color = song.primaryColor;
            if (resultGradeLabel != null)
                resultGradeLabel.color = Color.Lerp(lastGradeColor, Color.white, 0.42f);
            if (resultGradeRing != null)
            {
                resultGradeRing.color = WithAlpha(lastGradeColor, 0.86f);
                resultGradeRing.rectTransform.localRotation = Quaternion.identity;
            }
            if (resultGradeGlow != null) resultGradeGlow.color = WithAlpha(lastGradeColor, 0.25f);
            if (resultGradeLabel != null) resultGradeLabel.rectTransform.localScale = Vector3.one;

            if (resultStars != null)
            {
                for (int i = 0; i < resultStars.Length; i++)
                {
                    Image star = resultStars[i];
                    if (star == null) continue;
                    star.enabled = true;
                    star.color = i < entry.stars ? new Color(1f, 0.86f, 0.40f, 1f) : new Color(1f, 1f, 1f, 0.16f);
                }
            }

            int[] counts = { entry.perfectCount, entry.goodCount, entry.okCount, entry.missCount };
            if (resultStatValues != null)
            {
                for (int i = 0; i < resultStatValues.Length; i++)
                    SetText(resultStatValues[i], i < counts.Length ? counts[i].ToString() : "0");
            }

            Color accent = song.primaryColor;
            List<DanceRunResult> top = GetTopRuns(song.id, 5);
            bool currentInTop = false;
            if (resultRows != null)
            {
                for (int i = 0; i < resultRows.Length; i++)
                {
                    GameFlowRow row = resultRows[i];
                    if (row == null || row.root == null) continue;
                    if (i < top.Count)
                    {
                        bool highlight = top[i].runId == entry.runId;
                        if (highlight) currentInTop = true;
                        FillRow(row, i + 1, top[i], highlight, accent, false);
                    }
                    else
                    {
                        row.root.SetActive(false);
                    }
                }
            }
            if (resultCurrentRow != null && resultCurrentRow.root != null)
            {
                bool showCurrent = !currentInTop;
                resultCurrentRow.root.SetActive(showCurrent);
                if (showCurrent) FillRow(resultCurrentRow, LastRank, entry, true, accent, false);
            }
        }

        void RefreshLobby()
        {
            if (songs == null || songs.Length == 0) return;
            SelectedSongIndex = WrapSong(SelectedSongIndex);
            GameFlowSong song = songs[SelectedSongIndex];
            Color primary = song.primaryColor;
            Color secondary = song.secondaryColor;

            SetText(lobbyIndexLabel, "曲目 " + (SelectedSongIndex + 1).ToString("00") + " / " + songs.Length.ToString("00"));
            SetText(lobbyTitleLabel, song.title);
            SetText(lobbyArtistLabel, song.artist);
            SetText(lobbyDifficultyLabel, DifficultyLabel(song.difficulty));
            SetText(lobbyMetaLabel, song.bpm + "  ·  " + song.durationLabel);
            SetSprite(lobbyCoverImage, songCovers, SelectedSongIndex);
            if (lobbyCoverImage != null) lobbyCoverImage.color = Color.white;
            if (lobbyDifficultyPill != null)
            {
                Color dc = DifficultyColor(song.difficulty);
                lobbyDifficultyPill.color = WithAlpha(dc, 0.20f);
                if (lobbyDifficultyLabel != null) lobbyDifficultyLabel.color = dc;
            }
            if (lobbyHeroOutline != null) lobbyHeroOutline.color = WithAlpha(primary, 0.68f);
            if (lobbyHeroGlow != null) lobbyHeroGlow.color = WithAlpha(primary, 0.16f);
            if (lobbyCoverGlow != null) lobbyCoverGlow.color = WithAlpha(primary, 0.22f);

            int best = leaderboard != null ? BestScoreForSong(song.id) : -1;
            int bestStars = best >= 0 ? DanceLeaderboard.StarsForScore(best) : 0;
            SetText(lobbyBestScoreLabel, best >= 0 ? best.ToString() : "--");
            SetText(lobbyBestMetaLabel, best >= 0
                ? "评级 " + DanceLeaderboard.GradeForScore(best) + "  ·  " + LocalRunsLabel(RunCountForSong(song.id))
                : "暂无本地成绩");
            if (lobbyBestStars != null)
            {
                for (int i = 0; i < lobbyBestStars.Length; i++)
                {
                    if (lobbyBestStars[i] == null) continue;
                    lobbyBestStars[i].color = i < bestStars ? new Color(1f, 0.86f, 0.40f, 1f) : new Color(1f, 1f, 1f, 0.16f);
                }
            }

            if (lobbyTrackButtons == null) return;
            for (int i = 0; i < lobbyTrackButtons.Length && i < songs.Length; i++)
            {
                GameFlowSong item = songs[i];
                int itemBest = leaderboard != null ? BestScoreForSong(item.id) : -1;
                if (lobbyTrackTitles != null && i < lobbyTrackTitles.Length)
                    SetText(lobbyTrackTitles[i], item.title);
                if (lobbyTrackDifficultyLabels != null && i < lobbyTrackDifficultyLabels.Length)
                {
                    SetText(lobbyTrackDifficultyLabels[i], DifficultyLabel(item.difficulty));
                    if (lobbyTrackDifficultyLabels[i] != null) lobbyTrackDifficultyLabels[i].color = DifficultyColor(item.difficulty);
                }
                if (lobbyTrackBestLabels != null && i < lobbyTrackBestLabels.Length)
                    SetText(lobbyTrackBestLabels[i], itemBest >= 0 ? "最佳 " + itemBest : "最佳 --");

                bool selected = i == SelectedSongIndex;
                Color normal = selected ? Color.Lerp(new Color(0.055f, 0.080f, 0.15f, 1f), primary, 0.22f)
                                        : new Color(0.035f, 0.050f, 0.095f, 1f);
                normal.a = 1f;
                Color highlighted = Color.Lerp(normal, Color.white, 0.12f);
                highlighted.a = 1f;
                Color pressed = Color.Lerp(normal, Color.black, 0.22f);
                pressed.a = 1f;
                ApplyButtonColors(lobbyTrackButtons[i], normal, highlighted, pressed);
                if (lobbyTrackOutlines != null && i < lobbyTrackOutlines.Length && lobbyTrackOutlines[i] != null)
                    lobbyTrackOutlines[i].color = selected ? WithAlpha(primary, 0.95f) : new Color(1f, 1f, 1f, 0.12f);
            }
            for (int i = songs.Length; i < lobbyTrackButtons.Length; i++)
                if (lobbyTrackButtons[i] != null) lobbyTrackButtons[i].gameObject.SetActive(false);
        }

        void RefreshLeaderboard()
        {
            if (songs == null || songs.Length == 0) return;
            boardSongIndex = WrapSong(boardSongIndex);
            GameFlowSong song = songs[boardSongIndex];
            SetText(leaderboardTitleLabel, "荣耀殿堂");
            SetText(leaderboardSubtitleLabel, "前五名  ·  " + song.title + "  ·  " + DifficultyLabel(song.difficulty));
            SetText(leaderboardEmptyLabel, "暂无成绩\n来创造第一条记录吧");
            SetText(leaderboardFooterLabel, "每首保留前五  ·  成绩保存在本机");

            if (leaderboardTabButtons != null)
            {
                for (int i = 0; i < leaderboardTabButtons.Length && i < songs.Length; i++)
                {
                    GameFlowSong item = songs[i];
                    bool selected = i == boardSongIndex;
                    if (leaderboardTabLabels != null && i < leaderboardTabLabels.Length)
                        SetText(leaderboardTabLabels[i], item.title);
                    Color primary = item.primaryColor;
                    Color normal = selected ? Color.Lerp(new Color(0.065f, 0.090f, 0.17f, 1f), primary, 0.30f)
                                            : new Color(0.045f, 0.062f, 0.12f, 1f);
                    normal.a = 0.98f;
                    Color highlighted = Color.Lerp(normal, Color.white, 0.10f);
                    highlighted.a = 1f;
                    Color pressed = Color.Lerp(normal, Color.black, 0.20f);
                    pressed.a = 1f;
                    ApplyButtonColors(leaderboardTabButtons[i], normal, highlighted, pressed);
                    if (leaderboardTabBackgrounds != null && i < leaderboardTabBackgrounds.Length && leaderboardTabBackgrounds[i] != null)
                        leaderboardTabBackgrounds[i].color = selected ? WithAlpha(primary, 0.22f) : new Color(1f, 1f, 1f, 0.04f);
                }
                for (int i = songs.Length; i < leaderboardTabButtons.Length; i++)
                    if (leaderboardTabButtons[i] != null) leaderboardTabButtons[i].gameObject.SetActive(false);
            }

            List<DanceRunResult> top = leaderboard != null ? GetTopRuns(song.id, 5) : new List<DanceRunResult>();
            SetActive(leaderboardEmptyLabel != null ? leaderboardEmptyLabel.gameObject : null, top.Count == 0);
            if (leaderboardRows != null)
            {
                for (int i = 0; i < leaderboardRows.Length; i++)
                {
                    GameFlowRow row = leaderboardRows[i];
                    if (row == null || row.root == null) continue;
                    if (i < top.Count)
                        FillRow(row, i + 1, top[i], i == 0, song.primaryColor, true);
                    else
                        row.root.SetActive(false);
                }
            }
        }

        List<DanceRunResult> GetTopRuns(string songId, int maxCount)
        {
            if (!useCoreGameplay)
                return leaderboard != null
                    ? leaderboard.GetTop(songId, maxCount)
                    : new List<DanceRunResult>();

            IReadOnlyList<SongResult> coreResults = coreController.LoadLeaderboard(songId);
            List<DanceRunResult> result = new List<DanceRunResult>();
            for (int i = 0; i < coreResults.Count && i < maxCount; i++)
                result.Add(ToRunResult(coreResults[i], songTitle: null));
            return result;
        }

        int BestScoreForSong(string songId)
        {
            List<DanceRunResult> top = GetTopRuns(songId, 1);
            return top.Count > 0 ? top[0].score : -1;
        }

        int RunCountForSong(string songId)
        {
            return useCoreGameplay && coreController != null
                ? coreController.LoadLeaderboard(songId).Count
                : leaderboard != null ? leaderboard.CountForSong(songId) : 0;
        }

        void FillRow(GameFlowRow row, int rank, DanceRunResult entry, bool highlight, Color accent, bool boardStyle)
        {
            if (row == null || row.root == null || entry == null) return;
            row.root.SetActive(true);
            Color normal = new Color(0.050f, 0.070f, 0.135f, 0.96f);
            if (row.background != null)
                row.background.color = highlight ? Color.Lerp(normal, accent, 0.27f) : normal;
            if (row.accent != null)
            {
                row.accent.enabled = highlight;
                row.accent.color = WithAlpha(accent, 0.96f);
            }
            if (row.rankText != null)
            {
                row.rankText.text = "#" + rank;
                row.rankText.color = highlight ? Color.Lerp(accent, Color.white, 0.25f) : new Color(0.62f, 0.73f, 0.90f, 1f);
            }
            if (row.scoreText != null)
            {
                row.scoreText.text = entry.score.ToString();
                row.scoreText.color = entry.score >= 90
                    ? new Color(1f, 0.86f, 0.42f, 1f)
                    : new Color(0.93f, 0.96f, 1f, 1f);
            }
            if (row.metaText != null)
            {
                string stamp = entry.playedAt ?? "";
                if (!boardStyle && stamp.Length >= 16) stamp = stamp.Substring(11, 5); // 结算页榜单是当轮记录，只显示时分，保持一行
                row.metaText.text = boardStyle
                    ? entry.grade + "  ·  最大连击 " + entry.maxCombo + "\n" + entry.playedAt + (entry.demo ? "  ·  演示成绩" : "")
                    : entry.grade + "  ·  连击 " + entry.maxCombo + "  ·  " + stamp;
                row.metaText.color = new Color(0.66f, 0.76f, 0.90f, 1f);
            }
        }

        static string LocalRunsLabel(int count)
        {
            return "本地 " + count + " 次";
        }

        static string DifficultyLabel(string difficulty)
        {
            switch ((difficulty ?? "").ToUpperInvariant())
            {
                case "EASY": return "简单";
                case "NORMAL": return "普通";
                case "HARD": return "困难";
                default: return difficulty ?? "";
            }
        }

        void AnimateLobby(float now)
        {
            GameFlowSong song = CurrentSong;
            if (song == null) return;
            float wave = 0.5f + 0.5f * Mathf.Sin(now * 1.55f);
            if (lobbyHeroGlow != null)
                lobbyHeroGlow.color = WithAlpha(song.primaryColor, 0.12f + 0.08f * wave);
            if (lobbyCoverGlow != null)
                lobbyCoverGlow.color = WithAlpha(song.primaryColor, 0.16f + 0.09f * wave);
            if (lobbyCoverImage != null)
                lobbyCoverImage.rectTransform.localScale = Vector3.one * (1f + 0.010f * wave);
        }

        void AnimateResults(float now)
        {
            float age = now - resultStartedAt;
            float t = Mathf.Clamp01(age / 0.38f);
            float scale = Mathf.Lerp(0.62f, 1f, EaseOutBack(t));
            if (resultGradeLabel != null) resultGradeLabel.rectTransform.localScale = Vector3.one * scale;
            if (resultGradeRing != null)
            {
                resultGradeRing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -age * 14f);
                resultGradeRing.color = WithAlpha(lastGradeColor, 0.74f + 0.12f * (0.5f + 0.5f * Mathf.Sin(age * 2.7f)));
            }
            if (resultGradeGlow != null)
                resultGradeGlow.color = WithAlpha(lastGradeColor, 0.20f + 0.09f * (0.5f + 0.5f * Mathf.Sin(age * 2.7f)));
        }

        void OnDestroy()
        {
            if (coreController != null)
            {
                coreController.SongPlaybackFailed -= OnCoreFailure;
                coreController.BackendStartupFailed -= OnCoreFailure;
                coreController.PoseHealthChanged -= OnCoreHealthChanged;
            }
            if (videoBackdrop != null)
            {
                videoBackdrop.PlaybackClicked -= OnVideoBackdropClicked;
                videoBackdrop.PlaybackExitRequested -= ExitApplication;
            }
            SubscribeCoreFlow(null);
        }

        void ExitApplication()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void PauseVideoIfPlaying()
        {
            if (useCoreGameplay) return;
            if (videoBackdrop != null && videoBackdrop.HasPlayableVideo && !videoBackdrop.IsPaused)
                videoBackdrop.TogglePause();
        }

        void SetVideoControlsVisible(bool visible)
        {
            if (videoBackdrop == null) return;
            if (!visible)
            {
                videoBackdrop.SetCorePlaybackAction(false, false);
                if (videoBackdrop.statusBadge != null)
                    videoBackdrop.statusBadge.SetActive(false);
            }
        }

        void ShowDanceHud()
        {
            SetActive(cueBackdrop, true);
            SetActive(cueViewport, true);
            SetActive(starRailRoot, true);
            SetActive(ratingIslandRoot, true);
        }

        void HideAllHud()
        {
            SetActive(cueBackdrop, false);
            SetActive(cueViewport, false);
            SetActive(starRailRoot, false);
            SetActive(ratingIslandRoot, false);
        }

        int WrapSong(int index)
        {
            int count = songs != null ? songs.Length : 0;
            if (count <= 0) return 0;
            return ((index % count) + count) % count;
        }

        Color GradeColor(string grade)
        {
            Color color;
            return grade != null && gradeColors.TryGetValue(grade, out color) ? color : Color.white;
        }

        static Color DifficultyColor(string difficulty)
        {
            string d = (difficulty ?? "").ToUpperInvariant();
            if (d == "EASY") return new Color(0.74f, 1f, 0.43f, 1f);
            if (d == "HARD") return new Color(1f, 0.43f, 0.69f, 1f);
            return new Color(0.34f, 0.91f, 1f, 1f);
        }

        static Color WithAlpha(Color color, float alpha)
        {
            color.a = Mathf.Clamp01(alpha);
            return color;
        }

        static void SetText(TMP_Text label, string text)
        {
            if (label != null) label.text = text ?? "";
        }

        static void SetSprite(Image image, Sprite[] sprites, int index)
        {
            if (image == null || sprites == null || index < 0 || index >= sprites.Length) return;
            image.sprite = sprites[index];
        }

        static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        static void ApplyButtonColors(Button button, Color normal, Color highlighted, Color pressed)
        {
            if (button == null) return;
            ColorBlock colors = button.colors;
            colors.normalColor = normal;
            colors.highlightedColor = highlighted;
            colors.pressedColor = pressed;
            colors.selectedColor = normal;
            colors.disabledColor = new Color(normal.r, normal.g, normal.b, 0.35f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            if (button.targetGraphic != null) button.targetGraphic.canvasRenderer.SetColor(normal);
        }

        static void ClearSelection()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
