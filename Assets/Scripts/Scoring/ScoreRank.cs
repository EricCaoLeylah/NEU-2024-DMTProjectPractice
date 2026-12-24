namespace Dance.Scoring
{
    public static class ScoreRank
    {
        public static string FromAccuracy(float accuracy)
        {
            if (accuracy >= 0.9f)
            {
                return "S";
            }

            if (accuracy >= 0.8f)
            {
                return "A";
            }

            if (accuracy >= 0.6f)
            {
                return "B";
            }

            return "C";
        }
    }
}
