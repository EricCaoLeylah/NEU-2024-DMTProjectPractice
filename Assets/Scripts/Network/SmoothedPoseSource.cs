using System;
using System.Collections.Generic;
using Dance.Contracts;
using UnityEngine;

namespace Dance.Input
{
    public sealed class SmoothedPoseSource : IPoseSource, IDisposable
    {
        private readonly IPoseSource _source;
        private readonly bool _ownsSource;
        private readonly float _newFrameWeight;
        private readonly float _confidenceThreshold;
        private readonly double _resetAfterMs;
        private readonly List<PoseFrame> _inputFrames = new List<PoseFrame>();
        private Filter _latestFilter;
        private PoseFrame _lastInput;
        private PoseFrame _latest;

        public SmoothedPoseSource(
            IPoseSource source,
            float newFrameWeight = 0.65f,
            float confidenceThreshold = 0.5f,
            double resetAfterMs = 500.0,
            bool ownsSource = false)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));

            if (float.IsNaN(newFrameWeight) || float.IsInfinity(newFrameWeight))
            {
                throw new ArgumentOutOfRangeException(nameof(newFrameWeight));
            }

            if (resetAfterMs < 0.0 || double.IsNaN(resetAfterMs) || double.IsInfinity(resetAfterMs))
            {
                throw new ArgumentOutOfRangeException(nameof(resetAfterMs));
            }

            _ownsSource = ownsSource;
            _newFrameWeight = Mathf.Clamp01(newFrameWeight);
            _confidenceThreshold = Mathf.Clamp01(confidenceThreshold);
            _resetAfterMs = resetAfterMs;
            _latestFilter = CreateFilter();
        }

        public IPoseSource InnerSource => _source;

        public PoseFrame Latest
        {
            get
            {
                PoseFrame input = _source.Latest;

                if (ReferenceEquals(input, _lastInput))
                {
                    return _latest;
                }

                _lastInput = input;
                _latest = _latestFilter.Smooth(input);
                return _latest;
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

            _source.CopyRange(fromCaptureMs, toCaptureMs, _inputFrames);
            results.Clear();
            Filter rangeFilter = CreateFilter();

            foreach (PoseFrame frame in _inputFrames)
            {
                results.Add(rangeFilter.Smooth(frame));
            }
        }

        public void Reset()
        {
            _lastInput = null;
            _latest = null;
            _latestFilter = CreateFilter();
        }

        public void Dispose()
        {
            if (_ownsSource && _source is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        private Filter CreateFilter()
        {
            return new Filter(_newFrameWeight, _confidenceThreshold, _resetAfterMs);
        }

        private sealed class Filter
        {
            private readonly float _newFrameWeight;
            private readonly float _confidenceThreshold;
            private readonly double _resetAfterMs;
            private readonly JointState[] _joints = new JointState[PoseFrame.JointCount];
            private double _lastCaptureTimeMs;
            private bool _hasFrame;

            public Filter(
                float newFrameWeight,
                float confidenceThreshold,
                double resetAfterMs)
            {
                _newFrameWeight = newFrameWeight;
                _confidenceThreshold = confidenceThreshold;
                _resetAfterMs = resetAfterMs;
            }

            public PoseFrame Smooth(PoseFrame input)
            {
                if (input == null)
                {
                    Reset();
                    return null;
                }

                if (input.Joints == null || input.Joints.Length != PoseFrame.JointCount)
                {
                    Reset();
                    return input;
                }

                double captureGapMs = input.CaptureTimeMs - _lastCaptureTimeMs;

                if (_hasFrame && (captureGapMs < 0.0 || captureGapMs > _resetAfterMs))
                {
                    Reset();
                }

                PoseFrame output = new PoseFrame(input.CaptureTimeMs);

                for (int i = 0; i < PoseFrame.JointCount; i++)
                {
                    output.Joints[i] = SmoothJoint(input.Joints[i], input.CaptureTimeMs, i);
                }

                _lastCaptureTimeMs = input.CaptureTimeMs;
                _hasFrame = true;
                return output;
            }

            private PoseJoint SmoothJoint(PoseJoint input, double captureTimeMs, int index)
            {
                bool reliable = input.Confidence >= _confidenceThreshold &&
                    IsFinite(input.Position.x) &&
                    IsFinite(input.Position.y);

                if (!reliable)
                {
                    return _joints[index].Initialized
                        ? new PoseJoint(_joints[index].Position, input.Confidence)
                        : input;
                }

                JointState previous = _joints[index];
                bool expired = previous.Initialized &&
                    captureTimeMs - previous.CaptureTimeMs > _resetAfterMs;
                Vector2 position = previous.Initialized && !expired
                    ? Vector2.LerpUnclamped(previous.Position, input.Position, _newFrameWeight)
                    : input.Position;
                _joints[index] = new JointState(position, captureTimeMs);
                return new PoseJoint(position, input.Confidence);
            }

            private void Reset()
            {
                Array.Clear(_joints, 0, _joints.Length);
                _lastCaptureTimeMs = 0.0;
                _hasFrame = false;
            }

            private static bool IsFinite(float value)
            {
                return !float.IsNaN(value) && !float.IsInfinity(value);
            }
        }

        private readonly struct JointState
        {
            public Vector2 Position { get; }
            public double CaptureTimeMs { get; }
            public bool Initialized { get; }

            public JointState(Vector2 position, double captureTimeMs)
            {
                Position = position;
                CaptureTimeMs = captureTimeMs;
                Initialized = true;
            }
        }
    }
}
