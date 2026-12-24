using System;

namespace Dance.Scoring
{
    public sealed class ScoreSession
    {
        private readonly int[] _gradeCounts = new int[4];

        public int TotalScore { get; private set; }
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int JudgedCount { get; private set; }

        public DanceGrade Record(PoseComparison comparison)
        {
            DanceGrade grade = GetGrade(comparison);

            TotalScore += GetPoints(grade);
            JudgedCount++;
            _gradeCounts[(int)grade]++;

            if (grade == DanceGrade.Miss)
            {
                Combo = 0;
            }
            else
            {
                Combo++;
                if (Combo > MaxCombo)
                {
                    MaxCombo = Combo;
                }
            }

            return grade;
        }

        public int GetCount(DanceGrade grade)
        {
            return _gradeCounts[(int)grade];
        }

        public SongResult CreateResult(
            string songId,
            DateTime? completedAtUtc = null)
        {
            if (string.IsNullOrWhiteSpace(songId))
            {
                throw new ArgumentException("A song ID is required.", nameof(songId));
            }

            float accuracy = JudgedCount > 0
                ? (float)TotalScore / (JudgedCount * 100)
                : 0f;

            return new SongResult
            {
                SongId = songId,
                TotalScore = TotalScore,
                MaxCombo = MaxCombo,
                JudgedCount = JudgedCount,
                PerfectCount = GetCount(DanceGrade.Perfect),
                GoodCount = GetCount(DanceGrade.Good),
                OkCount = GetCount(DanceGrade.Ok),
                MissCount = GetCount(DanceGrade.Miss),
                Accuracy = accuracy,
                Rank = ScoreRank.FromAccuracy(accuracy),
                CompletedAtUtcTicks = (completedAtUtc ?? DateTime.UtcNow).Ticks
            };
        }

        public static DanceGrade GetGrade(PoseComparison comparison)
        {
            if (!comparison.HasEnoughCoverage || comparison.Similarity < 0.55f)
            {
                return DanceGrade.Miss;
            }

            if (comparison.Similarity >= 0.85f)
            {
                return DanceGrade.Perfect;
            }

            if (comparison.Similarity >= 0.70f)
            {
                return DanceGrade.Good;
            }

            return DanceGrade.Ok;
        }

        public static int GetPoints(DanceGrade grade)
        {
            switch (grade)
            {
                case DanceGrade.Perfect:
                    return 100;
                case DanceGrade.Good:
                    return 70;
                case DanceGrade.Ok:
                    return 50;
                default:
                    return 0;
            }
        }
    }
}
