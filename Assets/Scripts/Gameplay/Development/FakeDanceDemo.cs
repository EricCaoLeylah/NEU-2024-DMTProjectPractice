using System;
using System.Collections.Generic;
using Dance.Contracts;
using Dance.Input;
using Dance.Scoring;
using UnityEngine;

namespace Dance.Gameplay.Development
{
    public sealed class FakeDanceDemo : MonoBehaviour
    {
        [SerializeField] private bool _playOnStart = true;
        [SerializeField] private string _songId = "fake_core_demo";
        [SerializeField] private double _countdownMs = 3000.0;
        [SerializeField] private double _durationMs = 4000.0;
        [SerializeField] private double _judgementIntervalMs = 500.0;
        [SerializeField] private double _framesPerSecond = 30.0;

        private PoseDebugOverlay _debugOverlay;

        public bool PlayOnStart
        {
            get => _playOnStart;
            set => _playOnStart = value;
        }

        public string SongId
        {
            get => _songId;
            set => _songId = value;
        }

        public double CountdownMs
        {
            get => _countdownMs;
            set => _countdownMs = value;
        }

        public double DurationMs
        {
            get => _durationMs;
            set => _durationMs = value;
        }

        public double JudgementIntervalMs
        {
            get => _judgementIntervalMs;
            set => _judgementIntervalMs = value;
        }

        public double FramesPerSecond
        {
            get => _framesPerSecond;
            set => _framesPerSecond = value;
        }

        public DanceGameFlow CurrentFlow { get; private set; }
        public FakePoseSource PoseSource { get; private set; }
        public SongResult LastResult { get; private set; }
        public PoseJudgement LatestJudgement { get; private set; }
        public double SongTimeMs { get; private set; }
        public IReadOnlyList<SongResult> Leaderboard { get; private set; } = new SongResult[0];
        public GameState State => CurrentFlow?.State ?? GameState.Ready;
        public int TotalScore => CurrentFlow?.Score.TotalScore ?? 0;
        public int Combo => CurrentFlow?.Score.Combo ?? 0;

        public event Action DemoStarted;
        public event Action<PoseJudgement> Judged;
        public event Action<SongResult> DemoCompleted;

        private void Awake()
        {
            _debugOverlay = GetComponent<PoseDebugOverlay>();
        }

        private void Start()
        {
            if (_playOnStart)
            {
                StartDemo();
            }
        }

        private void Update()
        {
            Tick(Time.deltaTime * 1000.0);
        }

        // TODO: B08 将此处作为 C 的正式 UI 事件对接示例。
        public void StartDemo()
        {
            ValidateConfiguration();

            if (State == GameState.Countdown ||
                State == GameState.WaitingForSong ||
                State == GameState.Playing ||
                State == GameState.Paused)
            {
                throw new InvalidOperationException("Finish or stop the demo before restarting.");
            }

            UnsubscribeFlow();
            IReadOnlyList<PoseFrame> referenceFrames = CreateReferenceFrames();
            PoseSource = new FakePoseSource(
                CreatePlayerFrames(),
                (float)_framesPerSecond);
            ReferencePoseTimeline timeline = new ReferencePoseTimeline(
                referenceFrames,
                new BoneCosinePoseComparer());
            CurrentFlow = new DanceGameFlow(
                _songId,
                PoseSource,
                timeline,
                _countdownMs,
                _judgementIntervalMs);
            CurrentFlow.Judged += OnJudged;
            CurrentFlow.Completed += OnCompleted;
            SongTimeMs = 0.0;
            LastResult = null;
            LatestJudgement = null;
            Leaderboard = new LocalLeaderboard(_songId).Load();

            if (_debugOverlay == null)
            {
                _debugOverlay = GetComponent<PoseDebugOverlay>();
            }

            if (_debugOverlay != null)
            {
                _debugOverlay.SetPoseSource(PoseSource);
            }

            CurrentFlow.StartCountdown();
            DemoStarted?.Invoke();
        }

        public void Tick(double deltaMs)
        {
            if (!IsFinite(deltaMs) || deltaMs < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaMs));
            }

            if (CurrentFlow == null || State == GameState.Ready || State == GameState.Completed)
            {
                return;
            }

            double remainingDeltaMs = deltaMs;

            if (State == GameState.Countdown)
            {
                double countdownDeltaMs = Math.Min(
                    remainingDeltaMs,
                    CurrentFlow.CountdownRemainingMs);
                CurrentFlow.AdvanceCountdown(countdownDeltaMs);
                remainingDeltaMs -= countdownDeltaMs;

                if (State == GameState.Countdown)
                {
                    return;
                }
            }

            if (State == GameState.WaitingForSong)
            {
                double firstFrameIntervalMs = 1000.0 / _framesPerSecond;
                PoseSource.Advance(Math.Min(remainingDeltaMs, firstFrameIntervalMs));

                if (!CurrentFlow.TryBeginPlaying())
                {
                    return;
                }

                remainingDeltaMs = 0.0;
            }

            if (State == GameState.Playing)
            {
                AdvancePlaying(remainingDeltaMs);
            }
        }

        public void StopDemo()
        {
            if (CurrentFlow == null)
            {
                return;
            }

            UnsubscribeFlow();
            CurrentFlow.Abort();
            CurrentFlow = null;
            PoseSource = null;
            SongTimeMs = 0.0;
            LastResult = null;
            LatestJudgement = null;
            Leaderboard = new SongResult[0];
        }

        private void AdvancePlaying(double deltaMs)
        {
            double playbackDeltaMs = Math.Min(deltaMs, _durationMs - SongTimeMs);
            PoseSource.Advance(playbackDeltaMs);
            SongTimeMs = Math.Min(_durationMs, SongTimeMs + playbackDeltaMs);
            CurrentFlow.JudgeTo(SongTimeMs);

            if (SongTimeMs >= _durationMs)
            {
                CurrentFlow.Complete();
            }
        }

        private IReadOnlyList<PoseFrame> CreateReferenceFrames()
        {
            List<PoseFrame> frames = new List<PoseFrame>();
            double captureTimeMs = 0.0;

            while (captureTimeMs < _durationMs)
            {
                frames.Add(CreatePose(captureTimeMs));
                captureTimeMs += _judgementIntervalMs;
            }

            frames.Add(CreatePose(_durationMs));
            return frames;
        }

        private IReadOnlyList<PoseFrame> CreatePlayerFrames()
        {
            List<PoseFrame> frames = new List<PoseFrame>();
            double frameIntervalMs = 1000.0 / _framesPerSecond;
            int frameCount = (int)Math.Floor(_durationMs / frameIntervalMs);

            for (int i = 0; i <= frameCount; i++)
            {
                frames.Add(CreatePose(i * frameIntervalMs));
            }

            if (frames[frames.Count - 1].CaptureTimeMs < _durationMs)
            {
                frames.Add(CreatePose(_durationMs));
            }

            return frames;
        }

        private static PoseFrame CreatePose(double captureTimeMs)
        {
            int variant = (int)(captureTimeMs / 1000.0) % 2;
            float wristHeight = variant == 0 ? 0.6f : 0.1f;
            PoseFrame frame = new PoseFrame(captureTimeMs);
            frame.SetJoint(JointId.LeftShoulder, new Vector2(0.4f, 0.2f), 1.0f);
            frame.SetJoint(JointId.RightShoulder, new Vector2(0.6f, 0.2f), 1.0f);
            frame.SetJoint(JointId.LeftElbow, new Vector2(0.3f, 0.4f), 1.0f);
            frame.SetJoint(JointId.RightElbow, new Vector2(0.7f, 0.4f), 1.0f);
            frame.SetJoint(JointId.LeftWrist, new Vector2(0.2f, wristHeight), 1.0f);
            frame.SetJoint(JointId.RightWrist, new Vector2(0.8f, wristHeight), 1.0f);
            frame.SetJoint(JointId.LeftHip, new Vector2(0.45f, 0.5f), 1.0f);
            frame.SetJoint(JointId.RightHip, new Vector2(0.55f, 0.5f), 1.0f);
            frame.SetJoint(JointId.LeftKnee, new Vector2(0.45f, 0.7f), 1.0f);
            frame.SetJoint(JointId.RightKnee, new Vector2(0.55f, 0.7f), 1.0f);
            frame.SetJoint(JointId.LeftAnkle, new Vector2(0.45f, 0.9f), 1.0f);
            frame.SetJoint(JointId.RightAnkle, new Vector2(0.55f, 0.9f), 1.0f);
            return frame;
        }

        private void OnJudged(PoseJudgement judgement)
        {
            LatestJudgement = judgement;
            Judged?.Invoke(judgement);
        }

        private void OnCompleted(SongResult result)
        {
            LastResult = result;
            Leaderboard = new LocalLeaderboard(result.SongId).Submit(result);
            DemoCompleted?.Invoke(result);
        }

        private void UnsubscribeFlow()
        {
            if (CurrentFlow == null)
            {
                return;
            }

            CurrentFlow.Judged -= OnJudged;
            CurrentFlow.Completed -= OnCompleted;
        }

        private void ValidateConfiguration()
        {
            if (string.IsNullOrWhiteSpace(_songId))
            {
                throw new InvalidOperationException("A demo song ID is required.");
            }

            if (!IsFinite(_countdownMs) || _countdownMs < 0.0)
            {
                throw new InvalidOperationException("The countdown must be a finite non-negative value.");
            }

            if (!IsFinite(_durationMs) || _durationMs <= 0.0)
            {
                throw new InvalidOperationException("The demo duration must be a finite positive value.");
            }

            if (!IsFinite(_judgementIntervalMs) || _judgementIntervalMs <= 0.0)
            {
                throw new InvalidOperationException("The judgement interval must be a finite positive value.");
            }

            if (!IsFinite(_framesPerSecond) || _framesPerSecond <= 0.0)
            {
                throw new InvalidOperationException("The fake frame rate must be a finite positive value.");
            }
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private void OnGUI()
        {
            const float width = 350.0f;
            GUI.Box(new Rect(20.0f, 20.0f, width, 300.0f), "假数据核心演示");
            GUI.Label(new Rect(36.0f, 52.0f, width - 32.0f, 24.0f), $"状态：{GetStateText()}");

            if (State == GameState.Countdown)
            {
                GUI.Label(
                    new Rect(36.0f, 80.0f, width - 32.0f, 24.0f),
                    $"倒计时：{CurrentFlow.CountdownRemainingMs / 1000.0:0.0} 秒");
            }
            else
            {
                GUI.Label(
                    new Rect(36.0f, 80.0f, width - 32.0f, 24.0f),
                    $"歌曲时间：{SongTimeMs / 1000.0:0.0} / {_durationMs / 1000.0:0.0} 秒");
            }

            GUI.Label(new Rect(36.0f, 108.0f, width - 32.0f, 24.0f), $"分数：{TotalScore}    Combo：{Combo}");

            if (LatestJudgement != null)
            {
                GUI.Label(
                    new Rect(36.0f, 136.0f, width - 32.0f, 24.0f),
                    $"最近判定：{LatestJudgement.Grade}    相似度：{LatestJudgement.Similarity:0.00}");
            }

            if (LastResult != null)
            {
                GUI.Label(
                    new Rect(36.0f, 164.0f, width - 32.0f, 24.0f),
                    $"结算：{LastResult.Rank}    准确率：{LastResult.Accuracy:P0}    最大 Combo：{LastResult.MaxCombo}");
            }

            GUI.Label(new Rect(36.0f, 196.0f, width - 32.0f, 24.0f), $"本地排行榜：{Leaderboard.Count} 条成绩");

            GUI.enabled = State == GameState.Ready || State == GameState.Completed;
            string buttonText = State == GameState.Completed ? "再玩一次" : "开始演示";

            if (GUI.Button(new Rect(36.0f, 238.0f, 150.0f, 36.0f), buttonText))
            {
                StartDemo();
            }

            GUI.enabled = true;
        }

        private string GetStateText()
        {
            switch (State)
            {
                case GameState.Countdown:
                    return "倒计时";
                case GameState.WaitingForSong:
                    return "等待首个假数据姿态帧";
                case GameState.Playing:
                    return "正在逐拍评分";
                case GameState.Paused:
                    return "已暂停";
                case GameState.Completed:
                    return "已结算，可再玩一次";
                default:
                    return "待开始";
            }
        }

        private void OnDestroy()
        {
            UnsubscribeFlow();
        }
    }
}
