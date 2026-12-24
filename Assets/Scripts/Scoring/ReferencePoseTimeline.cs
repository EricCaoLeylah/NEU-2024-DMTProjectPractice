using System;
using System.Collections.Generic;
using Dance.Contracts;

namespace Dance.Scoring
{
    public sealed class ReferencePoseTimeline
    {
        private readonly IReadOnlyList<PoseFrame> _referenceFrames;
        private readonly IPoseComparer _comparer;
        private readonly double _toleranceMs;

        public ReferencePoseTimeline(
            IReadOnlyList<PoseFrame> referenceFrames,
            IPoseComparer comparer,
            double toleranceMs = 250.0)
        {
            if (referenceFrames == null)
            {
                throw new ArgumentNullException(nameof(referenceFrames));
            }

            if (referenceFrames.Count == 0)
            {
                throw new ArgumentException("At least one reference frame is required.", nameof(referenceFrames));
            }

            if (comparer == null)
            {
                throw new ArgumentNullException(nameof(comparer));
            }

            if (toleranceMs < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(toleranceMs));
            }

            for (int i = 0; i < referenceFrames.Count; i++)
            {
                if (referenceFrames[i] == null)
                {
                    throw new ArgumentException("Reference frames cannot contain null.", nameof(referenceFrames));
                }

                if (i > 0 && referenceFrames[i].CaptureTimeMs < referenceFrames[i - 1].CaptureTimeMs)
                {
                    throw new ArgumentException("Reference frames must be sorted by capture time.", nameof(referenceFrames));
                }
            }

            _referenceFrames = referenceFrames;
            _comparer = comparer;
            _toleranceMs = toleranceMs;
        }

        public PoseMatch FindBestMatch(PoseFrame player, double songTimeMs)
        {
            if (player == null)
            {
                return PoseMatch.None;
            }

            int insertionIndex = FindInsertionIndex(songTimeMs);
            int left = insertionIndex - 1;
            int right = insertionIndex;
            PoseMatch best = PoseMatch.None;

            while (left >= 0 || right < _referenceFrames.Count)
            {
                double leftDistance = left >= 0
                    ? Math.Abs(_referenceFrames[left].CaptureTimeMs - songTimeMs)
                    : double.PositiveInfinity;
                double rightDistance = right < _referenceFrames.Count
                    ? Math.Abs(_referenceFrames[right].CaptureTimeMs - songTimeMs)
                    : double.PositiveInfinity;

                if (Math.Min(leftDistance, rightDistance) > _toleranceMs)
                {
                    break;
                }

                int candidateIndex;
                if (leftDistance <= rightDistance)
                {
                    candidateIndex = left;
                    left--;
                }
                else
                {
                    candidateIndex = right;
                    right++;
                }

                PoseFrame reference = _referenceFrames[candidateIndex];
                PoseComparison comparison = _comparer.Compare(player, reference);

                if (comparison.HasEnoughCoverage &&
                    (!best.HasMatch || comparison.Similarity > best.Comparison.Similarity))
                {
                    best = new PoseMatch(comparison, reference.CaptureTimeMs, true);
                }
            }

            return best;
        }

        private int FindInsertionIndex(double songTimeMs)
        {
            int low = 0;
            int high = _referenceFrames.Count;

            while (low < high)
            {
                int middle = low + (high - low) / 2;

                if (_referenceFrames[middle].CaptureTimeMs < songTimeMs)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }
    }
}
