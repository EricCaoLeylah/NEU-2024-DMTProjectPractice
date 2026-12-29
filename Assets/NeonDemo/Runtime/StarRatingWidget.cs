using UnityEngine;
using UnityEngine.UI;

namespace JustDanceLab.NeonDemo
{
    /// <summary>
    /// 屏幕左侧的整轮总分显示，只包含两样东西：
    /// 1）五颗竖排星星（从最下面一颗开始，由下往上点亮）；2）一根按总分进度连续填充的窄竖条。
    /// 这里显示的是整轮舞蹈累计的总分分位，不再显示某一帧姿态的即时星数。
    /// 顶部评语由独立的 RatingIslandWidget 负责，不在这块面板里。
    /// 星级越高，星星辉光、呼吸幅度、星屑数量/速度越强。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StarRatingWidget : MonoBehaviour
    {
        [Header("左侧五颗星与整轮总分竖条（由搭建脚本绑定）")]
        public Image[] starBacks = new Image[5];
        public Image[] starFills = new Image[5];
        public Image[] starGlows = new Image[5];
        public Image[] sparkles = new Image[0];
        public Image progressTrack;
        public Image progressFill;
        public Image progressCap;
        [Tooltip("结算时从竖条底部扫到顶部的一束柔光，只在一轮结束后的结算特效期间显示。")]
        public Image settlementSweep;
        [Tooltip("结算时在整列星星和竖条后方亮起的柔和光晕（临时元素，不是常驻底板）。")]
        public Image settlementHalo;
        [Tooltip("结算时从评分条后方展开并缓缓旋转的放射星芒（临时元素）。")]
        public Image settlementRays;
        [Tooltip("结算时五颗星各自向外扩散的柔环，按下标从最下面一颗到最上面一颗依次播放。")]
        public Image[] settlementRings = new Image[0];
        [Tooltip("总分真正达到 100% 时，竖条顶端绽放的一枚四角星芒。")]
        public Image fullScoreFlare;
        [Tooltip("进度条底/顶在星级根节点局部坐标里的 Y 值，用于把光点放在当前液面处。")]
        public float progressBottomY = -310f;
        public float progressTopY = 310f;
        [Tooltip("进度条每秒钟最多增长/回落多少比例（1=从空到满约 1 秒）。")]
        [Min(0.05f)] public float progressUnitsPerSecond = 0.9f;

        [Header("星级配色与文案（下标为星数 0～5；仅决定星级颜色）")]
        public Color[] tierColors =
        {
            new Color(1.00f, 0.34f, 0.42f, 1f),
            new Color(0.58f, 0.72f, 1.00f, 1f),
            new Color(0.30f, 0.82f, 1.00f, 1f),
            new Color(0.34f, 1.00f, 0.77f, 1f),
            new Color(1.00f, 0.80f, 0.28f, 1f),
            new Color(1.00f, 0.90f, 0.34f, 1f)
        };
        public Color emptyStarColor = new Color(0.55f, 0.63f, 0.82f, 0.28f);

        [Header("动效时长（unscaled，不受 timeScale 影响）")]
        [Min(0.05f)] public float starPopDuration = 0.38f;
        [Min(0f)] public float starStagger = 0.065f;
        [Tooltip("五星普通结算的总时长（秒）；0～4 星按档位自动缩短，真正做到 100 分时还会叠加满分特效。")]
        [Min(0.2f)] public float settlementDuration = 2.0f;
        [Tooltip("真正拿到 100 分时的满分特效时长（秒）：竖条全亮、顶端星芒绽放、五颗星一起呼吸。")]
        [Min(0.4f)] public float fullScoreDuration = 2.8f;

        readonly float[] starClocks = new float[5];
        float[] sparkleAge = new float[0];
        float[] sparkleLife = new float[0];
        float[] sparkleSize = new float[0];
        float[] sparkleSpin = new float[0];
        float[] sparkleAngle = new float[0];
        float[] sparklePhase = new float[0];
        bool[] sparkleAlive = new bool[0];
        Vector2[] sparkleStart = new Vector2[0];
        Vector2[] sparkleVelocity = new Vector2[0];
        Color[] sparkleColor = new Color[0];

        System.Random rng;
        int sparkleCursor;
        int displayedStars = -1;
        float targetProgress;
        float currentProgress;
        float ambientTime;
        bool settlementActive;
        float settlementAge;
        Color settlementTint = Color.white;
        bool fullScoreActive;
        float fullScoreAge;
        bool fullScoreArmed = true;
        int settlementStars;
        float settlementActiveDuration = 2f;
        int settlementSparkleWave;
        float nextSettlementSparkleAt;
        int fullScoreSparkleWave;

        public int DisplayedStars => displayedStars;
        public float DisplayedProgress => currentProgress;
        public float DisplayedTotalScore01 => currentProgress;
        public bool IsSettlementPlaying => settlementActive;
        public float SettlementProgress => settlementActive ? Mathf.Clamp01(settlementAge / Mathf.Max(0.05f, settlementActiveDuration)) : 0f;
        public bool IsFullScorePlaying => fullScoreActive;
        public float FullScoreProgress => fullScoreActive ? Mathf.Clamp01(fullScoreAge / Mathf.Max(0.05f, fullScoreDuration)) : 0f;
        public int SettlementStars => settlementStars;
        public int SettlementSparkleWavesLaunched => settlementSparkleWave;
        public int FullScoreSparkleWavesLaunched => fullScoreSparkleWave;

        void Awake()
        {
            rng = new System.Random(20261224);
            int n = sparkles != null ? sparkles.Length : 0;
            sparkleAge = new float[n];
            sparkleLife = new float[n];
            sparkleSize = new float[n];
            sparkleSpin = new float[n];
            sparkleAngle = new float[n];
            sparklePhase = new float[n];
            sparkleAlive = new bool[n];
            sparkleStart = new Vector2[n];
            sparkleVelocity = new Vector2[n];
            sparkleColor = new Color[n];
            for (int i = 0; i < n; i++) if (sparkles[i] != null) sparkles[i].enabled = false;
            if (progressFill != null) progressFill.fillAmount = 0f;
            if (progressCap != null) progressCap.enabled = false;
            if (settlementSweep != null) settlementSweep.enabled = false;
            if (settlementHalo != null) settlementHalo.enabled = false;
            if (settlementRays != null) settlementRays.enabled = false;
            if (settlementRings != null) for (int i = 0; i < settlementRings.Length; i++) if (settlementRings[i] != null) settlementRings[i].enabled = false;
            if (fullScoreFlare != null) fullScoreFlare.enabled = false;
        }

        /// <summary>
        /// 兼容旧调用名：传入的是总分进度/总分 0～1（不是单帧即时分）。
        /// 等价于 ShowTotalScore，内部四舍五入成 0～5 星，竖条连续填充而不按整星跳格。
        /// </summary>
        public void ShowScore(float similarity)
        {
            ShowTotalScore(similarity);
        }

        /// <summary>
        /// 显示整轮总分（0～1）。stars = 四舍五入后的总星数；竖向进度 = 总分连续值。
        /// 只有星数真的改变时才重播星星弹出与星屑。demo 一半时传“已累计的总分进度”，
        /// 本轮结束时传“最终平均总分”，这样结束时竖条和星星正好是最后总分。
        /// </summary>
        public void ShowTotalScore(float totalScore01)
        {
            totalScore01 = Mathf.Clamp01(totalScore01);
            if (rng == null) Awake();
            int stars = PoseMatchEvaluator.SimilarityToStars(totalScore01);
            bool starsChanged = stars != displayedStars;
            targetProgress = totalScore01;

            // 只有真正的 100 分（0～100 取整后）才触发“满分”效果。92 分五星永远不会伪装成 100%。
            bool isFullScore = totalScore01 >= 0.9995f;
            if (!isFullScore)
            {
                fullScoreArmed = true;
                if (fullScoreActive || totalScore01 <= 0.0001f) HideFullScoreEffect();
            }
            bool triggerFullScore = isFullScore && fullScoreArmed;
            if (triggerFullScore) fullScoreArmed = false;

            if (starsChanged)
            {
                int oldStars = displayedStars;
                displayedStars = stars;
                Color tier = tierColors[Mathf.Min(stars, tierColors.Length - 1)];

                for (int i = 0; i < starClocks.Length; i++)
                {
                    bool on = i < stars;
                    starFills[i].enabled = on;
                    starFills[i].rectTransform.localScale = Vector3.one * 0.01f;
                    starGlows[i].enabled = on;
                    starGlows[i].color = new Color(tier.r, tier.g, tier.b, 0f);
                    starBacks[i].color = emptyStarColor;
                    starClocks[i] = -(i * starStagger);
                }

                BlastSparkles(stars, oldStars, tier);
            }

            if (triggerFullScore) BeginFullScoreEffect();
        }

        /// <summary>
        /// 演示/验收入口：把总分和进度条瞬间切到指定分数，再播放该星级的独立结算档位。
        /// 正式游戏不需要调用它；正常流程仍是 ShowTotalScore(final) 后 PlaySettlementEffect()。
        /// </summary>
        public void PreviewSettlementAtScore(float totalScore01)
        {
            if (rng == null) Awake();
            totalScore01 = Mathf.Clamp01(totalScore01);
            ShowTotalScore(totalScore01);
            currentProgress = targetProgress;
            if (progressFill != null) progressFill.fillAmount = currentProgress;
            PlaySettlementEffect();
        }

        /// <summary>直接设置星级 0～5；竖条目标为 stars/5。演示/真实总分优先用 ShowTotalScore。</summary>
        public void ShowStars(int stars)
        {
            stars = Mathf.Clamp(stars, 0, 5);
            ShowTotalScore(stars / 5f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            ambientTime += dt;
            if (displayedStars < 0) return;
            // 特效每帧叠加在这条基准色之上；先恢复，避免上一帧的满分量色残留到普通状态。
            if (progressFill != null) progressFill.color = Color.white;

            int colorIndex = Mathf.Min(displayedStars, tierColors.Length - 1);
            Color tier = tierColors[colorIndex];
            float level = displayedStars > 0 ? (displayedStars - 1) / 4f : 0f; // 1星→0，5星→1

            // 五颗星：基础弹出对所有星级一致，辉光/呼吸幅度随星级明显增强。
            for (int i = 0; i < 5; i++)
            {
                if (i >= displayedStars)
                {
                    if (starFills[i] != null) starFills[i].enabled = false;
                    if (starGlows[i] != null) starGlows[i].enabled = false;
                    continue;
                }

                starClocks[i] += dt;
                float ct = starClocks[i];
                float t = Mathf.Clamp01(ct / Mathf.Max(0.05f, starPopDuration));
                float pop = ct <= 0f ? 0f : EaseOutBack(t);
                float scale = ct <= 0f ? 0.001f : Mathf.LerpUnclamped(0.35f, 1f, pop);
                if (t >= 1f)
                {
                    float amp = Mathf.Lerp(0.010f, 0.050f, level);
                    scale = 1f + amp * Mathf.Sin(ambientTime * (2.5f + level * 2.2f) + i * 0.66f);
                }
                starFills[i].rectTransform.localScale = new Vector3(scale, scale, 1f);

                float pulse = 0.5f + 0.5f * Mathf.Sin(ambientTime * (2.4f + level * 1.8f) + i * 0.85f);
                Color fc = Color.Lerp(tier, Color.white, level * 0.10f * pulse);
                fc.a = Mathf.Clamp01(ct / 0.07f);
                starFills[i].color = fc;

                float glowBase = Mathf.Lerp(0.075f, 0.46f, level);
                float glowScale = Mathf.Lerp(1.26f, 1.84f, level) + Mathf.Lerp(0.025f, 0.105f, level) * pulse;
                starGlows[i].rectTransform.localScale = new Vector3(glowScale, glowScale, 1f);
                float glowAlpha = glowBase * (0.68f + 0.32f * pulse) * Mathf.Clamp01(ct / 0.16f);
                starGlows[i].color = new Color(tier.r, tier.g, tier.b, glowAlpha);
            }

            // 竖向进度条：连续代表整轮总分 0～100%（不再只能停在 1/5、2/5…整星刻度）。
            // 光点跟随当前总分液面；最终结算时液面到达本轮最终总分。
            currentProgress = Mathf.MoveTowards(currentProgress, targetProgress, dt * progressUnitsPerSecond);
            if (progressFill != null) progressFill.fillAmount = currentProgress;
            if (progressCap != null)
            {
                bool showCap = currentProgress > 0.001f;
                progressCap.enabled = showCap;
                if (showCap)
                {
                    float capY = Mathf.Lerp(progressBottomY, progressTopY, currentProgress);
                    progressCap.rectTransform.anchoredPosition = new Vector2(
                        progressFill.rectTransform.anchoredPosition.x, capY);
                    float capPulse = 0.5f + 0.5f * Mathf.Sin(ambientTime * (2.8f + level * 2.4f));
                    float capScale = Mathf.Lerp(0.86f, 1.22f, level) + Mathf.Lerp(0.04f, 0.16f, level) * capPulse;
                    progressCap.rectTransform.localScale = new Vector3(capScale, capScale, 1f);
                    Color capColor = Color.Lerp(tier, Color.white, 0.35f + level * 0.20f);
                    capColor.a = Mathf.Lerp(0.35f, 0.86f, level) * (0.72f + 0.28f * capPulse);
                    progressCap.color = capColor;
                }
            }

            UpdateSettlement(dt, tier, level);
            UpdateFullScore(dt, tier, level);
            UpdateSparkles(dt);
        }

        /// <summary>
        /// 一轮结束的结算庆祝：点亮中的星星从下到上依次鼓一下、辉光加亮并扩散星环，
        /// 竖条两段柔光向上扫过，星屑分四波向右上方喷出；背后再亮起旋转星芒和临时光晕。
        /// 不改变总分、星数，也不引入 DOTween。由 StarRatingDemoAnimator.FinishRound 在最终总分确定后调用。
        /// </summary>
        public void PlaySettlementEffect()
        {
            if (rng == null) Awake();
            if (displayedStars < 0) return;
            settlementActive = true;
            settlementAge = 0f;
            settlementStars = Mathf.Clamp(displayedStars, 0, 5);
            settlementActiveDuration = Mathf.Max(0.2f, settlementDuration * TierDurationScale(settlementStars));
            settlementSparkleWave = 0;
            nextSettlementSparkleAt = 0f;
            settlementTint = tierColors[Mathf.Min(Mathf.Max(0, displayedStars), tierColors.Length - 1)];
            if (settlementSweep != null)
            {
                settlementSweep.enabled = true;
                Color clear = settlementTint;
                clear.a = 0f;
                settlementSweep.color = clear;
            }
            if (settlementHalo != null)
            {
                settlementHalo.enabled = true;
                Color clear = settlementTint;
                clear.a = 0f;
                settlementHalo.color = clear;
            }
            if (settlementRays != null)
            {
                settlementRays.enabled = TierRayAlpha(settlementStars) > 0.001f;
                Color clear = settlementTint;
                clear.a = 0f;
                settlementRays.color = clear;
                settlementRays.rectTransform.localRotation = Quaternion.identity;
                settlementRays.rectTransform.localScale = Vector3.one * 0.72f;
            }
            if (settlementRings != null)
                for (int i = 0; i < settlementRings.Length; i++) if (settlementRings[i] != null) settlementRings[i].enabled = false;
        }

        /// <summary>
        /// 整局流程开始新一首歌时使用：立刻清空分数、星数和全部临时庆祝层，
        /// 不播放降星/脉冲，也不等待竖条慢慢退回去。不会改变正常 ShowTotalScore 的行为。
        /// </summary>
        public void ResetForNewRound()
        {
            if (rng == null) Awake();
            fullScoreActive = false;
            fullScoreAge = 0f;
            HideFullScoreEffect();
            settlementActive = false;
            settlementAge = 0f;
            settlementStars = 0;
            settlementSparkleWave = 0;
            fullScoreSparkleWave = 0;
            StopSettlementVisuals();
            fullScoreArmed = true;

            targetProgress = 0f;
            currentProgress = 0f;
            if (progressFill != null) progressFill.fillAmount = 0f;
            if (progressCap != null) progressCap.enabled = false;

            displayedStars = 0;
            Color tier = tierColors[0];
            for (int i = 0; i < starFills.Length; i++)
            {
                if (starFills[i] != null)
                {
                    starFills[i].enabled = false;
                    starFills[i].rectTransform.localScale = Vector3.one * 0.01f;
                }
                if (starGlows[i] != null)
                {
                    starGlows[i].enabled = false;
                    starGlows[i].color = new Color(tier.r, tier.g, tier.b, 0f);
                }
                if (starBacks[i] != null) starBacks[i].color = emptyStarColor;
                starClocks[i] = -(i * starStagger);
            }

            for (int i = 0; i < sparkles.Length; i++)
            {
                sparkleAlive[i] = false;
                if (sparkles[i] != null)
                {
                    sparkles[i].enabled = false;
                    sparkles[i].rectTransform.localScale = Vector3.one * 0.01f;
                }
            }
        }

        void UpdateSettlement(float dt, Color tier, float level)
        {
            if (!settlementActive) return;
            settlementAge += dt;
            float u = settlementAge / Mathf.Max(0.05f, settlementActiveDuration);
            if (u >= 1f)
            {
                settlementActive = false;
                StopSettlementVisuals();
                return;
            }

            // 高星级多波、低星级少波：星屑不是一下全撒完，而是连续向右上方喷出。
            int waveCount = TierSparkleWaveCount(settlementStars);
            while (settlementSparkleWave < waveCount && settlementAge >= nextSettlementSparkleAt)
            {
                int count = TierSparkleCount(settlementStars, settlementSparkleWave);
                float energy = Mathf.Lerp(0.72f, 1f, (settlementStars - 1) / 4f);
                BlastCelebrationSparkles(count, settlementTint, energy);
                settlementSparkleWave++;
                nextSettlementSparkleAt += 0.26f;
            }

            float env = Mathf.Sin(u * Mathf.PI);
            float envSoft = Mathf.Pow(Mathf.Clamp01(env), 0.72f);
            if (settlementSweep != null && progressFill != null)
            {
                // 4～5星才双段扫光；低星级单段、更暗，避免“低分也很盛大”。
                int passes = TierSweepPasses(settlementStars);
                float passTime = Mathf.Repeat(u * passes, 1f);
                float passIndex = Mathf.Floor(u * passes);
                float passStrength = passes > 1 ? Mathf.Lerp(1f, 0.72f, Mathf.Clamp01(passIndex)) : 1f;
                float passEnv = Mathf.Sin(passTime * Mathf.PI);
                float travel = Mathf.SmoothStep(0f, 1f, passTime);
                settlementSweep.rectTransform.anchoredPosition = new Vector2(
                    progressFill.rectTransform.anchoredPosition.x,
                    Mathf.Lerp(progressBottomY, progressTopY, travel));
                float sweepScale = 1f + 0.25f * passEnv;
                settlementSweep.rectTransform.localScale = new Vector3(sweepScale, sweepScale, 1f);
                Color sc = Color.Lerp(settlementTint, Color.white, 0.82f);
                sc.a = TierSweepAlpha(settlementStars) * Mathf.Pow(Mathf.Clamp01(passEnv), 0.62f) * passStrength;
                settlementSweep.color = sc;
            }

            if (settlementHalo != null)
            {
                float haloScale = 1f + 0.05f * envSoft;
                settlementHalo.rectTransform.localScale = new Vector3(haloScale, haloScale, 1f);
                Color hc = Color.Lerp(settlementTint, new Color(1f, 0.94f, 0.78f, 1f), 0.38f);
                hc.a = TierHaloAlpha(settlementStars) * envSoft;
                settlementHalo.color = hc;
            }

            if (settlementRays != null)
            {
                float raysIntro = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(settlementAge / 0.22f));
                float raysOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.24f));
                float raysEnv = raysIntro * raysOut;
                float raysAlpha = TierRayAlpha(settlementStars) * raysEnv;
                settlementRays.enabled = raysAlpha > 0.001f;
                settlementRays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 26f * settlementAge);
                float raysScale = Mathf.Lerp(0.72f, 1.08f, 1f - Mathf.Pow(1f - u, 2.6f));
                settlementRays.rectTransform.localScale = new Vector3(raysScale, raysScale, 1f);
                Color rc = Color.Lerp(settlementTint, new Color(1f, 0.95f, 0.80f, 1f), 0.42f);
                rc.a = raysAlpha;
                settlementRays.color = rc;
            }

            // 每颗亮星按 starStagger 的节奏弹出一圈向外扩散的柔环（从最下面一颗开始）。
            if (settlementRings != null)
            {
                float ringDuration = Mathf.Clamp(settlementActiveDuration * 0.28f, 0.40f, 0.70f);
                for (int i = 0; i < settlementRings.Length; i++)
                {
                    Image ring = settlementRings[i];
                    if (ring == null) continue;
                    float wu = (settlementAge - i * starStagger - 0.02f) / ringDuration;
                    if (i >= settlementStars || wu <= 0f || wu >= 1f)
                    {
                        ring.enabled = false;
                        continue;
                    }
                    ring.enabled = true;
                    float rr = Mathf.Clamp01(wu);
                    float ease = 1f - Mathf.Pow(1f - rr, 2f);
                    float ringScale = Mathf.Lerp(0.55f, 2.0f, ease);
                    ring.rectTransform.localScale = new Vector3(ringScale, ringScale, 1f);
                    ring.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 24f * settlementAge + i * 13f);
                    Color rc = Color.Lerp(settlementTint, Color.white, 0.68f);
                    rc.a = 0.82f * Mathf.Clamp01(rr / 0.10f) * Mathf.Pow(1f - rr, 0.90f);
                    ring.color = rc;
                }
            }

            // 星星从下到上依次被结算脉冲点亮：每颗持续一小段，前一颗比后一颗早 starStagger 秒。
            float starPulseDuration = Mathf.Clamp(settlementActiveDuration * 0.32f, 0.38f, 0.64f);
            for (int i = 0; i < settlementStars && i < 5; i++)
            {
                float wu = (settlementAge - i * starStagger) / starPulseDuration;
                if (wu <= 0f || wu >= 1f) continue;
                float pulse = Mathf.Sin(wu * Mathf.PI);
                if (starGlows[i] != null)
                {
                    starGlows[i].rectTransform.localScale *= 1f + 0.78f * pulse;
                    Color gc = starGlows[i].color;
                    gc = Color.Lerp(gc, new Color(1f, 0.98f, 0.82f, 1f), 0.28f * pulse);
                    gc.a = Mathf.Clamp01(gc.a + 0.52f * pulse);
                    starGlows[i].color = gc;
                }
                if (starFills[i] != null)
                {
                    starFills[i].rectTransform.localScale *= 1f + 0.30f * pulse;
                    Color fc = Color.Lerp(starFills[i].color, Color.white, 0.24f * pulse);
                    fc.a = starFills[i].color.a;
                    starFills[i].color = fc;
                }
            }

            if (progressCap != null && progressCap.enabled)
            {
                progressCap.rectTransform.localScale *= 1f + 0.44f * envSoft;
                Color cc = progressCap.color;
                cc.a = Mathf.Clamp01(cc.a + 0.25f * envSoft);
                progressCap.color = cc;
            }
        }

        void StopSettlementVisuals()
        {
            if (settlementSweep != null) settlementSweep.enabled = false;
            if (settlementRings != null)
                for (int i = 0; i < settlementRings.Length; i++) if (settlementRings[i] != null) settlementRings[i].enabled = false;
            if (settlementHalo != null && !fullScoreActive) settlementHalo.enabled = false;
            if (settlementRays != null && !fullScoreActive) settlementRays.enabled = false;
        }

        static float TierDurationScale(int stars)
        {
            switch (Mathf.Clamp(stars, 0, 5))
            {
                case 0: return 0.45f;
                case 1: return 0.55f;
                case 2: return 0.65f;
                case 3: return 0.775f;
                case 4: return 0.90f;
                default: return 1f;
            }
        }

        static float TierHaloAlpha(int stars)
        {
            switch (Mathf.Clamp(stars, 0, 5))
            {
                case 0: return 0.10f;
                case 1: return 0.15f;
                case 2: return 0.20f;
                case 3: return 0.24f;
                case 4: return 0.27f;
                default: return 0.30f;
            }
        }

        static float TierRayAlpha(int stars)
        {
            switch (Mathf.Clamp(stars, 0, 5))
            {
                case 0: return 0f;
                case 1: return 0f;
                case 2: return 0.10f;
                case 3: return 0.18f;
                case 4: return 0.29f;
                default: return 0.38f;
            }
        }

        static float TierSweepAlpha(int stars)
        {
            switch (Mathf.Clamp(stars, 0, 5))
            {
                case 0: return 0.42f;
                case 1: return 0.55f;
                case 2: return 0.68f;
                case 3: return 0.80f;
                case 4: return 0.90f;
                default: return 0.97f;
            }
        }

        static int TierSweepPasses(int stars)
        {
            return stars >= 4 ? 2 : 1;
        }

        static int TierSparkleWaveCount(int stars)
        {
            switch (Mathf.Clamp(stars, 0, 5))
            {
                case 0: return 0;
                case 1: return 2;
                case 2: return 2;
                case 3: return 3;
                default: return 4;
            }
        }

        static int TierSparkleCount(int stars, int wave)
        {
            switch (Mathf.Clamp(stars, 0, 5))
            {
                case 1: { int[] c = { 6, 5 }; return wave >= 0 && wave < c.Length ? c[wave] : 0; }
                case 2: { int[] c = { 10, 8 }; return wave >= 0 && wave < c.Length ? c[wave] : 0; }
                case 3: { int[] c = { 16, 14, 10 }; return wave >= 0 && wave < c.Length ? c[wave] : 0; }
                case 4: { int[] c = { 24, 22, 18, 16 }; return wave >= 0 && wave < c.Length ? c[wave] : 0; }
                case 5: { int[] c = { 30, 28, 24, 20 }; return wave >= 0 && wave < c.Length ? c[wave] : 0; }
                default: return 0;
            }
        }

        /// <summary>
        /// 结算专用星雨：从五颗星附近向右上方喷出（左边界之外的粒子看不到，所以不再向屏幕外乱飞）。
        /// 多个波次会反复调用，让 2 秒左右的结算期间持续有星星划过。
        /// </summary>
        void BlastCelebrationSparkles(int count, Color tint, float energy)
        {
            if (displayedStars <= 0 || sparkles == null || sparkles.Length == 0) return;
            int stars = Mathf.Clamp(displayedStars, 1, 5);
            float level = (stars - 1) / 4f;
            for (int k = 0; k < count; k++)
            {
                int idx = sparkleCursor++ % sparkles.Length;
                int fromStar = rng.Next(0, stars);
                Vector2 origin = starFills[fromStar].rectTransform.anchoredPosition + new Vector2(
                    ((float)rng.NextDouble() - 0.5f) * 34f,
                    ((float)rng.NextDouble() - 0.5f) * 30f);

                // 约七成向右上方喷成星雨，其余从星星两侧向右掠出。
                bool upward = rng.NextDouble() < 0.72;
                float angleDeg = upward
                    ? Mathf.Lerp(8f, 72f, (float)rng.NextDouble())
                    : Mathf.Lerp(-22f, 18f, (float)rng.NextDouble());
                float speed = (110f + 215f * (float)rng.NextDouble()) * energy * (0.88f + 0.24f * level);
                Vector2 vel = new Vector2(Mathf.Cos(angleDeg * Mathf.Deg2Rad), Mathf.Sin(angleDeg * Mathf.Deg2Rad)) * speed
                    + Vector2.right * 36f;
                float life = 0.72f + (float)rng.NextDouble() * (0.48f + 0.30f * energy);

                sparkleAlive[idx] = true;
                sparkleAge[idx] = 0f;
                sparkleLife[idx] = life;
                sparkleSize[idx] = 13f + (float)rng.NextDouble() * (21f + 10f * energy) + (stars == 5 ? 2f : 0f);
                sparkleSpin[idx] = -280f + (float)rng.NextDouble() * 560f;
                sparkleAngle[idx] = (float)rng.NextDouble() * 360f;
                sparklePhase[idx] = (float)rng.NextDouble() * Mathf.PI * 2f;
                sparkleStart[idx] = origin;
                sparkleVelocity[idx] = vel;
                sparkleColor[idx] = Color.Lerp(tint, Color.white, (float)rng.NextDouble() * 0.88f);

                Image im = sparkles[idx];
                im.enabled = true;
                im.rectTransform.anchoredPosition = origin;
                im.rectTransform.sizeDelta = Vector2.one * sparkleSize[idx];
                im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, sparkleAngle[idx]);
                im.rectTransform.localScale = Vector3.one * 0.01f;
            }
        }

        void BeginFullScoreEffect()
        {
            if (rng == null) Awake();
            if (displayedStars < 5) return;
            fullScoreActive = true;
            fullScoreAge = 0f;
            fullScoreSparkleWave = 0;
            if (fullScoreFlare != null)
            {
                fullScoreFlare.enabled = true;
                fullScoreFlare.color = new Color(1f, 0.98f, 0.82f, 0f);
                fullScoreFlare.rectTransform.localScale = Vector3.one * 0.28f;
                fullScoreFlare.rectTransform.localRotation = Quaternion.identity;
            }
            // 真正满分才额外再撒一把金色星屑；92 分五星不会走到这里。
            BlastCelebrationSparkles(34, new Color(1f, 0.84f, 0.35f, 1f), 1.08f);
        }

        void HideFullScoreEffect()
        {
            fullScoreActive = false;
            fullScoreAge = 0f;
            fullScoreSparkleWave = 0;
            if (fullScoreFlare != null) fullScoreFlare.enabled = false;
            if (settlementHalo != null && !settlementActive) settlementHalo.enabled = false;
            if (settlementRays != null && !settlementActive) settlementRays.enabled = false;
        }

        /// <summary>
        /// 真正达到 100 分时叠加在普通结算之上的专属效果：
        /// 竖条从 0 填满到 100% 后整体泛金、顶端四角星芒绽放、五颗星由下到上一起呼吸发亮。
        /// 普通 92 分五星只走结算扫光，不会触发这里。
        /// </summary>
        void UpdateFullScore(float dt, Color tier, float level)
        {
            if (!fullScoreActive) return;
            fullScoreAge += dt;
            float duration = Mathf.Max(0.2f, fullScoreDuration);
            float u = fullScoreAge / duration;
            if (u >= 1f)
            {
                fullScoreActive = false;
                if (fullScoreFlare != null) fullScoreFlare.enabled = false;
                if (settlementHalo != null && !settlementActive) settlementHalo.enabled = false;
                if (settlementRays != null && !settlementActive) settlementRays.enabled = false;
                return;
            }

            Color gold = new Color(1f, 0.82f, 0.28f, 1f);
            Color ivory = new Color(1f, 0.985f, 0.82f, 1f);
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.12f));
            float fall = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.22f));
            float env = rise * fall;
            float beat = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 5f);
            float beatEnv = env * (0.72f + 0.28f * beat);

            // 满分在普通星屑波次之后继续补两轮金色星雨，让 2.8 秒的后半段也持续热闹。
            while (fullScoreSparkleWave < 2 && fullScoreAge >= 1.05f + fullScoreSparkleWave * 0.56f)
            {
                BlastCelebrationSparkles(fullScoreSparkleWave == 0 ? 30 : 26,
                    new Color(1f, 0.84f, 0.35f, 1f), 1.10f);
                fullScoreSparkleWave++;
            }

            // 整条总分条保持暖金微光，不再只是原先的蓝紫渐变。
            if (progressFill != null)
                progressFill.color = Color.Lerp(Color.white, new Color(1f, 0.93f, 0.68f, 1f), 0.62f * beatEnv);

            // 临时光晕扩大到星光后面，让满分的“亮起来”一眼可见。
            if (settlementHalo != null)
            {
                settlementHalo.enabled = true;
                float ha = Mathf.Max(settlementHalo.color.a, (0.28f + 0.08f * beat) * env);
                Color hc = Color.Lerp(gold, ivory, 0.48f);
                hc.a = ha;
                settlementHalo.color = hc;
                float haloScale = 1.05f + 0.08f * beat * env;
                settlementHalo.rectTransform.localScale = new Vector3(haloScale, haloScale, 1f);
            }

            if (settlementRays != null)
            {
                float rIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.14f));
                float rOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.24f));
                float rEnv = rIn * rOut;
                settlementRays.enabled = rEnv > 0.002f;
                settlementRays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 42f * fullScoreAge);
                float raysScale = 1.02f + 0.09f * beat * env;
                settlementRays.rectTransform.localScale = new Vector3(raysScale, raysScale, 1f);
                Color rc = Color.Lerp(gold, ivory, 0.24f);
                rc.a = Mathf.Max(settlementRays.color.a, (0.34f + 0.10f * beat) * rEnv);
                settlementRays.color = rc;
            }

            // 竖条顶端：四角星芒从小放大、轻转并淡出，只在 100% 满分时出现。
            if (fullScoreFlare != null && progressFill != null)
            {
                float fu = Mathf.Clamp01(u / 0.78f);
                float fenv = Mathf.Sin(fu * Mathf.PI);
                fullScoreFlare.enabled = fenv > 0.002f;
                float pop = Mathf.Sin(Mathf.Clamp01(fu / 0.34f) * Mathf.PI * 0.5f);
                float flareScale = Mathf.Lerp(0.28f, 1.22f, pop) * (1f + 0.10f * fenv);
                fullScoreFlare.rectTransform.localScale = new Vector3(flareScale, flareScale, 1f);
                fullScoreFlare.rectTransform.anchoredPosition = new Vector2(
                    progressFill.rectTransform.anchoredPosition.x, progressTopY + 52f);
                fullScoreFlare.rectTransform.localRotation =
                    Quaternion.Euler(0f, 0f, 14f * Mathf.Sin(fu * Mathf.PI * 2f));
                Color fc = Color.Lerp(ivory, gold, fu);
                fc.a = 0.98f * fenv;
                fullScoreFlare.color = fc;
            }

            // 五颗亮星一起发光，并加一道由下到上的呼吸波；仍保持清楚的星形。
            for (int i = 0; i < displayedStars && i < 5; i++)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 4f - i * 0.62f);
                float p = env * (0.55f + 0.45f * wave);
                if (starFills[i] != null)
                {
                    starFills[i].rectTransform.localScale *= 1f + 0.10f * p;
                    Color fc = Color.Lerp(starFills[i].color, ivory, 0.24f * p);
                    fc.a = starFills[i].color.a;
                    starFills[i].color = fc;
                }
                if (starGlows[i] != null)
                {
                    starGlows[i].rectTransform.localScale *= 1f + 0.34f * p;
                    Color gc = Color.Lerp(starGlows[i].color, gold, 0.36f * p);
                    gc.a = Mathf.Clamp01(starGlows[i].color.a + 0.26f * p);
                    starGlows[i].color = gc;
                }
            }

            if (progressCap != null && progressCap.enabled)
            {
                progressCap.rectTransform.localScale *= 1f + 0.26f * env;
                Color cc = Color.Lerp(progressCap.color, ivory, 0.45f * env);
                cc.a = Mathf.Clamp01(progressCap.color.a + 0.18f * env);
                progressCap.color = cc;
            }
        }

        static int SparkleBudget(int stars)
        {
            switch (stars)
            {
                case 1: return 4;
                case 2: return 7;
                case 3: return 12;
                case 4: return 20;
                case 5: return 34;
                default: return 0;
            }
        }

        void BlastSparkles(int stars, int oldStars, Color tier)
        {
            if (stars <= 0 || sparkles == null || sparkles.Length == 0) return;
            int count = SparkleBudget(stars);
            if (stars < oldStars) count = Mathf.Max(2, count / 2);
            float level = (stars - 1) / 4f;

            for (int k = 0; k < count; k++)
            {
                int idx = sparkleCursor++ % sparkles.Length;
                int fromStar = rng.Next(0, stars);
                Vector2 origin = starFills[fromStar].rectTransform.anchoredPosition;
                Vector2 radial = origin.sqrMagnitude > 0.001f ? origin.normalized : Vector2.up;
                double ang = rng.NextDouble() * Mathf.PI * 2.0;
                float speed = 40f + (float)rng.NextDouble() * (110f + 90f * level);
                Vector2 dir = new Vector2(Mathf.Cos((float)ang), Mathf.Sin((float)ang));
                Vector2 vel = dir * speed + radial * (20f + (float)rng.NextDouble() * (55f + 55f * level)) + Vector2.up * 40f;
                float life = 0.48f + (float)rng.NextDouble() * (0.48f + 0.32f * level);

                sparkleAlive[idx] = true;
                sparkleAge[idx] = 0f;
                sparkleLife[idx] = life;
                sparkleSize[idx] = 11f + (float)rng.NextDouble() * (15f + 11f * level) + (stars == 5 ? 4f : 0f);
                sparkleSpin[idx] = -240f + (float)rng.NextDouble() * 480f;
                sparkleAngle[idx] = (float)rng.NextDouble() * 360f;
                sparklePhase[idx] = (float)rng.NextDouble() * Mathf.PI * 2f;
                sparkleStart[idx] = origin + new Vector2(
                    ((float)rng.NextDouble() - 0.5f) * 30f,
                    ((float)rng.NextDouble() - 0.5f) * 24f);
                sparkleVelocity[idx] = vel;
                sparkleColor[idx] = Color.Lerp(tier, Color.white, (float)rng.NextDouble() * 0.72f);

                Image im = sparkles[idx];
                im.enabled = true;
                im.rectTransform.anchoredPosition = sparkleStart[idx];
                im.rectTransform.sizeDelta = Vector2.one * sparkleSize[idx];
                im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, sparkleAngle[idx]);
                im.rectTransform.localScale = Vector3.one * 0.01f;
            }
        }

        void UpdateSparkles(float dt)
        {
            if (sparkles == null) return;
            for (int i = 0; i < sparkles.Length; i++)
            {
                if (!sparkleAlive[i]) continue;
                sparkleAge[i] += dt;
                float u = sparkleAge[i] / Mathf.Max(0.05f, sparkleLife[i]);
                if (u >= 1f)
                {
                    sparkleAlive[i] = false;
                    sparkles[i].enabled = false;
                    continue;
                }
                float a = sparkleAge[i];
                Vector2 pos = sparkleStart[i] + sparkleVelocity[i] * a + new Vector2(0f, -190f * a * a);
                sparkleAngle[i] += sparkleSpin[i] * dt;
                Image im = sparkles[i];
                im.rectTransform.anchoredPosition = pos;
                im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, sparkleAngle[i]);
                float grow = Mathf.Clamp01(a / 0.12f);
                float shrink = Mathf.Pow(1f - u, 0.62f);
                float twinkle = 0.62f + 0.38f * Mathf.Sin(a * 27f + sparklePhase[i]);
                float scale = Mathf.Max(0.001f, grow * shrink * twinkle);
                im.rectTransform.localScale = new Vector3(scale, scale, 1f);
                Color c = sparkleColor[i];
                c.a = Mathf.Clamp01((1f - u) * 1.55f) * (0.68f + 0.32f * twinkle);
                im.color = c;
            }
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
