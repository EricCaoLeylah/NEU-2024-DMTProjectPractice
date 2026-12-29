using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JustDanceLab.NeonDemo
{
    /// <summary>
    /// 屏幕正上方的独立评语胶囊，类似手机灵动岛。
    /// 主体是 GOOD / GREAT / EXCELLENT 等 TMP 评语，并带自己的装饰层次：
    /// 上标小字 MOVE RATING、两侧星芒、底部强调光线、内外两层发光与星屑。
    /// 不包含左侧的星级或进度条。评语越高：外发光/强调线越亮、星芒和呼吸越明显、星屑越多。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RatingIslandWidget : MonoBehaviour
    {
        [Header("由搭建脚本自动绑定")]
        public Image islandGlow;
        public Image islandBody;
        public TextMeshProUGUI overline;
        public TextMeshProUGUI label;
        public Image ornamentLeft;
        public Image ornamentRight;
        public Image accentLine;
        public Image[] sparkles = new Image[0];

        [Header("评语与配色（下标为星数 0～5）")]
        public string[] tierLabels = { "MISS", "KEEP GOING", "FAIR", "GOOD", "GREAT", "EXCELLENT" };
        public Color[] tierColors =
        {
            new Color(1.00f, 0.34f, 0.42f, 1f),
            new Color(0.58f, 0.72f, 1.00f, 1f),
            new Color(0.30f, 0.82f, 1.00f, 1f),
            new Color(0.34f, 1.00f, 0.77f, 1f),
            new Color(1.00f, 0.80f, 0.28f, 1f),
            new Color(1.00f, 0.90f, 0.34f, 1f)
        };
        [Min(0.05f)] public float changeDuration = 0.48f;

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
        float age = 99f;
        float ambient;
        Material labelGlowMaterial;

        public int DisplayedStars => displayedStars;

        void Awake()
        {
            rng = new System.Random(20261225);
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

            if (label != null)
            {
                label.fontStyle |= FontStyles.Italic;
                label.enableVertexGradient = true;
                labelGlowMaterial = label.fontSharedMaterial;
                if (labelGlowMaterial != null && labelGlowMaterial.HasProperty("_GlowColor"))
                    labelGlowMaterial.EnableKeyword("GLOW_ON");
            }
        }

        public void ShowScore(float similarity)
        {
            ShowStars(PoseMatchEvaluator.SimilarityToStars(similarity));
        }

        public void ShowStars(int stars)
        {
            stars = Mathf.Clamp(stars, 0, 5);
            if (rng == null) Awake();
            if (stars == displayedStars) return;

            int oldStars = displayedStars;
            displayedStars = stars;
            age = 0f;
            Color tier = tierColors[Mathf.Min(stars, tierColors.Length - 1)];
            label.text = tierLabels[Mathf.Min(stars, tierLabels.Length - 1)];
            float level = stars / 5f;
            ApplyLabelGradient(stars, tier, level);
            label.color = Color.white;
            label.rectTransform.localScale = Vector3.one * 0.55f;
            if (accentLine != null) accentLine.rectTransform.localScale = new Vector3(0.2f, 1f, 1f);
            BlastSparkles(stars, oldStars, tier);
        }

        /// <summary>
        /// 结算时的一点同步反馈：胶囊、字面和外圈光晕从当前最终星级重新做一次短促的弹入/呼吸。
        /// 不改文案、不改星数；由 StarRatingDemoAnimator 在结算时与左侧总分特效一起调用。
        /// </summary>
        public void PlaySettlementPulse()
        {
            if (rng == null) Awake();
            if (displayedStars < 0) return;
            age = 0f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            ambient += dt;
            if (displayedStars < 0) return;
            age += dt;

            Color tier = tierColors[Mathf.Min(displayedStars, tierColors.Length - 1)];
            float level = displayedStars / 5f;
            float t = Mathf.Clamp01(age / Mathf.Max(0.05f, changeDuration));

            // 评语越高：起始收得越小、回弹越明显、停留后的呼吸幅度越大。
            float pop = EaseOutBack(t);
            float startScale = Mathf.Lerp(0.88f, 0.68f, level);
            float scale = Mathf.LerpUnclamped(startScale, 1f, pop);
            if (t >= 1f)
            {
                float amp = Mathf.Lerp(0.001f, 0.035f, level);
                scale = 1f + amp * Mathf.Sin(ambient * (1.8f + level * 2.2f));
            }
            transform.localScale = new Vector3(scale, scale, 1f);

            // 灵动岛外壳的染色、外发光和星屑共同随评价强度提升。
            Color bodyTint = Color.Lerp(Color.white, tier, Mathf.Lerp(0.02f, 0.12f, level));
            bodyTint.a = 1f;
            if (islandBody != null) islandBody.color = bodyTint;

            if (islandGlow != null)
            {
                float gp = 0.5f + 0.5f * Mathf.Sin(ambient * (2.2f + level * 2.5f));
                float glowAlpha = Mathf.Lerp(0.055f, 0.58f, level) * (0.68f + 0.32f * gp) * Mathf.Clamp01(age / 0.16f);
                islandGlow.color = new Color(tier.r, tier.g, tier.b, glowAlpha);
                float glowScale = Mathf.Lerp(0.96f, 1.08f, level) + Mathf.Lerp(0.008f, 0.10f, level) * gp;
                islandGlow.rectTransform.localScale = new Vector3(glowScale, glowScale, 1f);
            }

            // 上标小字：随等级逐渐变亮，颜色也稍微染上等级色。
            if (overline != null)
            {
                Color oc = Color.Lerp(new Color(0.68f, 0.75f, 0.92f, 1f), tier, 0.20f + 0.38f * level);
                oc.a = Mathf.Lerp(0.38f, 0.84f, level) * Mathf.Clamp01(age / 0.2f);
                overline.color = oc;
            }

            // 左右星芒：等级越高越大越亮，闪动和摇摆也更明显。
            if (ornamentLeft != null && ornamentRight != null)
            {
                float wave = ambient * (1.7f + level * 2.2f);
                float pL = 0.5f + 0.5f * Mathf.Sin(wave);
                float pR = 0.5f + 0.5f * Mathf.Sin(wave + Mathf.PI * 0.85f);
                Color ornColor = Color.Lerp(tier, Color.white, 0.24f + 0.24f * level);
                float alphaL = Mathf.Lerp(0.28f, 0.96f, level) * (0.62f + 0.38f * pL) * Mathf.Clamp01(age / 0.18f);
                float alphaR = Mathf.Lerp(0.28f, 0.96f, level) * (0.62f + 0.38f * pR) * Mathf.Clamp01(age / 0.18f);
                float sizeL = Mathf.Lerp(0.70f, 1.08f, level) + Mathf.Lerp(0.03f, 0.15f, level) * pL;
                float sizeR = Mathf.Lerp(0.70f, 1.08f, level) + Mathf.Lerp(0.03f, 0.15f, level) * pR;
                ornamentLeft.color = new Color(ornColor.r, ornColor.g, ornColor.b, alphaL);
                ornamentRight.color = new Color(ornColor.r, ornColor.g, ornColor.b, alphaR);
                ornamentLeft.rectTransform.localScale = new Vector3(sizeL, sizeL, 1f);
                ornamentRight.rectTransform.localScale = new Vector3(sizeR, sizeR, 1f);
                float sway = Mathf.Sin(ambient * (1.1f + level * 1.1f));
                ornamentLeft.rectTransform.localRotation = Quaternion.Euler(0f, 0f, sway * (8f + 18f * level));
                ornamentRight.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -sway * (8f + 18f * level) + 12f * level);
            }

            // 底部强调光线：越高级越长、越亮、呼吸越明显（只是装饰线，不是进度条）。
            if (accentLine != null)
            {
                float ap = 0.5f + 0.5f * Mathf.Sin(ambient * (2.4f + level * 2.3f));
                float widthScale = Mathf.Lerp(0.42f, 1.32f, level) * (0.93f + 0.07f * ap);
                accentLine.rectTransform.localScale = new Vector3(widthScale, Mathf.Lerp(0.86f, 1.16f, level), 1f);
                Color ac = Color.Lerp(tier, Color.white, 0.20f + 0.25f * level);
                ac.a = Mathf.Lerp(0.28f, 0.96f, level) * (0.70f + 0.30f * ap) * Mathf.Clamp01(age / 0.2f);
                accentLine.color = ac;
            }

            // 评语本身：淡入 + 回弹；斜体、顶点渐变和材质外发光一起更新。
            float lt = Mathf.Clamp01(age / 0.11f);
            ApplyLabelGradient(displayedStars, tier, level);
            label.color = new Color(1f, 1f, 1f, lt);
            label.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(0.55f, 1f, EaseOutBack(Mathf.Clamp01(age / 0.42f)));

            UpdateSparkles(dt);
        }

        /// <summary>
        /// 主评语的上下渐变：高星是象牙白 → 暖金橙，低星是等级色提亮 → 同色系深色。
        /// 同时更新 TMP 距离场材质的发光色与强度，让高星更亮、低星更克制。
        /// </summary>
        void ApplyLabelGradient(int stars, Color tier, float level)
        {
            if (label == null) return;

            Color top;
            Color bottom;
            if (stars >= 4)
            {
                top = new Color(1f, 0.985f, 0.82f, 1f);
                bottom = stars == 5
                    ? new Color(1f, 0.64f, 0.10f, 1f)
                    : new Color(1f, 0.68f, 0.24f, 1f);
                if (stars == 5)
                {
                    float glint = 0.5f + 0.5f * Mathf.Sin(ambient * 3.8f);
                    top = Color.Lerp(top, Color.white, 0.12f * glint);
                    bottom = Color.Lerp(bottom, new Color(1f, 0.82f, 0.34f, 1f), 0.12f * glint);
                }
            }
            else
            {
                top = Color.Lerp(tier, Color.white, 0.58f);
                bottom = Color.Lerp(tier, Color.black, 0.30f);
            }
            top.a = 1f;
            bottom.a = 1f;
            Color topRight = Color.Lerp(top, bottom, 0.08f);
            Color bottomLeft = Color.Lerp(top, bottom, 0.82f);
            label.enableVertexGradient = true;
            label.colorGradient = new VertexGradient(top, topRight, bottomLeft, bottom);

            if (labelGlowMaterial == null) labelGlowMaterial = label.fontSharedMaterial;
            if (labelGlowMaterial != null && labelGlowMaterial.HasProperty("_GlowColor"))
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(ambient * (1.8f + level * 2.2f));
                Color glowBase = Color.Lerp(tier, Color.white, 0.20f + 0.12f * level);
                if (stars >= 4) glowBase = Color.Lerp(new Color(1f, 0.68f, 0.22f, 1f), glowBase, 0.42f);
                glowBase.a = Mathf.Lerp(0.20f, 0.86f, level) * (0.78f + 0.22f * pulse);
                labelGlowMaterial.SetColor("_GlowColor", glowBase);
                labelGlowMaterial.SetFloat("_GlowPower", Mathf.Lerp(0.82f, 0.56f, level));
                labelGlowMaterial.SetFloat("_GlowOuter", Mathf.Lerp(0.28f, 0.44f, level));
            }
        }

        static int SparkleBudget(int stars)
        {
            switch (stars)
            {
                case 1: return 0;
                case 2: return 2;
                case 3: return 7;
                case 4: return 14;
                case 5: return 26;
                default: return 0;
            }
        }

        void BlastSparkles(int stars, int oldStars, Color tier)
        {
            if (stars <= 1 || sparkles == null || sparkles.Length == 0) return;
            int count = SparkleBudget(stars);
            if (stars < oldStars) count = Mathf.Max(1, count / 2);
            float level = stars / 5f;

            for (int k = 0; k < count; k++)
            {
                int idx = sparkleCursor++ % sparkles.Length;
                float x = ((float)rng.NextDouble() - 0.5f) * 330f;
                Vector2 origin = new Vector2(x, ((float)rng.NextDouble() - 0.5f) * 34f - 6f);
                Vector2 outward = new Vector2(x / 165f * 0.75f, -0.25f - (float)rng.NextDouble() * 0.55f);
                float speed = 35f + (float)rng.NextDouble() * (78f + 58f * level);
                Vector2 vel = outward * speed + new Vector2(0f, 40f + (float)rng.NextDouble() * 55f);
                float life = 0.46f + (float)rng.NextDouble() * (0.38f + 0.35f * level);

                sparkleAlive[idx] = true;
                sparkleAge[idx] = 0f;
                sparkleLife[idx] = life;
                sparkleSize[idx] = 10f + (float)rng.NextDouble() * (12f + 12f * level) + (stars == 5 ? 4f : 0f);
                sparkleSpin[idx] = -200f + (float)rng.NextDouble() * 400f;
                sparkleAngle[idx] = (float)rng.NextDouble() * 360f;
                sparklePhase[idx] = (float)rng.NextDouble() * Mathf.PI * 2f;
                sparkleStart[idx] = origin;
                sparkleVelocity[idx] = vel;
                sparkleColor[idx] = Color.Lerp(tier, Color.white, (float)rng.NextDouble() * 0.68f);

                Image im = sparkles[idx];
                im.enabled = true;
                im.rectTransform.anchoredPosition = origin;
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
                Vector2 pos = sparkleStart[i] + sparkleVelocity[i] * a + new Vector2(0f, -125f * a * a);
                sparkleAngle[i] += sparkleSpin[i] * dt;
                Image im = sparkles[i];
                im.rectTransform.anchoredPosition = pos;
                im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, sparkleAngle[i]);
                float grow = Mathf.Clamp01(a / 0.11f);
                float shrink = Mathf.Pow(1f - u, 0.62f);
                float twinkle = 0.62f + 0.38f * Mathf.Sin(a * 25f + sparklePhase[i]);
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
