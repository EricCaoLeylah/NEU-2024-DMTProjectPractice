using System;

namespace JustDanceLab.NeonDemo
{
    /// <summary>一帧用于领舞提示的关键姿态。time 单位为秒。</summary>
    [Serializable]
    public struct CoachKeyframe
    {
        public float time;
        public Joint[] joints;
    }

    /// <summary>
    /// 从舞蹈视频离线提取并筛选出的关键姿态表。
    /// aspect 是源视频宽高比（宽 / 高），用于把归一化 x、y 还原为不变形的角度。
    /// joints 顺序与 NeonSkeletonTypes 中一致：左肩、右肩、左肘、右肘、左腕、右腕、左髋、右髋、左膝、右膝、左踝、右踝。
    /// </summary>
    [Serializable]
    public sealed class CoachCueChart
    {
        public float aspect = 480f / 540f;
        public CoachKeyframe[] keyframes = Array.Empty<CoachKeyframe>();
    }
}
