using Dance.Scoring;

namespace Dance.Gameplay
{
    public sealed class PoseJudgement
    {
        public PoseJudgement(
            double songTimeMs,
            DanceGrade grade,
            float similarity,
            int combo,
            int totalScore)
        {
            SongTimeMs = songTimeMs;
            Grade = grade;
            Similarity = similarity;
            Combo = combo;
            TotalScore = totalScore;
        }

        public double SongTimeMs { get; }
        public DanceGrade Grade { get; }
        public float Similarity { get; }
        public int Combo { get; }
        public int TotalScore { get; }
    }
}
