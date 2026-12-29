using UnityEngine;
using UnityEngine.InputSystem;

namespace JustDanceLab.NeonDemo
{
    /// <summary>
    /// 打星/总分 UI 的演示驱动：造一帧“参考视频关键帧”和一帧“实时骨架”，
    /// 真正调用 PoseMatchEvaluator.Compare 求余弦相似度。
    /// - 顶部灵动岛：仍显示当前这一帧动作的即时评语（由 5→0→5 星循环）。
    /// - 左侧星星 + 窄竖条：改成计算整轮总分。整轮里累计 similarity×dt，
    ///   Demo 的显示进度 = 已累计分 / 本轮满分；一轮结束时结算为时间加权平均总分
    ///   （满分 100），停留 resultHold 秒展示最后总分，再开始下一轮。
    /// 接真实数据后禁用本组件，用 DanceTotalScore 累计，实时调 starWidget.ShowTotalScore(累计进度)，
    /// 结束时调 starWidget.ShowTotalScore(最终平均总分)，顶部灵动岛仍可继续接收即时评语。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StarRatingDemoAnimator : MonoBehaviour
    {
        public StarRatingWidget starWidget;
        public RatingIslandWidget ratingIsland;

        [Header("演示的一轮总分（整轮时间轴）")]
        [Min(2f)] public float roundDuration = 10f;
        [Tooltip("常规演示轮的动作离参考 T-Pose 的最大角度。现在用 55°，让这一轮平均分到 92（五星），方便验收四/五星的变化。")]
        [Range(0f, 180f)] public float maxRotation = 55f;
        [Min(0.03f)] public float evaluateInterval = 0.08f;
        [Tooltip("一轮结束后，左侧最终总分会停留展示多少秒（顶部灵动岛也切到最终星级），然后自动开始下一轮演示。")]
        [Min(0f)] public float resultHold = 4f;
        [Header("满分展示轮（只影响演示，不改评分公式）")]
        [Tooltip("开启后，第 1 轮用很小的动作摆动得到真正的 100 分，第 2 轮用常规 55° 摆动得到 92 分；之后两轮交替，方便两种结算都能看到。")]
        public bool alternateFullScoreRound = true;
        [Tooltip("满分展示轮的最大摆动角度。角度越小越接近参考 T-Pose，4° 时 125 个样本仍会真正经过评分器并四舍五入到 100 分。")]
        [Range(0f, 30f)] public float fullScoreRoundMaxRotation = 4f;
        [Header("六档结算预览（只在自动演示中方便验收）")]
        [Tooltip("Play 中按主键盘 1～6，可直接预览 0～5 星各档结算；不会影响真实数据接入。")]
        public bool allowTierPreview = true;
        [Min(2f)] public float tierPreviewHold = 4.2f;

        const float W = 480f;
        const float H = 540f;
        // 六个示意分数分别落在 0～5 星区间内；只管预览结算样式，不参与真实成绩计算。
        static readonly float[] TierPreviewScores = { 0.06f, 0.22f, 0.42f, 0.62f, 0.82f, 0.92f };

        readonly Joint[] referencePose = new Joint[12];
        readonly Joint[] livePose = new Joint[12];
        readonly DanceTotalScore roundScore = new DanceTotalScore();
        float roundStartedAt;
        int nextSampleIndex;
        int sampleSlots;
        float sampleStep;
        float resultStartedAt;
        bool showingFinalResult;
        int roundNumber;
        bool fullScoreDemoRound;
        bool previewingTier;
        float previewStartedAt;
        int previewStars;
        bool externalManaged;
        float managedRotation;
        bool referenceReady;
        int perfectCount;
        int goodCount;
        int okCount;
        int missCount;
        int currentCombo;
        int maxCombo;

        public float LastSimilarity { get; private set; }
        public int LastStars { get; private set; }
        /// <summary>上一轮/当前这轮结算出的最终总分 0～1（本轮未结束时为 0 或上一轮值，测试时结合 IsShowingFinalResult 看）。</summary>
        public float LastTotalScore01 { get; private set; }
        public int LastTotalStars { get; private set; }
        public bool IsShowingFinalResult { get { return showingFinalResult; } }
        /// <summary>本轮已经累计到的总分进度（0～1，到一轮结束前只增不减）。</summary>
        public float RunningScore01 { get { return roundScore.RunningPoints01(roundDuration); } }
        /// <summary>本轮目前已采样的时间加权平均分（0～1）。</summary>
        public float RunningAverage01 { get { return roundScore.Average01; } }
        public int RoundSampleCount { get { return roundScore.SampleCount; } }
        public float RoundElapsed { get; private set; }
        /// <summary>这一轮是否是“满分展示轮”（动作更接近 T-Pose，真实评分仍走 PoseMatchEvaluator）。</summary>
        public bool IsFullScoreDemoRound { get { return fullScoreDemoRound; } }
        public bool IsPreviewingTier { get { return previewingTier; } }
        public int PreviewedStars { get { return previewingTier ? previewStars : -1; } }
        public int LastPerfectCount { get; private set; }
        public int LastGoodCount { get; private set; }
        public int LastOkCount { get; private set; }
        public int LastMissCount { get; private set; }
        public int LastMaxCombo { get; private set; }

        void Start()
        {
            if (externalManaged) return;
            EnsureReference();
            BeginRound(Time.unscaledTime);
        }

        /// <summary>
        /// 由整局流程（大厅 → 倒计时 → 游玩 → 结算）调用：只跑一轮，不自动开始下一轮，
        /// 也不响应旧的 1～6 结算预览键。rotationDegrees 决定本轮演示动作幅度，评分仍真实走 PoseMatchEvaluator。
        /// </summary>
        public void StartManagedRound(bool fullScoreMode, float rotationDegrees)
        {
            externalManaged = true;
            EnsureReference();
            roundNumber++;
            fullScoreDemoRound = fullScoreMode;
            managedRotation = Mathf.Clamp(rotationDegrees, 0f, 180f);
            roundScore.Reset();
            showingFinalResult = false;
            previewingTier = false;
            roundStartedAt = Time.unscaledTime;
            sampleSlots = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(0.1f, roundDuration) / Mathf.Max(0.03f, evaluateInterval)));
            sampleStep = Mathf.Max(0.1f, roundDuration) / sampleSlots;
            nextSampleIndex = 0;
            RoundElapsed = 0f;
            LastTotalScore01 = 0f;
            LastTotalStars = 0;
            LastPerfectCount = 0;
            LastGoodCount = 0;
            LastOkCount = 0;
            LastMissCount = 0;
            LastMaxCombo = 0;
            ResetJudgementTracking();
            if (starWidget != null) starWidget.ResetForNewRound();
            if (ratingIsland != null) ratingIsland.ShowScore(0f);
            Evaluate(0f, 0f, false);
        }

        void EnsureReference()
        {
            if (referenceReady) return;
            BuildReference();
            referenceReady = true;
        }

        void ResetJudgementTracking()
        {
            perfectCount = 0;
            goodCount = 0;
            okCount = 0;
            missCount = 0;
            currentCombo = 0;
            maxCombo = 0;
        }

        void Update()
        {
            if (starWidget == null) return;
            float now = Time.unscaledTime;

            // 验收快捷入口：1→MISS(0星) … 6→EXCELLENT(5星，92分普通档)；不会触发100分满分专属层。
            if (!externalManaged && allowTierPreview && Keyboard.current != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame) StartTierPreview(0, now);
                else if (Keyboard.current.digit2Key.wasPressedThisFrame) StartTierPreview(1, now);
                else if (Keyboard.current.digit3Key.wasPressedThisFrame) StartTierPreview(2, now);
                else if (Keyboard.current.digit4Key.wasPressedThisFrame) StartTierPreview(3, now);
                else if (Keyboard.current.digit5Key.wasPressedThisFrame) StartTierPreview(4, now);
                else if (Keyboard.current.digit6Key.wasPressedThisFrame) StartTierPreview(5, now);
            }

            if (previewingTier)
            {
                if (now - previewStartedAt >= Mathf.Max(2f, tierPreviewHold))
                {
                    previewingTier = false;
                    BeginRound(now);
                }
                return;
            }

            if (showingFinalResult)
            {
                if (!externalManaged && now - resultStartedAt >= Mathf.Max(0f, resultHold)) BeginRound(now);
                return;
            }

            // Demo 用固定的采样时间表：即使机器卡顿、帧率下降，也按名义采样间隔在对应时间点补算，
            // 每个采样权重相等。这样每轮 10 秒的最终结果都是确定的（满分演示轮 100 分，常规轮 92 分），
            // 不受帧率随机影响。
            // 调度的是每个区间的中点（0.5*step, 1.5*step, ...），中点和正好等于积分。
            int guard = 0;
            while (!showingFinalResult && nextSampleIndex < sampleSlots &&
                   now >= roundStartedAt + (nextSampleIndex + 0.5f) * sampleStep)
            {
                float sampleTime = (nextSampleIndex + 0.5f) * sampleStep;
                RoundElapsed = sampleTime;
                float phase = Mathf.Clamp01(sampleTime / Mathf.Max(0.1f, roundDuration));
                float tri = 1f - Mathf.Abs(phase * 2f - 1f);   // 0 → 1 → 0
                float eased = tri * tri * (3f - 2f * tri);
                float roundRotation = externalManaged
                    ? managedRotation
                    : (fullScoreDemoRound ? fullScoreRoundMaxRotation : maxRotation);
                Evaluate(roundRotation * eased, sampleStep, true);
                nextSampleIndex++;
                guard++;
                if (nextSampleIndex >= sampleSlots)
                {
                    RoundElapsed = roundDuration;
                    FinishRound(now);
                    break;
                }
                if (guard > sampleSlots + 2) break;
            }
        }

        void StartTierPreview(int stars, float now)
        {
            stars = Mathf.Clamp(stars, 0, 5);
            float sample = TierPreviewScores[stars];
            previewingTier = true;
            previewStartedAt = now;
            previewStars = stars;
            showingFinalResult = false;
            LastSimilarity = sample;
            LastStars = stars;
            LastTotalScore01 = sample;
            LastTotalStars = stars;
            if (starWidget != null) starWidget.PreviewSettlementAtScore(sample);
            if (ratingIsland != null)
            {
                ratingIsland.ShowScore(sample);
                ratingIsland.PlaySettlementPulse();
            }
            Debug.Log("[DanceScore] TIER_PREVIEW stars=" + stars + " sampleScore=" + Mathf.RoundToInt(sample * 100f) +
                      " (press 1-6 while in Play)");
        }

        void BeginRound(float now)
        {
            roundNumber++;
            // 第 1 轮先演示满分：竖条会真正填到 100% 并触发满分管特效。
            // 第 2 轮回到 55° 的常规演示（92 分）：途中仍能看到 4 星 → 5 星。
            fullScoreDemoRound = alternateFullScoreRound && (roundNumber % 2 == 1);
            roundScore.Reset();
            showingFinalResult = false;
            ResetJudgementTracking();
            LastPerfectCount = 0;
            LastGoodCount = 0;
            LastOkCount = 0;
            LastMissCount = 0;
            LastMaxCombo = 0;
            roundStartedAt = now;
            sampleSlots = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(0.1f, roundDuration) / Mathf.Max(0.03f, evaluateInterval)));
            sampleStep = Mathf.Max(0.1f, roundDuration) / sampleSlots;
            nextSampleIndex = 0;
            RoundElapsed = 0f;
            LastTotalScore01 = 0f;
            LastTotalStars = 0;
            if (starWidget != null) starWidget.ShowTotalScore(0f);
            // 第一帧只作为画面起始：顶部灵动岛显示 T-Pose 的即时评语，不计入总分时长。
            Evaluate(0f, 0f, false);
        }

        void Evaluate(float angleDegrees, float sampleWeightSeconds, bool addToRoundTotal)
        {
            BuildLive(angleDegrees);
            PoseMatchResult result = PoseMatchEvaluator.Compare(
                livePose, W / H, referencePose, W / H, 0.5f);
            LastSimilarity = result.similarity;
            LastStars = result.stars;
            // 跳舞过程中顶部仍是即时评语；左侧改为整轮总分进度，二者不再互相覆盖。
            if (ratingIsland != null && !showingFinalResult) ratingIsland.ShowScore(result.similarity);

            if (addToRoundTotal)
            {
                roundScore.AddSample(result.similarity, sampleWeightSeconds);
                // 与可行性方案一致的单次判定档位；用于结算成绩单的分项统计，不改变相似度和总分算法。
                if (result.similarity >= 0.85f)
                {
                    perfectCount++;
                    currentCombo++;
                    if (currentCombo > maxCombo) maxCombo = currentCombo;
                }
                else if (result.similarity >= 0.70f)
                {
                    goodCount++;
                    currentCombo++;
                    if (currentCombo > maxCombo) maxCombo = currentCombo;
                }
                else if (result.similarity >= 0.55f)
                {
                    okCount++;
                    currentCombo++;
                    if (currentCombo > maxCombo) maxCombo = currentCombo;
                }
                else
                {
                    missCount++;
                    currentCombo = 0;
                }
                if (starWidget != null)
                    starWidget.ShowTotalScore(roundScore.RunningPoints01(Mathf.Max(0.1f, roundDuration)));
            }
        }

        void FinishRound(float now)
        {
            int total100 = roundScore.Total100;
            float final01 = total100 / 100f;
            LastTotalScore01 = final01;
            LastTotalStars = PoseMatchEvaluator.SimilarityToStars(final01);
            LastPerfectCount = perfectCount;
            LastGoodCount = goodCount;
            LastOkCount = okCount;
            LastMissCount = missCount;
            LastMaxCombo = maxCombo;
            showingFinalResult = true;
            resultStartedAt = now;

            // 结算：左侧显示最终总分；顶部也切到最终总分的评语，避免“最后一眼即时分”和总分看起来互相矛盾。
            if (starWidget != null) starWidget.ShowTotalScore(final01);
            if (ratingIsland != null) ratingIsland.ShowScore(final01);
            // 一点结算特效：左侧窄条向上扫光 + 点亮星星从下到上逐颗闪一下；顶部胶囊再轻弹一次。
            if (starWidget != null) starWidget.PlaySettlementEffect();
            if (ratingIsland != null) ratingIsland.PlaySettlementPulse();
            Debug.Log("[DanceScore] ROUND_FINAL round=" + roundNumber +
                      " mode=" + (fullScoreDemoRound ? "FULL_SCORE_DEMO" : "NORMAL") +
                      " total100=" + roundScore.Total100 +
                      " stars=" + LastTotalStars + " samples=" + roundScore.SampleCount +
                      " weightedAverage=" + roundScore.Average01.ToString("F4") +
                      " perfect=" + LastPerfectCount + " good=" + LastGoodCount +
                      " ok=" + LastOkCount + " miss=" + LastMissCount + " maxCombo=" + LastMaxCombo);
        }

        void BuildReference()
        {
            // T-Pose：两臂水平侧平举，两腿自然向下，躯干竖直。
            Vector2 ls = new Vector2(183f, 150f);
            Vector2 rs = new Vector2(297f, 150f);
            Vector2 lh = new Vector2(209f, 300f);
            Vector2 rh = new Vector2(271f, 300f);
            Set(referencePose, 0, ls); Set(referencePose, 1, rs);
            Set(referencePose, 2, new Vector2(lsx(ls, -82f), 150f));
            Set(referencePose, 3, new Vector2(rsx(rs, 82f), 150f));
            Set(referencePose, 4, new Vector2(lsx(ls, -82f - 70f), 150f));
            Set(referencePose, 5, new Vector2(rsx(rs, 82f + 70f), 150f));
            Set(referencePose, 6, lh); Set(referencePose, 7, rh);
            Set(referencePose, 8, new Vector2(lh.x, 404f));
            Set(referencePose, 9, new Vector2(rh.x, 404f));
            Set(referencePose, 10, new Vector2(lh.x, 510f));
            Set(referencePose, 11, new Vector2(rh.x, 510f));
        }

        static float lsx(Vector2 p, float dx) { return p.x + dx; }
        static float rsx(Vector2 p, float dx) { return p.x + dx; }

        void BuildLive(float theta)
        {
            // 躯干和参考一致。
            Vector2 ls = new Vector2(183f, 150f);
            Vector2 rs = new Vector2(297f, 150f);
            Vector2 lh = new Vector2(209f, 300f);
            Vector2 rh = new Vector2(271f, 300f);

            // 左臂从正左逐渐向上/向右旋转；右臂从正右向上/向左旋转。
            Vector2 le = End(ls, 180f - theta, 82f);
            Vector2 lw = End(le, 180f - theta, 70f);
            Vector2 re = End(rs, theta, 82f);
            Vector2 rw = End(re, theta, 70f);

            // 左腿从正下向外（左）旋转，右腿向外（右）旋转；两段同角，保证余弦相似度就是 cos(theta)。
            Vector2 lk = End(lh, 270f - theta, 104f);
            Vector2 la = End(lk, 270f - theta, 106f);
            Vector2 rk = End(rh, 270f + theta, 104f);
            Vector2 ra = End(rk, 270f + theta, 106f);

            Set(livePose, 0, ls); Set(livePose, 1, rs);
            Set(livePose, 2, le); Set(livePose, 3, re);
            Set(livePose, 4, lw); Set(livePose, 5, rw);
            Set(livePose, 6, lh); Set(livePose, 7, rh);
            Set(livePose, 8, lk); Set(livePose, 9, rk);
            Set(livePose, 10, la); Set(livePose, 11, ra);
        }

        static Vector2 End(Vector2 start, float angleDeg, float length)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            return new Vector2(
                start.x + Mathf.Cos(rad) * length,
                start.y - Mathf.Sin(rad) * length);
        }

        static void Set(Joint[] target, int index, Vector2 pixel)
        {
            target[index] = new Joint
            {
                x = pixel.x / W,
                y = pixel.y / H,
                conf = 1f
            };
        }
    }
}
