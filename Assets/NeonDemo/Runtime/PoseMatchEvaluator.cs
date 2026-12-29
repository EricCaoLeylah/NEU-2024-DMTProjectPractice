using UnityEngine;

namespace JustDanceLab.NeonDemo
{
    /// <summary>一次姿态比对的相似度结果，similarity 范围为 0～1。</summary>
    public struct PoseMatchResult
    {
        public float similarity;
        public int stars;        // 四舍五入到 0～5 星
        public bool valid;       // 是否至少有一根肢体可以参与比较
        public bool foundFrame;  // CompareToChart 时，时间窗口内是否找到参考帧
    }

    /// <summary>
    /// 实时人体骨架与参考关键帧的相似度比较。
    /// 比较 8 根肢体的方向向量（不比较长度），所以不受玩家身高、站位远近影响。
    /// 上肢总权重约 0.66，下肢总权重约 0.34；缺失/低置信度的肢体跳过并把剩余权重归一化。
    /// 该工具不依赖 MonoBehaviour，可由 UDP 接收后的主线程逻辑直接调用。
    /// </summary>
    public static class PoseMatchEvaluator
    {
        // 左大臂、右大臂、左前臂、右前臂、左大腿、右大腿、左小腿、右小腿
        static readonly int[] From = { 0, 1, 2, 3, 6, 7, 8, 9 };
        static readonly int[] To = { 2, 3, 4, 5, 8, 9, 10, 11 };
        static readonly float[] Weights = { 0.165f, 0.165f, 0.165f, 0.165f, 0.085f, 0.085f, 0.085f, 0.085f };

        /// <summary>
        /// 比较一帧实时骨架与一帧参考骨架。
        /// aspect = 画面宽 / 高，用于补偿归一化 x、y 的尺度差异。
        /// minConfidence 以下的关节点视为遮挡/不可靠。
        /// </summary>
        public static PoseMatchResult Compare(
            Joint[] player, float playerAspect,
            Joint[] reference, float referenceAspect,
            float minConfidence = 0.5f)
        {
            PoseMatchResult result = new PoseMatchResult();
            if (player == null || reference == null ||
                player.Length < 12 || reference.Length < 12) return result;

            float pa = Mathf.Max(0.01f, playerAspect);
            float ra = Mathf.Max(0.01f, referenceAspect);
            float weighted = 0f;
            float totalWeight = 0f;

            for (int i = 0; i < From.Length; i++)
            {
                int a = From[i], b = To[i];
                if (player[a].conf < minConfidence || player[b].conf < minConfidence ||
                    reference[a].conf < minConfidence || reference[b].conf < minConfidence)
                    continue;

                // 归一化 y 向下；改成 y 向上后求方向向量，只关心方向，不关心长度。
                Vector2 pv = new Vector2(
                    (player[b].x - player[a].x) * pa,
                    -(player[b].y - player[a].y));
                Vector2 rv = new Vector2(
                    (reference[b].x - reference[a].x) * ra,
                    -(reference[b].y - reference[a].y));

                if (pv.sqrMagnitude < 1e-10f || rv.sqrMagnitude < 1e-10f) continue;

                float cosine = Mathf.Clamp(Vector2.Dot(pv.normalized, rv.normalized), -1f, 1f);
                float limbSimilarity = (cosine + 1f) * 0.5f; // [-1,1] → [0,1]
                weighted += limbSimilarity * Weights[i];
                totalWeight += Weights[i];
            }

            if (totalWeight <= 0f) return result;

            result.valid = true;
            result.similarity = Mathf.Clamp01(weighted / totalWeight);
            result.stars = SimilarityToStars(result.similarity);
            return result;
        }

        /// <summary>
        /// 在参考谱面中查找 liveTime ± tolerance 秒内动作最像的关键帧（取最大值）。
        /// 参考谱面的 x,y 应与 Player 一样为归一化坐标，aspect 取各自源画面的宽高比。
        /// </summary>
        public static PoseMatchResult CompareToChart(
            Joint[] player, float playerAspect, float liveTime,
            CoachCueChart referenceChart, float tolerance = 0.25f,
            float minConfidence = 0.5f)
        {
            PoseMatchResult best = new PoseMatchResult();
            if (player == null || referenceChart == null || referenceChart.keyframes == null) return best;

            float refAspect = referenceChart.aspect > 0.01f ? referenceChart.aspect : 480f / 540f;
            for (int i = 0; i < referenceChart.keyframes.Length; i++)
            {
                CoachKeyframe k = referenceChart.keyframes[i];
                if (Mathf.Abs(k.time - liveTime) > tolerance) continue;
                PoseMatchResult candidate = Compare(player, playerAspect, k.joints, refAspect, minConfidence);
                if (!candidate.valid) continue;
                if (!best.foundFrame || candidate.similarity > best.similarity) best = candidate;
                best.foundFrame = true;
            }
            return best;
        }

        /// <summary>相似度换算星级：0～1 映射到 0～5 星，按 0.1 的相似度分界四舍五入。</summary>
        public static int SimilarityToStars(float similarity)
        {
            return Mathf.Clamp(
                Mathf.FloorToInt(Mathf.Clamp01(similarity) * 5f + 0.5f + 1e-5f), 0, 5);
        }
    }
}
