using System;
using System.IO;
using Dance.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Video;

namespace Dance.Tests
{
    public sealed class SongVideoPlayerTests
    {
        private GameObject _gameObject;
        private VideoPlayer _videoPlayer;
        private SongVideoPlayer _songVideoPlayer;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("SongVideoPlayerTests");
            _videoPlayer = _gameObject.AddComponent<VideoPlayer>();
            _songVideoPlayer = _gameObject.AddComponent<SongVideoPlayer>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void SongTimeMs_WithoutPreparedVideo_IsZero()
        {
            Assert.That(_songVideoPlayer.SongTimeMs, Is.Zero);
        }

        [Test]
        public void TargetTexture_AssignsAndClearsRenderTarget()
        {
            RenderTexture texture = new RenderTexture(16, 16, 0);

            try
            {
                _songVideoPlayer.TargetTexture = texture;

                Assert.That(_videoPlayer.renderMode, Is.EqualTo(VideoRenderMode.RenderTexture));
                Assert.That(_videoPlayer.targetTexture, Is.SameAs(texture));

                _songVideoPlayer.TargetTexture = null;

                Assert.That(_videoPlayer.renderMode, Is.EqualTo(VideoRenderMode.APIOnly));
                Assert.That(_videoPlayer.targetTexture, Is.Null);
            }
            finally
            {
                texture.Release();
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void PlayFromStreamingAssets_EmptyPath_Throws()
        {
            Assert.Throws<ArgumentException>(
                () => _songVideoPlayer.PlayFromStreamingAssets(" "));
        }

        [Test]
        public void PlayFromStreamingAssets_AbsolutePath_Throws()
        {
            Assert.Throws<ArgumentException>(
                () => _songVideoPlayer.PlayFromStreamingAssets(Path.GetFullPath("song.mp4")));
        }

        [Test]
        public void PlayFromStreamingAssets_MissingFile_Throws()
        {
            Assert.Throws<FileNotFoundException>(
                () => _songVideoPlayer.PlayFromStreamingAssets("Songs/missing.mp4"));
        }

        [Test]
        public void Play_WithoutLoadedVideo_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => _songVideoPlayer.Play());
        }
    }
}
