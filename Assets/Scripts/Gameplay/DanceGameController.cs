using System;
using System.Collections.Generic;
using System.IO;
using Dance.Contracts;
using Dance.Input;
using Dance.Scoring;
using Dance.Gameplay.Songs;
using UnityEngine;

namespace Dance.Gameplay
{
    [RequireComponent(typeof(SongVideoPlayer))]
    [RequireComponent(typeof(VisionBackendLauncher))]
    public sealed class DanceGameController : MonoBehaviour
    {
        private SongVideoPlayer _songVideoPlayer;
        private VisionBackendLauncher _backendLauncher;
        private PoseDebugOverlay _debugOverlay;
        private IPoseSource _poseSource;
        private bool _ownsPoseSource;
        private string _videoRelativePath;
        private string _streamingAssetsRoot;
        private IReadOnlyList<PoseFrame> _referenceFrames;
        [SerializeField] private float _playerAspect = 1280.0f / 720.0f;
        private float _referenceAspect = 1.0f;
        private bool _backendRequested;
        private bool _pausedByHealth;

        public PoseSourceHealthMonitor PoseHealth { get; } = new PoseSourceHealthMonitor();
        public DanceGameFlow CurrentSong { get; private set; }
        public IPoseSource CurrentPoseSource => _poseSource;
        public SongResult LastResult { get; private set; }
        public IReadOnlyList<SongResult> Leaderboard { get; private set; } = new SongResult[0];
        public Songs.SongCatalog Catalog { get; private set; }
        public SongDefinition CurrentSongDefinition { get; private set; }
        public string CurrentVideoRelativePath => _videoRelativePath;
        public IReadOnlyList<PoseFrame> CurrentReferenceFrames => _referenceFrames;
        public float CurrentReferenceAspect => _referenceAspect;
        public float PlayerAspect
        {
            get => _playerAspect;
            set
            {
                if (value <= 0.0f || float.IsNaN(value) || float.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value));
                _playerAspect = value;
            }
        }

        public event Action<string> SongPlaybackFailed;
        public event Action<string> BackendStartupFailed;
        public event Action<SongResult> SongCompleted;
        public event Action<PoseHealthStatus, string> PoseHealthChanged;
        public event Action SongPaused;
        public event Action SongResumed;
        public event Action ExitedToSongSelection;

        private SongVideoPlayer Video => _songVideoPlayer != null
            ? _songVideoPlayer
            : InitializeVideo();

        private void Awake()
        {
            InitializeVideo();
            _backendLauncher = GetComponent<VisionBackendLauncher>();
            _debugOverlay = GetComponent<PoseDebugOverlay>();
            PoseHealth.StatusChanged += OnPoseHealthChanged;

            if (_debugOverlay != null)
            {
                _debugOverlay.StartOnPlay = false;

                if (_backendLauncher != null)
                {
                    _debugOverlay.Port = _backendLauncher.Port;
                }
            }
        }

        public void ConfigureSongs(SongCatalog catalog, string streamingAssetsRoot)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            if (string.IsNullOrWhiteSpace(streamingAssetsRoot))
            {
                throw new ArgumentException(
                    "A StreamingAssets root is required.",
                    nameof(streamingAssetsRoot));
            }

            if (CurrentSong != null &&
                CurrentSong.State != GameState.Ready &&
                CurrentSong.State != GameState.Completed)
            {
                throw new InvalidOperationException("Stop the current song before changing the catalog.");
            }

            Catalog = catalog;
            _streamingAssetsRoot = Path.GetFullPath(streamingAssetsRoot);
        }

        public DanceGameFlow StartSong(string songId, IPoseSource poseSource = null)
        {
            if (Catalog == null)
            {
                _streamingAssetsRoot = Application.streamingAssetsPath;
                Catalog = Songs.SongCatalog.LoadFromStreamingAssets();
            }

            SongDefinition definition = Catalog.GetById(songId);
            string chartPath = Songs.SongCatalog.ResolveAssetPath(
                _streamingAssetsRoot,
                definition.ChartRelativePath);
            IReadOnlyList<PoseFrame> referenceFrames = PoseChartLoader.Load(
                chartPath,
                out float referenceAspect);
            return StartSongCore(
                definition.SongId,
                definition.VideoRelativePath,
                referenceFrames,
                poseSource,
                definition.JudgementIntervalMs,
                definition,
                referenceAspect);
        }

        public DanceGameFlow StartSong(
            string songId,
            string videoRelativePath,
            IReadOnlyList<PoseFrame> referenceFrames,
            IPoseSource poseSource = null)
        {
            return StartSongCore(
                songId,
                videoRelativePath,
                referenceFrames,
                poseSource,
                500.0,
                null,
                1.0f);
        }

        private DanceGameFlow StartSongCore(
            string songId,
            string videoRelativePath,
            IReadOnlyList<PoseFrame> referenceFrames,
            IPoseSource poseSource,
            double judgementIntervalMs,
            SongDefinition definition,
            float referenceAspect)
        {
            if (string.IsNullOrWhiteSpace(videoRelativePath))
            {
                throw new ArgumentException("A video path is required.", nameof(videoRelativePath));
            }

            if (referenceFrames == null)
            {
                throw new ArgumentNullException(nameof(referenceFrames));
            }

            if (CurrentSong != null &&
                CurrentSong.State != GameState.Ready &&
                CurrentSong.State != GameState.Completed)
            {
                throw new InvalidOperationException("Stop the current song before starting another one.");
            }

            if (CurrentSong != null)
            {
                StopSong();
            }

            CurrentSongDefinition = null;
            _videoRelativePath = null;
            _backendRequested = poseSource == null;
            PoseHealth.Reset();
            ReferencePoseTimeline timeline = new ReferencePoseTimeline(
                referenceFrames,
                new BoneCosinePoseComparer(
                    playerAspect: _playerAspect,
                    referenceAspect: referenceAspect));

            if (poseSource == null)
            {
                StartBackend();
            }

            SetPoseSource(poseSource);
            _videoRelativePath = videoRelativePath;
            _referenceFrames = referenceFrames;
            _referenceAspect = referenceAspect;
            CurrentSong = new DanceGameFlow(
                songId,
                _poseSource,
                timeline,
                judgementIntervalMs: judgementIntervalMs);
            CurrentSong.CountdownCompleted += OnCountdownCompleted;
            CurrentSong.Completed += OnSongCompleted;
            CurrentSongDefinition = definition;
            LastResult = null;
            Leaderboard = LoadLeaderboard(songId);
            CurrentSong.StartCountdown();
            return CurrentSong;
        }

        public IReadOnlyList<SongResult> LoadLeaderboard(string songId)
        {
            return new LocalLeaderboard(songId).Load();
        }

        public void Tick(double deltaMs)
        {
            if (CurrentSong == null)
            {
                return;
            }

            UpdatePoseHealth(deltaMs);

            if (CurrentSong.State == GameState.Countdown)
            {
                CurrentSong.AdvanceCountdown(deltaMs);
            }
            else if (CurrentSong.State == GameState.WaitingForSong &&
                     Video.IsPrepared &&
                     CurrentSong.TryBeginPlaying())
            {
                Video.Play();
            }
            else if (CurrentSong.State == GameState.Playing)
            {
                if (Video.IsPrepared && !Video.IsPlaying)
                    Video.Play();
                CurrentSong.JudgeTo(Video.SongTimeMs);
            }
        }

        private void UpdatePoseHealth(double deltaMs)
        {
            UdpPoseSource udpSource = _poseSource as UdpPoseSource ??
                (_poseSource as SmoothedPoseSource)?.InnerSource as UdpPoseSource;
            bool? backendRunning = _backendRequested
                ? _backendLauncher != null && _backendLauncher.IsRunning
                : (bool?)null;
            PoseHealth.Update(
                deltaMs,
                _poseSource?.Latest,
                backendRunning,
                udpSource?.InvalidPacketCount ?? 0);
        }

        private void OnPoseHealthChanged(PoseHealthStatus status)
        {
            if (PoseHealth.ShouldPause && CurrentSong != null &&
                (CurrentSong.State == GameState.Countdown ||
                 CurrentSong.State == GameState.WaitingForSong ||
                 CurrentSong.State == GameState.Playing))
            {
                _pausedByHealth = true;
                PauseSong();
            }
            else if (_pausedByHealth &&
                     (status == PoseHealthStatus.Healthy ||
                      status == PoseHealthStatus.WaitingForPlayer) &&
                     CurrentSong?.State == GameState.Paused)
            {
                ResumeSong();
            }

            PoseHealthChanged?.Invoke(status, PoseHealth.Message);
        }

        public void PauseSong()
        {
            if (CurrentSong == null)
            {
                throw new InvalidOperationException("No song is selected.");
            }

            CurrentSong.Pause();
            Video.Pause();
            SongPaused?.Invoke();
        }

        public void ResumeSong()
        {
            if (CurrentSong == null)
            {
                throw new InvalidOperationException("No song is selected.");
            }

            if (PoseHealth.ShouldPause)
                throw new InvalidOperationException("Wait for pose input to recover before resuming.");

            GameState resumedState = CurrentSong.Resume();
            _pausedByHealth = false;

            if (resumedState == GameState.Playing)
            {
                Video.Play();
            }

            SongResumed?.Invoke();
        }

        public void RestartSong()
        {
            if (CurrentSong == null)
            {
                throw new InvalidOperationException("No song is selected.");
            }

            string songId = CurrentSong.SongId;
            string videoRelativePath = _videoRelativePath;
            IReadOnlyList<PoseFrame> referenceFrames = _referenceFrames;
            IPoseSource poseSource = _poseSource;
            double judgementIntervalMs = CurrentSong.JudgementIntervalMs;
            SongDefinition definition = CurrentSongDefinition;
            float referenceAspect = _referenceAspect;
            StopSong();
            StartSongCore(
                songId,
                videoRelativePath,
                referenceFrames,
                poseSource,
                judgementIntervalMs,
                definition,
                referenceAspect);
        }

        public void NextSong()
        {
            if (Catalog == null || CurrentSongDefinition == null)
            {
                throw new InvalidOperationException("Start a catalog song before moving to the next one.");
            }

            int currentIndex = -1;

            for (int i = 0; i < Catalog.Songs.Count; i++)
            {
                if (string.Equals(
                    Catalog.Songs[i].SongId,
                    CurrentSongDefinition.SongId,
                    StringComparison.OrdinalIgnoreCase))
                {
                    currentIndex = i;
                    break;
                }
            }

            if (currentIndex < 0)
            {
                throw new InvalidOperationException("The current song is not present in the catalog.");
            }

            SongDefinition next = Catalog.Songs[(currentIndex + 1) % Catalog.Songs.Count];
            string chartPath = Songs.SongCatalog.ResolveAssetPath(
                _streamingAssetsRoot,
                next.ChartRelativePath);
            IReadOnlyList<PoseFrame> referenceFrames = PoseChartLoader.Load(
                chartPath,
                out float nextReferenceAspect);
            IPoseSource poseSource = _poseSource;
            StopSong();
            StartSongCore(
                next.SongId,
                next.VideoRelativePath,
                referenceFrames,
                poseSource,
                next.JudgementIntervalMs,
                next,
                nextReferenceAspect);
        }

        public void ExitToSongSelection()
        {
            StopSong();
            DisposePoseSource();

            if (_debugOverlay != null)
            {
                _debugOverlay.StopPoseSource();
            }

            if (_backendLauncher != null)
            {
                _backendLauncher.StopBackend();
            }

            ExitedToSongSelection?.Invoke();
        }

        public void StopSong()
        {
            if (CurrentSong != null)
            {
                CurrentSong.CountdownCompleted -= OnCountdownCompleted;
                CurrentSong.Completed -= OnSongCompleted;
                CurrentSong.Abort();
                CurrentSong = null;
            }

            CurrentSongDefinition = null;
            _videoRelativePath = null;
            _referenceFrames = null;
            _referenceAspect = 1.0f;
            _backendRequested = false;
            _pausedByHealth = false;
            PoseHealth.Reset();

            if (_songVideoPlayer != null)
            {
                _songVideoPlayer.Stop();
            }
        }

        private void Update()
        {
            Tick(Time.deltaTime * 1000.0);
        }

        private void OnDestroy()
        {
            PoseHealth.StatusChanged -= OnPoseHealthChanged;

            if (_songVideoPlayer != null)
            {
                _songVideoPlayer.Prepared -= OnVideoPrepared;
                _songVideoPlayer.Completed -= OnVideoCompleted;
                _songVideoPlayer.PlaybackFailed -= OnVideoPlaybackFailed;
            }

            StopSong();
            DisposePoseSource();
        }

        private SongVideoPlayer InitializeVideo()
        {
            if (_songVideoPlayer != null)
            {
                return _songVideoPlayer;
            }

            _songVideoPlayer = GetComponent<SongVideoPlayer>();
            _songVideoPlayer.Prepared += OnVideoPrepared;
            _songVideoPlayer.Completed += OnVideoCompleted;
            _songVideoPlayer.PlaybackFailed += OnVideoPlaybackFailed;
            return _songVideoPlayer;
        }

        private void StartBackend()
        {
            if (_backendLauncher == null)
            {
                _backendLauncher = GetComponent<VisionBackendLauncher>();
            }

            if (_backendLauncher == null)
            {
                throw new InvalidOperationException(
                    "A VisionBackendLauncher component is required to start the default pose source.");
            }

            if (_backendLauncher.IsRunning)
            {
                return;
            }

            try
            {
                _backendLauncher.StartBackend();
            }
            catch (Exception exception)
            {
                BackendStartupFailed?.Invoke(exception.Message);
                throw;
            }
        }

        private void SetPoseSource(IPoseSource poseSource)
        {
            if (poseSource == null && _poseSource == null && _debugOverlay != null)
            {
                poseSource = _debugOverlay.PoseSource;
            }

            if (poseSource != null && !ReferenceEquals(_poseSource, poseSource))
            {
                DisposePoseSource();
                _poseSource = poseSource;
                _ownsPoseSource = false;
            }

            if (_poseSource == null)
            {
                int port = _backendLauncher != null ? _backendLauncher.Port : 5055;
                UdpPoseSource udpPoseSource = new UdpPoseSource(port);
                udpPoseSource.Start();
                _poseSource = new SmoothedPoseSource(udpPoseSource, ownsSource: true);
                _ownsPoseSource = true;
            }

            if (_poseSource is UdpPoseSource udp && !udp.IsRunning)
            {
                udp.Start();
            }

            if (_poseSource is SmoothedPoseSource smoothed)
            {
                smoothed.Reset();
            }

            if (_debugOverlay != null &&
                !ReferenceEquals(_debugOverlay.PoseSource, _poseSource))
            {
                _debugOverlay.SetPoseSource(_poseSource);
            }
        }

        private void DisposePoseSource()
        {
            if (_ownsPoseSource && _poseSource is IDisposable disposable)
            {
                disposable.Dispose();
            }

            _poseSource = null;
            _ownsPoseSource = false;
        }

        private void OnCountdownCompleted()
        {
            try
            {
                Video.PlayFromStreamingAssets(_videoRelativePath);
            }
            catch (FileNotFoundException exception)
            {
                HandlePlaybackFailure($"{exception.Message} Path: {exception.FileName}");
            }
            catch (Exception exception)
            {
                HandlePlaybackFailure(exception.Message);
            }
        }

        private void OnVideoPrepared()
        {
            if (CurrentSong?.State == GameState.WaitingForSong &&
                !CurrentSong.TryBeginPlaying())
            {
                Video.Pause();
            }
        }

        private void OnVideoCompleted()
        {
            if (CurrentSong?.State != GameState.Playing)
            {
                return;
            }

            CurrentSong.JudgeTo(Video.SongTimeMs);
            CurrentSong.Complete();
        }

        private void OnSongCompleted(SongResult result)
        {
            LastResult = result;
            Leaderboard = new LocalLeaderboard(result.SongId).Submit(result);
            SongCompleted?.Invoke(result);
        }

        private void OnVideoPlaybackFailed(string message)
        {
            HandlePlaybackFailure(message);
        }

        private void HandlePlaybackFailure(string message)
        {
            CurrentSong?.Abort();

            if (_songVideoPlayer != null)
            {
                _songVideoPlayer.Stop();
            }

            SongPlaybackFailed?.Invoke(message);
        }
    }
}
