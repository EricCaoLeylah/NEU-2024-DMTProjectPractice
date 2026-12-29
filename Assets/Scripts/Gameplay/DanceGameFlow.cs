using System;
using Dance.Contracts;
using Dance.Scoring;

namespace Dance.Gameplay
{
    public sealed class DanceGameFlow
    {
        private readonly IPoseSource _poseSource;
        private readonly ReferencePoseTimeline _timeline;
        private readonly double _countdownMs;
        private readonly double _judgementIntervalMs;
        private double _nextJudgementMs;
        private double _lastSongTimeMs;
        private double _lastCaptureTimeMs;
        private bool _hasJudgedFrame;
        private GameState _stateBeforePause;

        // TODO: B14 从 DanceTuning 读取倒计时、判定间隔和匹配窗口，保持默认值兼容。
        public DanceGameFlow(
            string songId,
            IPoseSource poseSource,
            ReferencePoseTimeline timeline,
            double countdownMs = 3000.0,
            double judgementIntervalMs = 500.0)
        {
            if (string.IsNullOrWhiteSpace(songId))
            {
                throw new ArgumentException("A song ID is required.", nameof(songId));
            }

            _poseSource = poseSource ?? throw new ArgumentNullException(nameof(poseSource));
            _timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));

            if (!IsFinite(countdownMs) || countdownMs < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(countdownMs));
            }

            if (!IsFinite(judgementIntervalMs) || judgementIntervalMs <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(judgementIntervalMs));
            }

            SongId = songId;
            Score = new ScoreSession();
            _countdownMs = countdownMs;
            _judgementIntervalMs = judgementIntervalMs;
        }

        public string SongId { get; }
        public GameState State { get; private set; }
        public ScoreSession Score { get; private set; }
        public SongResult Result { get; private set; }
        public double CountdownRemainingMs { get; private set; }
        public double NextJudgementMs => _nextJudgementMs;
        public double JudgementIntervalMs => _judgementIntervalMs;

        public event Action CountdownCompleted;
        public event Action SongStarted;
        public event Action<PoseJudgement> Judged;
        public event Action<SongResult> Completed;

        public void StartCountdown()
        {
            if (State == GameState.Countdown ||
                State == GameState.WaitingForSong ||
                State == GameState.Playing ||
                State == GameState.Paused)
            {
                throw new InvalidOperationException("The current song must finish before restarting.");
            }

            Score = new ScoreSession();
            Result = null;
            CountdownRemainingMs = _countdownMs;
            _nextJudgementMs = 0.0;
            _lastSongTimeMs = 0.0;
            _hasJudgedFrame = false;
            _stateBeforePause = GameState.Ready;
            State = GameState.Countdown;
        }

        public void AdvanceCountdown(double deltaMs)
        {
            if (!IsFinite(deltaMs) || deltaMs < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaMs));
            }

            if (State != GameState.Countdown)
            {
                return;
            }

            CountdownRemainingMs = Math.Max(0.0, CountdownRemainingMs - deltaMs);

            if (CountdownRemainingMs > 0.0)
            {
                return;
            }

            State = GameState.WaitingForSong;
            CountdownCompleted?.Invoke();
        }

        public bool TryBeginPlaying()
        {
            if (State != GameState.WaitingForSong)
            {
                throw new InvalidOperationException("The countdown must finish before playing.");
            }

            if (_poseSource.Latest == null)
            {
                return false;
            }

            BeginPlaying();
            return true;
        }

        public void BeginPlaying()
        {
            if (State != GameState.WaitingForSong)
            {
                throw new InvalidOperationException("The countdown must finish before playing.");
            }

            _nextJudgementMs = 0.0;
            _lastSongTimeMs = 0.0;
            _hasJudgedFrame = false;
            State = GameState.Playing;
            SongStarted?.Invoke();
        }

        public int JudgeTo(double songTimeMs)
        {
            if (!IsFinite(songTimeMs) || songTimeMs < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(songTimeMs));
            }

            if (State != GameState.Playing)
            {
                return 0;
            }

            if (songTimeMs < _lastSongTimeMs)
            {
                throw new ArgumentException("Song time cannot move backwards.", nameof(songTimeMs));
            }

            _lastSongTimeMs = songTimeMs;
            int judgementCount = 0;

            while (_nextJudgementMs <= songTimeMs)
            {
                JudgeAt(_nextJudgementMs);
                _nextJudgementMs += _judgementIntervalMs;
                judgementCount++;
            }

            return judgementCount;
        }

        public void Pause()
        {
            if (State != GameState.Countdown &&
                State != GameState.WaitingForSong &&
                State != GameState.Playing)
            {
                throw new InvalidOperationException("Only an active song can be paused.");
            }

            _stateBeforePause = State;
            State = GameState.Paused;
        }

        public GameState Resume()
        {
            if (State != GameState.Paused)
            {
                throw new InvalidOperationException("The song is not paused.");
            }

            State = _stateBeforePause;
            _stateBeforePause = GameState.Ready;
            return State;
        }

        public void Complete()
        {
            if (State != GameState.Playing)
            {
                throw new InvalidOperationException("A song must be playing before it can complete.");
            }

            Result = Score.CreateResult(SongId);
            State = GameState.Completed;
            Completed?.Invoke(Result);
        }

        public void Abort()
        {
            Score = new ScoreSession();
            Result = null;
            CountdownRemainingMs = 0.0;
            _nextJudgementMs = 0.0;
            _lastSongTimeMs = 0.0;
            _hasJudgedFrame = false;
            _stateBeforePause = GameState.Ready;
            State = GameState.Ready;
        }

        private void JudgeAt(double songTimeMs)
        {
            PoseFrame current = _poseSource.Latest;
            bool hasNewFrame = current != null &&
                (!_hasJudgedFrame || current.CaptureTimeMs != _lastCaptureTimeMs);
            PoseMatch match = hasNewFrame
                ? _timeline.FindBestMatch(current, songTimeMs)
                : PoseMatch.None;

            if (hasNewFrame)
            {
                _hasJudgedFrame = true;
                _lastCaptureTimeMs = current.CaptureTimeMs;
            }

            PoseComparison comparison = match.HasMatch
                ? match.Comparison
                : PoseComparison.Invalid;
            DanceGrade grade = Score.Record(comparison);
            Judged?.Invoke(new PoseJudgement(
                songTimeMs,
                grade,
                comparison.Similarity,
                Score.Combo,
                Score.TotalScore));
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
