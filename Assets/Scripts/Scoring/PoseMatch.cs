namespace Dance.Scoring
{
    public readonly struct PoseMatch
    {
        public PoseComparison Comparison { get; }
        public double ReferenceTimeMs { get; }
        public bool HasMatch { get; }

        public PoseMatch(
            PoseComparison comparison,
            double referenceTimeMs,
            bool hasMatch)
        {
            Comparison = comparison;
            ReferenceTimeMs = referenceTimeMs;
            HasMatch = hasMatch;
        }

        public static PoseMatch None => new PoseMatch(PoseComparison.Invalid, 0.0, false);
    }
}
