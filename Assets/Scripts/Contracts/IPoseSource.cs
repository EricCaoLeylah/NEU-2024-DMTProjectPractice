using System.Collections.Generic;

namespace Dance.Contracts
{
    public interface IPoseSource
    {
        PoseFrame Latest { get; }

        void CopyRange(
            double fromCaptureMs,
            double toCaptureMs,
            List<PoseFrame> results);
    }
}
