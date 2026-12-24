using System;
using System.Collections.Generic;
using Dance.Contracts;

namespace Dance.Input
{
    public sealed class FakePoseSource : IPoseSource
    {
        private readonly IReadOnlyList<PoseFrame> _frames;
        private readonly double _frameIntervalMs;
        private readonly bool _loop;
        private readonly int _maxRecentFrames;
        private readonly List<PoseFrame> _recentFrames = new List<PoseFrame>();

        private double _accumulatorMs;
        private int _nextFrameIndex;

        public FakePoseSource(
            IReadOnlyList<PoseFrame> frames,
            double framesPerSecond = 30.0,
            bool loop = false,
            int maxRecentFrames = 60)
        {
            if (frames == null)
            {
                throw new ArgumentNullException(nameof(frames));
            }

            if (frames.Count == 0)
            {
                throw new ArgumentException("At least one frame is required.", nameof(frames));
            }

            if (framesPerSecond <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(framesPerSecond));
            }

            if (maxRecentFrames <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxRecentFrames));
            }

            _frames = frames;
            _frameIntervalMs = 1000.0 / framesPerSecond;
            _loop = loop;
            _maxRecentFrames = maxRecentFrames;
        }

        public PoseFrame Latest { get; private set; }

        public long EmittedFrameCount { get; private set; }

        public bool HasFinished => !_loop && _nextFrameIndex >= _frames.Count;

        public void Advance(double deltaMs)
        {
            if (deltaMs < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaMs));
            }

            _accumulatorMs += deltaMs;

            while (!HasFinished && _accumulatorMs >= _frameIntervalMs)
            {
                _accumulatorMs -= _frameIntervalMs;
                EmitNextFrame();
            }
        }

        public void CopyRange(
            double fromCaptureMs,
            double toCaptureMs,
            List<PoseFrame> results)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            results.Clear();

            foreach (PoseFrame frame in _recentFrames)
            {
                if (frame.CaptureTimeMs >= fromCaptureMs &&
                    frame.CaptureTimeMs <= toCaptureMs)
                {
                    results.Add(frame);
                }
            }
        }

        private void EmitNextFrame()
        {
            PoseFrame frame = _frames[_nextFrameIndex];
            Latest = frame;
            EmittedFrameCount++;
            _recentFrames.Add(frame);

            if (_recentFrames.Count > _maxRecentFrames)
            {
                _recentFrames.RemoveAt(0);
            }

            _nextFrameIndex++;

            if (_loop && _nextFrameIndex >= _frames.Count)
            {
                _nextFrameIndex = 0;
            }
        }
    }
}
