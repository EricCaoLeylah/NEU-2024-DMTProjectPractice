/*
 * DanceVision 整体游戏联合测试脚本
 *
 * 功能：
 * 1. 自动加载真实舞蹈歌曲
 * 2. 启动Python视觉后端
 * 3. 接收实时人体识别数据
 * 4. 显示真实舞蹈视频
 * 5. 显示评分、连击及动作相似度
 * 6. 支持暂停、继续及重新开始
 *
 * 仅用于开发调试。
 * 复用现有DanceGameController及评分系统。
 */

using System;
using UnityEngine;
using UnityEngine.Video;
using Dance.Gameplay;

namespace Dance.Gameplay.Development
{
    [RequireComponent(typeof(DanceGameController))]
    [RequireComponent(typeof(SongVideoPlayer))]
    [RequireComponent(typeof(VideoPlayer))]
    public sealed class VisionGameplayTest : MonoBehaviour
    {
        // ====================================================
        // Inspector配置
        // ====================================================

        [Header("Song Settings")]

        [SerializeField]
        private string songId = "dance_01";

        [SerializeField]
        private bool autoStart = true;

        [Header("Display Settings")]

        [SerializeField]
        private bool showVideo = true;

        [SerializeField]
        private bool showDebugPanel = true;

        // ====================================================
        // 组件引用
        // ====================================================

        private DanceGameController controller;

        private SongVideoPlayer songVideoPlayer;

        private VideoPlayer videoPlayer;

        private DanceGameFlow currentFlow;

        // ====================================================
        // 实时评分数据
        // ====================================================

        private string currentGrade = "--";

        private float currentSimilarity = 0f;

        private int currentCombo = 0;

        private int currentScore = 0;

        private int judgementCount = 0;

        private double lastJudgementTime = 0.0;

        // ====================================================
        // 程序状态
        // ====================================================

        private string statusMessage = "Initializing";

        private string errorMessage = "";

        private bool paused = false;

        private bool initialized = false;

        // UI文字样式
        private GUIStyle titleStyle;

        private GUIStyle normalStyle;

        private GUIStyle gradeStyle;

        private GUIStyle errorStyle;


        // ====================================================
        // 初始化
        // ====================================================

        private void Awake()
        {
            controller = GetComponent<DanceGameController>();

            songVideoPlayer = GetComponent<SongVideoPlayer>();

            videoPlayer = GetComponent<VideoPlayer>();

            // 使用代码控制播放
            videoPlayer.playOnAwake = false;

            videoPlayer.isLooping = false;

            // 通过脚本获取视频纹理
            videoPlayer.renderMode = VideoRenderMode.APIOnly;

            // 视频直接输出音频
            videoPlayer.audioOutputMode =
                VideoAudioOutputMode.Direct;

            // 监听控制器错误
            controller.SongPlaybackFailed +=
                OnSongPlaybackFailed;

            controller.BackendStartupFailed +=
                OnBackendStartupFailed;

            // 监听视频准备完成
            videoPlayer.prepareCompleted +=
                OnVideoPrepared;

            videoPlayer.errorReceived +=
                OnVideoError;

            initialized = true;
        }


        // ====================================================
        // 启动测试
        // ====================================================

        private void Start()
        {
            Debug.Log(
                "[VisionGameplayTest] 联合测试场景启动"
            );

            Debug.Log(
                "[VisionGameplayTest] StreamingAssets路径：" +
                Application.streamingAssetsPath
            );

            if (autoStart)
            {
                StartGame();
            }
        }


        // ====================================================
        // 开始游戏
        // ====================================================

        private void StartGame()
        {
            if (!initialized)
            {
                return;
            }

            try
            {
                ResetDisplay();

                statusMessage = "Loading song";

                Debug.Log(
                    "[VisionGameplayTest] 正在加载歌曲：" +
                    songId
                );

                // 调用队友B已经编写的游戏控制器
                // 自动加载歌曲目录及标准动作JSON
                // 自动启动Python后端及UDP接收
                DanceGameFlow flow =
                    controller.StartSong(songId);

                BindFlow(flow);

                statusMessage = "Countdown";

                Debug.Log(
                    "[VisionGameplayTest] 歌曲加载成功"
                );

                Debug.Log(
                    "[VisionGameplayTest] 视频路径：" +
                    controller.CurrentVideoRelativePath
                );

                Debug.Log(
                    "[VisionGameplayTest] 游戏流程已启动"
                );
            }
            catch (Exception exception)
            {
                statusMessage = "Start failed";

                errorMessage = exception.Message;

                Debug.LogError(
                    "[VisionGameplayTest] 游戏启动失败：\n" +
                    exception
                );
            }
        }


        // ====================================================
        // 绑定游戏流程事件
        // ====================================================

        private void BindFlow(DanceGameFlow flow)
        {
            UnbindFlow();

            currentFlow = flow;

            if (currentFlow != null)
            {
                currentFlow.Judged += OnJudged;
            }
        }


        private void UnbindFlow()
        {
            if (currentFlow != null)
            {
                currentFlow.Judged -= OnJudged;
            }

            currentFlow = null;
        }


        // ====================================================
        // 接收实时评分结果
        // ====================================================

        private void OnJudged(PoseJudgement judgement)
        {
            if (judgement == null)
            {
                return;
            }

            judgementCount++;

            currentGrade =
                judgement.Grade.ToString();

            currentSimilarity =
                judgement.Similarity;

            currentCombo =
                judgement.Combo;

            currentScore =
                judgement.TotalScore;

            lastJudgementTime =
                judgement.SongTimeMs;

            Debug.Log(
                $"[实时评分] " +
                $"时间：{lastJudgementTime:F0}ms | " +
                $"相似度：{currentSimilarity:F3} | " +
                $"评价：{currentGrade} | " +
                $"连击：{currentCombo} | " +
                $"总分：{currentScore}"
            );
        }


        // ====================================================
        // 视频事件
        // ====================================================

        private void OnVideoPrepared(VideoPlayer source)
        {
            Debug.Log(
                "[VisionGameplayTest] 视频准备完成"
            );

            Debug.Log(
                $"[视频参数] " +
                $"分辨率：{source.width} x {source.height} | " +
                $"帧率：{source.frameRate:F2} | " +
                $"时长：{source.length:F3}秒"
            );
        }


        private void OnVideoError(
            VideoPlayer source,
            string message
        )
        {
            errorMessage = message;

            statusMessage = "Video error";

            Debug.LogError(
                "[VisionGameplayTest] 视频错误：" +
                message
            );
        }


        private void OnSongPlaybackFailed(string message)
        {
            errorMessage = message;

            statusMessage = "Playback failed";

            Debug.LogError(
                "[VisionGameplayTest] 歌曲播放失败：" +
                message
            );
        }


        private void OnBackendStartupFailed(string message)
        {
            errorMessage = message;

            statusMessage = "Python startup failed";

            Debug.LogError(
                "[VisionGameplayTest] Python启动失败：" +
                message
            );
        }


        // ====================================================
        // 暂停与继续
        // ====================================================

        private void TogglePause()
        {
            if (currentFlow == null)
            {
                return;
            }

            try
            {
                if (paused)
                {
                    controller.ResumeSong();

                    paused = false;

                    Debug.Log(
                        "[VisionGameplayTest] 游戏继续"
                    );
                }
                else
                {
                    if (currentFlow.State != GameState.Playing)
                    {
                        return;
                    }

                    controller.PauseSong();

                    paused = true;

                    Debug.Log(
                        "[VisionGameplayTest] 游戏暂停"
                    );
                }
            }
            catch (Exception exception)
            {
                errorMessage = exception.Message;

                Debug.LogError(exception);
            }
        }


        // ====================================================
        // 重新开始
        // ====================================================

        private void RestartGame()
        {
            if (currentFlow == null)
            {
                StartGame();
                return;
            }

            try
            {
                UnbindFlow();

                ResetDisplay();

                controller.RestartSong();

                BindFlow(controller.CurrentSong);

                statusMessage = "Restarting";

                Debug.Log(
                    "[VisionGameplayTest] 重新开始游戏"
                );
            }
            catch (Exception exception)
            {
                errorMessage = exception.Message;

                statusMessage = "Restart failed";

                Debug.LogError(exception);
            }
        }


        // ====================================================
        // 重置显示数据
        // ====================================================

        private void ResetDisplay()
        {
            currentGrade = "--";

            currentSimilarity = 0f;

            currentCombo = 0;

            currentScore = 0;

            judgementCount = 0;

            lastJudgementTime = 0.0;

            paused = false;

            errorMessage = "";
        }


        // ====================================================
        // 实时更新游戏状态
        // 游戏时间和评分由DanceGameController负责
        // 本脚本不重复调用Tick
        // ====================================================

        private void Update()
        {
            if (currentFlow == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(errorMessage))
            {
                return;
            }

            statusMessage = currentFlow.State.ToString();
        }


        // ====================================================
        // 初始化调试文字样式
        // ====================================================

        private void InitializeStyles()
        {
            if (titleStyle != null)
            {
                return;
            }

            titleStyle = new GUIStyle(GUI.skin.label);

            titleStyle.fontSize = 22;

            titleStyle.fontStyle = FontStyle.Bold;

            titleStyle.normal.textColor = Color.cyan;


            normalStyle = new GUIStyle(GUI.skin.label);

            normalStyle.fontSize = 17;

            normalStyle.normal.textColor = Color.white;


            gradeStyle = new GUIStyle(GUI.skin.label);

            gradeStyle.fontSize = 32;

            gradeStyle.fontStyle = FontStyle.Bold;

            gradeStyle.normal.textColor = Color.green;


            errorStyle = new GUIStyle(GUI.skin.label);

            errorStyle.fontSize = 16;

            errorStyle.wordWrap = true;

            errorStyle.normal.textColor =
                new Color(1f, 0.35f, 0.35f);
        }


        // ====================================================
        // 绘制视频
        // ====================================================

        private void DrawVideo()
        {
            if (!showVideo)
            {
                return;
            }

            if (videoPlayer == null ||
                videoPlayer.texture == null)
            {
                return;
            }

            // 按3:4比例显示舞蹈视频
            float videoHeight = Screen.height;

            float videoWidth =
                videoHeight * 3f / 4f;

            // 窗口过窄时按宽度适配
            if (videoWidth > Screen.width)
            {
                videoWidth = Screen.width;

                videoHeight =
                    videoWidth * 4f / 3f;
            }

            float x =
                (Screen.width - videoWidth) / 2f;

            float y =
                (Screen.height - videoHeight) / 2f;

            Rect videoRect = new Rect(
                x,
                y,
                videoWidth,
                videoHeight
            );

            GUI.DrawTexture(
                videoRect,
                videoPlayer.texture,
                ScaleMode.ScaleToFit,
                false
            );
        }


        // ====================================================
        // 根据动作评价设置颜色
        // ====================================================

        private Color GetGradeColor()
        {
            switch (currentGrade.ToUpperInvariant())
            {
                case "PERFECT":
                    return Color.yellow;

                case "GOOD":
                    return Color.green;

                case "OK":
                    return Color.cyan;

                case "MISS":
                    return Color.red;

                default:
                    return Color.white;
            }
        }


        // ====================================================
        // 格式化时间
        // ====================================================

        private string FormatTime(double milliseconds)
        {
            if (double.IsNaN(milliseconds) ||
                double.IsInfinity(milliseconds) ||
                milliseconds < 0)
            {
                return "--:--";
            }

            int totalSeconds =
                (int)(milliseconds / 1000.0);

            int minutes = totalSeconds / 60;

            int seconds = totalSeconds % 60;

            return $"{minutes:00}:{seconds:00}";
        }


        // ====================================================
        // 绘制左侧调试面板
        // ====================================================

        private void DrawDebugPanel()
        {
            if (!showDebugPanel)
            {
                return;
            }

            Rect panelRect = new Rect(
                15,
                15,
                310,
                385
            );

            Color previousColor = GUI.color;

            GUI.color = new Color(
                0.03f,
                0.04f,
                0.08f,
                0.88f
            );

            GUI.DrawTexture(
                panelRect,
                Texture2D.whiteTexture
            );

            GUI.color = previousColor;

            GUILayout.BeginArea(
                new Rect(30, 25, 280, 365)
            );

            GUILayout.Label(
                "DanceVision Test",
                titleStyle
            );

            GUILayout.Space(8);

            GUILayout.Label(
                "Song: " + songId,
                normalStyle
            );

            GUILayout.Label(
                "State: " + statusMessage,
                normalStyle
            );

            double songTime =
                songVideoPlayer.SongTimeMs;

            double duration =
                songVideoPlayer.DurationMs;

            GUILayout.Label(
                "Time: " +
                FormatTime(songTime) +
                " / " +
                FormatTime(duration),
                normalStyle
            );

            GUILayout.Space(5);

            gradeStyle.normal.textColor =
                GetGradeColor();

            GUILayout.Label(
                currentGrade,
                gradeStyle
            );

            GUILayout.Label(
                $"Similarity: {currentSimilarity * 100f:F1}%",
                normalStyle
            );

            GUILayout.Label(
                $"Score: {currentScore}",
                normalStyle
            );

            GUILayout.Label(
                $"Combo: {currentCombo}",
                normalStyle
            );

            GUILayout.Label(
                $"Judgements: {judgementCount}",
                normalStyle
            );

            GUILayout.Space(10);

            GUILayout.BeginHorizontal();

            if (GUILayout.Button(
                paused ? "Resume" : "Pause",
                GUILayout.Height(32)
            ))
            {
                TogglePause();
            }

            if (GUILayout.Button(
                "Restart",
                GUILayout.Height(32)
            ))
            {
                RestartGame();
            }

            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }


        // ====================================================
        // 绘制歌曲进度条
        // ====================================================

        private void DrawProgressBar()
        {
            if (!videoPlayer.isPrepared ||
                videoPlayer.length <= 0)
            {
                return;
            }

            float progress = Mathf.Clamp01(
                (float)(
                    videoPlayer.time
                    / videoPlayer.length
                )
            );

            float barWidth =
                Screen.width * 0.8f;

            float barHeight = 8f;

            float startX =
                (Screen.width - barWidth) / 2f;

            float startY =
                Screen.height - 25f;

            Color previousColor = GUI.color;

            GUI.color = new Color(
                0f, 0f, 0f, 0.65f
            );

            GUI.DrawTexture(
                new Rect(
                    startX,
                    startY,
                    barWidth,
                    barHeight
                ),
                Texture2D.whiteTexture
            );

            GUI.color = Color.cyan;

            GUI.DrawTexture(
                new Rect(
                    startX,
                    startY,
                    barWidth * progress,
                    barHeight
                ),
                Texture2D.whiteTexture
            );

            GUI.color = previousColor;
        }


        // ====================================================
        // 错误信息显示
        // ====================================================

        private void DrawError()
        {
            if (string.IsNullOrEmpty(errorMessage))
            {
                return;
            }

            GUI.Box(
                new Rect(
                    15,
                    410,
                    Mathf.Min(Screen.width - 30, 700),
                    120
                ),
                ""
            );

            GUI.Label(
                new Rect(
                    25,
                    420,
                    Mathf.Min(Screen.width - 50, 680),
                    100
                ),
                errorMessage,
                errorStyle
            );
        }


        // ====================================================
        // Unity即时调试界面
        // ====================================================

        private void OnGUI()
        {
            if (!initialized)
            {
                return;
            }

            InitializeStyles();

            int previousDepth = GUI.depth;

            // 让视频位于调试骨骼的后方
            GUI.depth = 10;

            DrawVideo();

            GUI.depth = 5;

            DrawDebugPanel();

            DrawProgressBar();

            DrawError();

            GUI.depth = previousDepth;
        }


        // ====================================================
        // 资源清理
        // ====================================================

        private void OnDestroy()
        {
            UnbindFlow();

            if (controller != null)
            {
                controller.SongPlaybackFailed -=
                    OnSongPlaybackFailed;

                controller.BackendStartupFailed -=
                    OnBackendStartupFailed;
            }

            if (videoPlayer != null)
            {
                videoPlayer.prepareCompleted -=
                    OnVideoPrepared;

                videoPlayer.errorReceived -=
                    OnVideoError;
            }
        }
    }
}