using UnityEngine;

namespace JustDanceLab.NeonDemo
{
    /// <summary>
    /// 一整轮舞蹈的总分累计器（纯数据，不是 MonoBehaviour）。
    /// 每帧/每个采样调用 Add(similarity01, 该样本代表的时间秒数)：
    /// - RunningPoints01(roundDuration)：当前已经拿到的“总分进度”（从 0 往上长），用于跳舞中显示；
    /// - Average01：最终总分（0～1，时间加权平均），用于结算；
    /// - Total100：最终总分 0～100；Stars：最终总星数 0～5。
    /// 最终总分是平均分，不会因为舞蹈时长更长而无限累加；星级越高，五个等级仍由
    /// PoseMatchEvaluator.SimilarityToStars 统一换算。
    /// </summary>
    [System.Serializable]
    public sealed class DanceTotalScore
    {
        float similaritySum;
        float weightSum;
        int sampleCount;

        public bool HasScore { get { return sampleCount > 0 && weightSum > 0.000001f; } }
        public int SampleCount { get { return sampleCount; } }

        /// <summary>最终总分 0～1：所有采样相似度的加权平均。</summary>
        public float Average01
        {
            get { return HasScore ? Mathf.Clamp01(similaritySum / weightSum) : 0f; }
        }

        /// <summary>最终总分 0～100。</summary>
        public int Total100
        {
            get { return Mathf.RoundToInt(Average01 * 100f); }
        }

        /// <summary>最终星数 0～5，直接复用姿态评估器的四舍五入规则。</summary>
        public int Stars
        {
            // 用已经取整的 0～100 总分再换星，避免 49.999% / 50.0001% 在边界上由于浮点抖动
            // 出现“显示 50 分却不是 3 星”的不一致；这也和结算画面显示的总分完全一致。
            get { return PoseMatchEvaluator.SimilarityToStars(Total100 / 100f); }
        }

        public void Reset()
        {
            similaritySum = 0f;
            weightSum = 0f;
            sampleCount = 0;
        }

        /// <summary>
        /// 加入一次“相似度 × 持续时间”。demo 用 evaluateInterval 作为权重，
        /// 接真实摄像头时直接传 Time.unscaledDeltaTime 即可（会按时间加权）。
        /// </summary>
        public void AddSample(float similarity01, float weightSeconds = 1f)
        {
            if (float.IsNaN(similarity01) || float.IsInfinity(similarity01)) return;
            if (float.IsNaN(weightSeconds) || float.IsInfinity(weightSeconds) || weightSeconds <= 0f) return;
            similaritySum += Mathf.Clamp01(similarity01) * weightSeconds;
            weightSum += weightSeconds;
            sampleCount++;
        }

        /// <summary>
        /// 总分进度 0～1。roundDuration 是本轮总分满分对应的时长（秒）。
        /// 满分 100 分相当于整轮每一秒的姿态相似度都是 1；因此它随舞蹈推进只增不减，
        /// 到本轮结束时正好等于 Average01（最终总分）。
        /// </summary>
        public float RunningPoints01(float roundDuration)
        {
            if (roundDuration <= 0.0001f) return 0f;
            return Mathf.Clamp01(similaritySum / roundDuration);
        }
    }
}
