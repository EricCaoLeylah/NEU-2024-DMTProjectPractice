namespace Dance.Scoring
{
    public readonly struct PoseComparison
    {
        public float Similarity { get; }
        public float ValidWeight { get; }
        public bool HasEnoughCoverage { get; }

        public PoseComparison(
            float similarity,
            float validWeight,
            bool hasEnoughCoverage)
        {
            Similarity = similarity;
            ValidWeight = validWeight;
            HasEnoughCoverage = hasEnoughCoverage;
        }

        public static PoseComparison Invalid => new PoseComparison(0f, 0f, false);
    }
}
