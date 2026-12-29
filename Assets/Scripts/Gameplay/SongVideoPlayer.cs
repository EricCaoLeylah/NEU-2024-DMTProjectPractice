using System;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace Dance.Gameplay
{
    [RequireComponent(typeof(VideoPlayer))]
    public sealed class SongVideoPlayer : MonoBehaviour
    {
        private VideoPlayer _videoPlayer;
        private bool _playWhenPrepared;

        private VideoPlayer Player => _videoPlayer != null ? _videoPlayer : Initialize();

        public double SongTimeMs => Player.time * 1000.0;
        public double DurationMs => Player.length * 1000.0;
        public bool IsPrepared => Player.isPrepared;
        public bool IsPlaying => Player.isPlaying;

        public RenderTexture TargetTexture
        {
            get => Player.targetTexture;
            set
            {
                Player.renderMode = value == null
                    ? VideoRenderMode.APIOnly
                    : VideoRenderMode.RenderTexture;
                Player.targetTexture = value;
            }
        }

        public event Action Prepared;
        public event Action Completed;
        public event Action<string> PlaybackFailed;

        private void Awake()
        {
            Initialize();
        }

        private VideoPlayer Initialize()
        {
            if (_videoPlayer != null)
            {
                return _videoPlayer;
            }

            _videoPlayer = GetComponent<VideoPlayer>();
            _videoPlayer.playOnAwake = false;
            _videoPlayer.isLooping = false;
            _videoPlayer.waitForFirstFrame = true;
            _videoPlayer.skipOnDrop = true;
            _videoPlayer.prepareCompleted += OnPrepared;
            _videoPlayer.loopPointReached += OnLoopPointReached;
            _videoPlayer.errorReceived += OnErrorReceived;
            return _videoPlayer;
        }

        // TODO: B05 使用真实 MP4 验证准备、非零时钟、首帧暂停/恢复、音频和曲终事件。
        // TODO: B05 与 C 确认 RenderTexture 到 RawImage 的竖屏显示和宽高比配置。
        // TODO: B17 将真实视频及解码失败场景接入 PlayMode 集成测试。
        public void PlayFromStreamingAssets(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                throw new ArgumentException("A video path is required.", nameof(relativePath));
            }

            if (Path.IsPathRooted(relativePath))
            {
                throw new ArgumentException("The video path must be relative.", nameof(relativePath));
            }

            string fullPath = Path.Combine(Application.streamingAssetsPath, relativePath);

            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException("The song video was not found.", fullPath);
            }

            Player.Stop();
            AudioSource audio = GetComponent<AudioSource>();
            if (audio != null) audio.Stop();
            Player.source = VideoSource.Url;
            Player.url = fullPath;
            _playWhenPrepared = true;
            Player.Prepare();
        }

        public void Play()
        {
            if (string.IsNullOrEmpty(Player.url))
            {
                throw new InvalidOperationException("Load a song video before playing.");
            }

            _playWhenPrepared = true;

            if (Player.isPrepared)
            {
                _playWhenPrepared = false;
                Player.Play();
                AudioSource audio = GetComponent<AudioSource>();
                if (audio != null) audio.UnPause();
            }
        }

        public void Pause()
        {
            _playWhenPrepared = false;
            Player.Pause();
            AudioSource audio = GetComponent<AudioSource>();
            if (audio != null) audio.Pause();
        }

        public void Stop()
        {
            _playWhenPrepared = false;
            Player.Stop();
            AudioSource audio = GetComponent<AudioSource>();
            if (audio != null) audio.Stop();
        }

        private void OnDestroy()
        {
            if (_videoPlayer == null)
            {
                return;
            }

            _videoPlayer.prepareCompleted -= OnPrepared;
            _videoPlayer.loopPointReached -= OnLoopPointReached;
            _videoPlayer.errorReceived -= OnErrorReceived;
        }

        private void OnPrepared(VideoPlayer source)
        {
            Prepared?.Invoke();

            if (_playWhenPrepared)
            {
                _playWhenPrepared = false;
                source.Play();
            }
        }

        private void OnLoopPointReached(VideoPlayer source)
        {
            Completed?.Invoke();
        }

        private void OnErrorReceived(VideoPlayer source, string message)
        {
            _playWhenPrepared = false;
            PlaybackFailed?.Invoke(message);
        }
    }
}
