using Dance.Contracts;

namespace Dance.Scoring
{
    public interface IPoseComparer
    {
        PoseComparison Compare(PoseFrame player, PoseFrame reference);
    }
}
