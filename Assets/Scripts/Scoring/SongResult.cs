using System;

namespace Dance.Scoring
{
    [Serializable]
    public sealed class SongResult
    {
        public string SongId;
        public int TotalScore;
        public int MaxCombo;
        public int JudgedCount;
        public int PerfectCount;
        public int GoodCount;
        public int OkCount;
        public int MissCount;
        public float Accuracy;
        public string Rank;
        public long CompletedAtUtcTicks;
    }
}
