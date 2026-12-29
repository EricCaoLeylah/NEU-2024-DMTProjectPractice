#if UNITY_EDITOR
using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace JustDanceLab.NeonDemo.EditorTools
{
    /// <summary>
    /// 生成两块彼此独立的评分 UI：
    /// 1. 左侧 StarRatingRail：仅五颗竖排星星 + 随星数增长的竖向进度条；
    /// 2. 屏幕正上方 RatingIsland：类似灵动岛的深色胶囊，只显示评语。
    /// 星形、辉光、进度条、胶囊底板全部由脚本程序化生成 PNG 并导入为 Sprite。
    /// </summary>
    public static class StarRatingUiBuilder
    {
        const string GeneratedDir = "Assets/NeonDemo/CoachGenerated";
        const string StarPng = GeneratedDir + "/StarIcon.png";
        const string GlowPng = GeneratedDir + "/StarGlow.png";
        const string OldPanelPng = GeneratedDir + "/StarPanelBg.png";
        const string BarTrackPng = GeneratedDir + "/StarBarTrack.png";
        const string BarFillPng = GeneratedDir + "/StarBarFill.png";
        const string FullScoreFlarePng = GeneratedDir + "/FullScoreFlare.png";
        const string CelebrationRaysPng = GeneratedDir + "/CelebrationRays.png";
        const string SettlementRingPng = GeneratedDir + "/SettlementRing.png";
        const string IslandGlowPng = GeneratedDir + "/TopRatingGlow.png";
        const string IslandBodyPng = GeneratedDir + "/TopRatingBody.png";
        const string IslandFlarePng = GeneratedDir + "/RatingFlare.png";
        const string IslandAccentPng = GeneratedDir + "/RatingAccentLine.png";
        const string LabelGlowMatPath = GeneratedDir + "/RatingLabelGlowMat.mat";
        const string LabelGlowShaderPath = "Assets/TextMesh Pro/Shaders/TMP_SDF.shader";
        const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        // 左侧只有星星与进度条，没有文字、也没有底板。坐标相对 Canvas 1080×1920。
        const float RailWidth = 230f;
        const float RailHeight = 820f;
        const float RailCenterYOffset = 45f;
        const float StarLocalX = -10f;
        const float StarBottomLocalY = -248f;
        const float StarSize = 96f;
        const float StarSpacing = 124f;
        const float BarLocalX = 68f;
        const float BarTrackWidth = 30f;
        const float BarTrackHeight = 632f;
        const float BarWidth = 22f;
        const float BarHeight = 620f;
        const int StarSparkleCount = 96;

        // 顶部灵动岛：独立于左侧，位于屏幕正上方居中。它有自己的装饰，不含星星/进度条。
        const int IslandSparkleCount = 28;
        const float IslandBodyWidth = 470f;
        const float IslandBodyHeight = 136f;

        static readonly Color[] TierColors =
        {
            new Color(1.00f, 0.34f, 0.42f, 1f),
            new Color(0.58f, 0.72f, 1.00f, 1f),
            new Color(0.30f, 0.82f, 1.00f, 1f),
            new Color(0.34f, 1.00f, 0.77f, 1f),
            new Color(1.00f, 0.80f, 0.28f, 1f),
            new Color(1.00f, 0.90f, 0.34f, 1f)
        };

        // ============================================================
        //  左侧：五颗竖排星 + 一根 0%～100% 的竖向进度条
        // ============================================================
        public static StarRatingWidget CreateStarRail(Transform canvas, int uiLayer)
        {
            EnsureTmpResources();
            if (!AssetDatabase.IsValidFolder(GeneratedDir))
                AssetDatabase.CreateFolder("Assets/NeonDemo", "CoachGenerated");

            DeleteIfExists(OldPanelPng);
            DeleteIfExists(StarPng);
            DeleteIfExists(GlowPng);
            DeleteIfExists(BarTrackPng);
            DeleteIfExists(BarFillPng);
            DeleteIfExists(FullScoreFlarePng);
            DeleteIfExists(CelebrationRaysPng);
            DeleteIfExists(SettlementRingPng);
            Sprite starSprite = CreateStarSprite(StarPng, 128);
            Sprite glowSprite = CreateGlowSprite(GlowPng, 128);
            Sprite barTrackSprite = CreateRoundedBar(BarTrackPng, (int)BarTrackWidth, (int)BarTrackHeight, false);
            Sprite barFillSprite = CreateRoundedBar(BarFillPng, (int)BarWidth, (int)BarHeight, true);
            Sprite fullScoreFlareSprite = CreateStarSprite(FullScoreFlarePng, 192, 4, 0.13f);
            Sprite celebrationRaysSprite = CreateCelebrationRays(CelebrationRaysPng, 512);
            Sprite settlementRingSprite = CreateSettlementRing(SettlementRingPng, 256);

            GameObject railGo = new GameObject("StarRatingRail", typeof(RectTransform));
            railGo.layer = uiLayer;
            railGo.transform.SetParent(canvas, false);
            RectTransform rail = railGo.GetComponent<RectTransform>();
            rail.anchorMin = rail.anchorMax = new Vector2(0f, 0.5f);
            rail.pivot = new Vector2(0f, 0.5f);
            rail.anchoredPosition = new Vector2(0f, RailCenterYOffset);
            rail.sizeDelta = new Vector2(RailWidth, RailHeight);

            // 结算时才会亮起的放射星芒、临时光晕，放在所有星星和竖条后面（不是常驻底板）。
            Image settlementRays = CreateImage(rail, "SettlementRays", uiLayer, celebrationRaysSprite,
                new Vector2(20f, 0f), new Vector2(660f, 660f), Color.clear).GetComponent<Image>();
            settlementRays.preserveAspect = true;
            settlementRays.raycastTarget = false;
            settlementRays.enabled = false;

            Image settlementHalo = CreateImage(rail, "SettlementHalo", uiLayer, glowSprite,
                new Vector2(20f, 0f), new Vector2(240f, 800f), Color.clear).GetComponent<Image>();
            settlementHalo.preserveAspect = false;
            settlementHalo.enabled = false;

            // 1. 星星背后的柔光（先绘制，位于最底层）
            Image[] glows = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                GameObject g = CreateImage(rail, "StarGlow_" + i, uiLayer, glowSprite,
                    StarLocalPosition(i), Vector2.one * 100f, Color.clear);
                glows[i] = g.GetComponent<Image>();
                glows[i].preserveAspect = true;
            }

            // 结算时五颗星各有一枚向外扩散的柔环，按从下到上的顺序依次展开。
            Image[] settlementRings = new Image[5];
            for (int i = 0; i < settlementRings.Length; i++)
            {
                GameObject r = CreateImage(rail, "SettlementRing_" + i, uiLayer, settlementRingSprite,
                    StarLocalPosition(i), Vector2.one * 136f, Color.clear);
                Image ring = r.GetComponent<Image>();
                ring.preserveAspect = true;
                ring.raycastTarget = false;
                ring.enabled = false;
                settlementRings[i] = ring;
            }

            // 2. 竖向进度条：暗色轨道 + 从下到上填充的渐变液柱 + 跟液面的光点
            Vector2 barPos = new Vector2(BarLocalX, 0f);
            Image track = CreateImage(rail, "ProgressTrack", uiLayer, barTrackSprite,
                barPos, new Vector2(BarTrackWidth, BarTrackHeight), Color.white).GetComponent<Image>();
            track.preserveAspect = true;

            Image fill = CreateImage(rail, "ProgressFill", uiLayer, barFillSprite,
                barPos, new Vector2(BarWidth, BarHeight), Color.white).GetComponent<Image>();
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Vertical;
            fill.fillOrigin = (int)Image.OriginVertical.Bottom;
            fill.fillAmount = 0f;
            fill.preserveAspect = false;
            fill.raycastTarget = false;

            // 结算时沿窄竖条从下往上扫过的一束柔光，只在 PlaySettlementEffect() 的结算特效期间显示。
            Image settlementSweep = CreateImage(rail, "SettlementSweep", uiLayer, glowSprite,
                new Vector2(BarLocalX, -BarHeight * 0.5f), new Vector2(64f, 190f), Color.clear).GetComponent<Image>();
            settlementSweep.preserveAspect = false;
            settlementSweep.raycastTarget = false;
            settlementSweep.enabled = false;

            Image cap = CreateImage(rail, "ProgressGlowTip", uiLayer, glowSprite,
                new Vector2(BarLocalX, -BarHeight * 0.5f), new Vector2(68f, 68f), Color.clear).GetComponent<Image>();
            cap.enabled = false;
            cap.raycastTarget = false;

            // 3. 五颗星：空星底 + 可点亮的亮星
            Image[] backs = new Image[5];
            Image[] fills = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                GameObject b = CreateImage(rail, "StarBack_" + i, uiLayer, starSprite,
                    StarLocalPosition(i), Vector2.one * StarSize, new Color(0.55f, 0.63f, 0.82f, 0.28f));
                backs[i] = b.GetComponent<Image>();
                backs[i].preserveAspect = true;
            }
            for (int i = 0; i < 5; i++)
            {
                GameObject f = CreateImage(rail, "StarFill_" + i, uiLayer, starSprite,
                    StarLocalPosition(i), Vector2.one * StarSize, Color.clear);
                fills[i] = f.GetComponent<Image>();
                fills[i].preserveAspect = true;
                fills[i].enabled = false;
            }

            // 4. 星屑池：放在最上层，允许飞出星星列周围的空白区
            Image[] sparkles = new Image[StarSparkleCount];
            for (int i = 0; i < sparkles.Length; i++)
            {
                GameObject s = CreateImage(rail, "StarSparkle_" + i.ToString("00"), uiLayer, starSprite,
                    Vector2.zero, new Vector2(22f, 22f), Color.white);
                Image img = s.GetComponent<Image>();
                img.preserveAspect = true;
                img.enabled = false;
                sparkles[i] = img;
            }

            // 只有总分真正到 100% 才亮起的四角星芒，放在星星与星屑上方。
            Image fullScoreFlare = CreateImage(rail, "FullScoreFlare", uiLayer, fullScoreFlareSprite,
                new Vector2(BarLocalX, BarHeight * 0.5f + 52f), new Vector2(152f, 152f), Color.clear).GetComponent<Image>();
            fullScoreFlare.preserveAspect = true;
            fullScoreFlare.enabled = false;

            StarRatingWidget widget = railGo.AddComponent<StarRatingWidget>();
            widget.starBacks = backs;
            widget.starFills = fills;
            widget.starGlows = glows;
            widget.sparkles = sparkles;
            widget.progressTrack = track;
            widget.progressFill = fill;
            widget.progressCap = cap;
            widget.settlementSweep = settlementSweep;
            widget.settlementHalo = settlementHalo;
            widget.settlementRays = settlementRays;
            widget.settlementRings = settlementRings;
            widget.fullScoreFlare = fullScoreFlare;
            widget.progressBottomY = -BarHeight * 0.5f;
            widget.progressTopY = BarHeight * 0.5f;
            widget.progressUnitsPerSecond = 0.9f;
            widget.tierColors = (Color[])TierColors.Clone();
            widget.emptyStarColor = new Color(0.55f, 0.63f, 0.82f, 0.28f);
            widget.starPopDuration = 0.38f;
            widget.starStagger = 0.065f;
            widget.settlementDuration = 2.0f;
            widget.fullScoreDuration = 2.8f;
            return widget;
        }

        static Vector2 StarLocalPosition(int index)
        {
            // 索引 0 是最下面第一颗星，往上依次为 1～4。
            // 升星时先点亮底部，再逐级向上，和进度条一样从下往上增长。
            return new Vector2(StarLocalX, StarBottomLocalY + index * StarSpacing);
        }

        // ============================================================
        //  顶部中央：独立评语灵动岛（评语 + 上标小字 + 两侧星芒 + 底部强调光线）
        // ============================================================
        public static RatingIslandWidget CreateRatingIsland(Transform canvas, int uiLayer)
        {
            EnsureTmpResources();
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null)
                throw new InvalidOperationException("还没有找到 TMP 字体资源。若 TMP Essentials 正在导入，等它结束后再重新点一次菜单。");
            Sprite starSprite = AssetDatabase.LoadAssetAtPath<Sprite>(StarPng);
            if (starSprite == null)
                throw new InvalidOperationException("Icon sprite missing, call CreateStarRail first.");

            DeleteIfExists(IslandGlowPng);
            DeleteIfExists(IslandBodyPng);
            DeleteIfExists(IslandFlarePng);
            DeleteIfExists(IslandAccentPng);
            DeleteIfExists(LabelGlowMatPath);
            Sprite glowSprite = CreateIslandGlow(IslandGlowPng, 580, 230);
            Sprite bodySprite = CreateIslandPanel(IslandBodyPng, (int)IslandBodyWidth, (int)IslandBodyHeight);
            Sprite flareSprite = CreateStarSprite(IslandFlarePng, 128, 4, 0.18f);
            Sprite accentSprite = CreateAccentLine(IslandAccentPng, 256, 10);

            GameObject rootGo = new GameObject("RatingIsland", typeof(RectTransform));
            rootGo.layer = uiLayer;
            rootGo.transform.SetParent(canvas, false);
            RectTransform root = rootGo.GetComponent<RectTransform>();
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = new Vector2(0f, -122f);
            root.sizeDelta = new Vector2(620f, 250f);

            Image glow = CreateImage(root, "IslandGlow", uiLayer, glowSprite,
                Vector2.zero, new Vector2(580f, 230f), new Color(TierColors[0].r, TierColors[0].g, TierColors[0].b, 0f)).GetComponent<Image>();
            glow.preserveAspect = false;

            Image body = CreateImage(root, "IslandBody", uiLayer, bodySprite,
                Vector2.zero, new Vector2(IslandBodyWidth, IslandBodyHeight), Color.white).GetComponent<Image>();
            body.preserveAspect = false;

            // 顶部一行很小的上标字，增加层次，但仍是独立的评语胶囊。
            TextMeshProUGUI overline = CreateTmp(root, "IslandOverline", uiLayer, font,
                new Vector2(0f, 42f), new Vector2(300f, 28f),
                "MOVE RATING", 17f, 14f, 20f, FontStyles.Bold, new Color(0.72f, 0.78f, 0.92f, 0.7f), 20f, false);
            overline.enableAutoSizing = false;

            TextMeshProUGUI label = CreateTmp(root, "RatingLabel", uiLayer, font,
                new Vector2(0f, -4f), new Vector2(356f, 80f),
                "GOOD", 57f, 30f, 57f, FontStyles.Bold, Color.white, 5f, true);
            // 评语：粗斜体 + 上下顶点渐变 + TMP 距离场外发光。
            // 默认 Mobile SDF 材质没有 Glow，所以单独建一份 TextMeshPro/Distance Field 材质给主评语使用。
            label.fontStyle = FontStyles.Bold | FontStyles.Italic;
            label.enableVertexGradient = true;
            label.colorGradient = new VertexGradient(
                new Color(1f, 0.84f, 0.42f, 1f), new Color(1f, 0.75f, 0.28f, 1f),
                new Color(0.95f, 0.48f, 0.08f, 1f), new Color(0.86f, 0.34f, 0.04f, 1f));
            Shader glowShader = AssetDatabase.LoadAssetAtPath<Shader>(LabelGlowShaderPath);
            if (glowShader == null)
            {
                Debug.LogWarning("[StarRating] 找不到 TMP_SDF.shader，评语会保留斜体与渐变，但不会启用距离场外发光。");
            }
            else
            {
                Material glowMat = new Material(glowShader);
                glowMat.name = "RatingLabelGlowMat";
                glowMat.CopyPropertiesFromMaterial(font.material);
                glowMat.SetTexture("_MainTex", font.material.mainTexture);
                glowMat.SetColor("_FaceColor", Color.white);
                glowMat.EnableKeyword("GLOW_ON");
                glowMat.DisableKeyword("OUTLINE_ON");
                glowMat.SetFloat("_GlowOffset", 0f);
                glowMat.SetFloat("_GlowInner", 0.02f);
                glowMat.SetFloat("_GlowOuter", 0.38f);
                glowMat.SetFloat("_GlowPower", 0.66f);
                glowMat.SetColor("_GlowColor", new Color(1f, 0.82f, 0.32f, 0.72f));
                AssetDatabase.CreateAsset(glowMat, LabelGlowMatPath);
                label.fontSharedMaterial = glowMat;
            }

            // 两侧星芒：跟随等级颜色、闪烁、缓慢摆动，等级越高越明亮。
            Image ornamentLeft = CreateImage(root, "OrnamentLeft", uiLayer, flareSprite,
                new Vector2(-197f, -3f), new Vector2(34f, 42f), Color.white).GetComponent<Image>();
            ornamentLeft.preserveAspect = true;
            Image ornamentRight = CreateImage(root, "OrnamentRight", uiLayer, flareSprite,
                new Vector2(197f, -3f), new Vector2(34f, 42f), Color.white).GetComponent<Image>();
            ornamentRight.preserveAspect = true;

            // 底部强调线：等级越高越长、越亮，但不是进度条。
            Image accentLine = CreateImage(root, "AccentLine", uiLayer, accentSprite,
                new Vector2(0f, -52f), new Vector2(110f, 5f), Color.white).GetComponent<Image>();
            accentLine.preserveAspect = false;

            Image[] sparkles = new Image[IslandSparkleCount];
            for (int i = 0; i < sparkles.Length; i++)
            {
                GameObject s = CreateImage(root, "IslandSparkle_" + i.ToString("00"), uiLayer, starSprite,
                    Vector2.zero, new Vector2(22f, 22f), Color.white);
                Image img = s.GetComponent<Image>();
                img.preserveAspect = true;
                img.enabled = false;
                sparkles[i] = img;
            }

            RatingIslandWidget widget = rootGo.AddComponent<RatingIslandWidget>();
            widget.islandGlow = glow;
            widget.islandBody = body;
            widget.overline = overline;
            widget.label = label;
            widget.ornamentLeft = ornamentLeft;
            widget.ornamentRight = ornamentRight;
            widget.accentLine = accentLine;
            widget.sparkles = sparkles;
            widget.tierColors = (Color[])TierColors.Clone();
            widget.tierLabels = new[] { "MISS", "KEEP GOING", "FAIR", "GOOD", "GREAT", "EXCELLENT" };
            widget.changeDuration = 0.48f;
            return widget;
        }

        internal static void EnsureTmpResources()
        {
            if (File.Exists(TmpSettingsPath) && File.Exists(FontPath)) return;
            try
            {
                // Unity 6 的 TextMesh Pro 随 com.unity.ugui 提供，用官方导入器尝试补资源。
                TMP_PackageResourceImporter.ImportResources(true, false, false);
                AssetDatabase.Refresh();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[StarRating] TMP Essentials 自动导入失败: " + e.Message);
            }
            if (!File.Exists(FontPath))
                throw new InvalidOperationException(
                    "TextMesh Pro Essential Resources 尚未导入。请稍等后重新点击生成菜单；或使用 Window → TextMeshPro → Import TMP Essential Resources。");
        }

        static TextMeshProUGUI CreateTmp(
            Transform parent, string name, int layer, TMP_FontAsset font,
            Vector2 anchoredPosition, Vector2 size, string text,
            float fontSize, float minSize, float maxSize, FontStyles style,
            Color color, float characterSpacing, bool autoSize)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = layer;
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.enableAutoSizing = autoSize;
            tmp.fontSizeMin = minSize;
            tmp.fontSizeMax = maxSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = style;
            tmp.characterSpacing = characterSpacing;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            return tmp;
        }

        static GameObject CreateImage(
            Transform parent, string name, int layer, Sprite sprite,
            Vector2 anchoredPosition, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = layer;
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        // ============================================================
        //  程序化贴图
        // ============================================================
        static Sprite CreateStarSprite(string assetPath, int size, int points = 5, float innerRadius = 0.43f)
        {
            Vector2[] poly = new Vector2[points * 2];
            for (int k = 0; k < poly.Length; k++)
            {
                float a = Mathf.PI * 0.5f + k * Mathf.PI / points;
                float r = (k % 2 == 0) ? 0.94f : innerRadius;
                poly[k] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
            Color[] px = new Color[size * size];
            const int ss = 4;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < ss; sy++)
                    {
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float u = ((x + (sx + 0.5f) / ss) / size) * 2f - 1f;
                            float v = ((y + (sy + 0.5f) / ss) / size) * 2f - 1f;
                            if (PointInPolygon(poly, new Vector2(u, v))) hits++;
                        }
                    }
                    px[y * size + x] = new Color(1f, 1f, 1f, hits / (float)(ss * ss));
                }
            }
            return SaveSprite(assetPath, size, size, px, FilterMode.Bilinear);
        }

        static Sprite CreateGlowSprite(string assetPath, int size)
        {
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    float v = ((y + 0.5f) / size) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.3f);
                    a *= 0.75f + 0.25f * Mathf.Pow(Mathf.Clamp01(1f - r * 0.55f), 2f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            return SaveSprite(assetPath, size, size, px, FilterMode.Bilinear);
        }

        // 结算时从评分条后方散开的白色放射星芒；运行时乘上等级色并旋转。
        static Sprite CreateCelebrationRays(string assetPath, int size)
        {
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    float v = ((y + 0.5f) / size) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = 0f;
                    if (r < 1f)
                    {
                        float angle = Mathf.Atan2(v, u);
                        float longRays = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 4f + 0.2f)), 18f);
                        float shortRays = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 8f + 0.6f)), 30f) * 0.46f;
                        float radial = Mathf.Pow(1f - r, 1.22f);
                        float core = Mathf.Pow(Mathf.Clamp01(1f - r / 0.38f), 2f) * 0.26f;
                        a = Mathf.Clamp01((longRays * 0.86f + shortRays) * radial + core);
                        a *= Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - r) / 0.12f));
                    }
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            return SaveSprite(assetPath, size, size, px, FilterMode.Bilinear);
        }

        // 逐颗星星向外扩散的柔环：一圈细亮边 + 极淡的内层柔光。
        static Sprite CreateSettlementRing(string assetPath, int size)
        {
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    float v = ((y + 0.5f) / size) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = 0f;
                    if (r < 1f)
                    {
                        float ring = Mathf.Exp(-Mathf.Pow((r - 0.70f) / 0.046f, 2f));
                        float inner = Mathf.Exp(-Mathf.Pow((r - 0.61f) / 0.11f, 2f)) * 0.18f;
                        a = Mathf.Clamp01(ring + inner) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - r) / 0.12f));
                    }
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            return SaveSprite(assetPath, size, size, px, FilterMode.Bilinear);
        }

        // 圆角竖条：轨道（深色半透明）或填充条（青蓝→靛紫的平滑渐变）。
        static Sprite CreateRoundedBar(string assetPath, int w, int h, bool gradientFill)
        {
            Color[] px = new Color[w * h];
            float halfW = w * 0.5f, halfH = h * 0.5f;
            float radius = halfW;
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float d = SignedRoundedBox(x + 0.5f - halfW, y + 0.5f - halfH, halfW, halfH, radius);
                    float shape = Mathf.Clamp01(0.5f - d);
                    if (shape <= 0.001f) { px[y * w + x] = new Color(0f, 0f, 0f, 0f); continue; }

                    if (gradientFill)
                    {
                        Color bottom = new Color(0.16f, 0.82f, 1.00f, 1f);
                        Color mid = new Color(0.42f, 0.55f, 1.00f, 1f);
                        Color top = new Color(0.72f, 0.36f, 1.00f, 1f);
                        Color c = v < 0.5f
                            ? Color.Lerp(bottom, mid, Mathf.SmoothStep(0f, 1f, v * 2f))
                            : Color.Lerp(mid, top, Mathf.SmoothStep(0f, 1f, (v - 0.5f) * 2f));
                        // 中间的柔和高光带，看起来像通透的发光液体。
                        float gloss = Mathf.Exp(-Mathf.Pow((u - 0.34f) / 0.20f, 2f));
                        c = Color.Lerp(c, Color.white, gloss * 0.26f);
                        // 两侧略暗一点，增加圆柱体积感。
                        c *= Mathf.Lerp(0.84f, 1f, Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI));
                        c.a = shape;
                        px[y * w + x] = c;
                    }
                    else
                    {
                        Color c = Color.Lerp(new Color(0.035f, 0.050f, 0.115f, 0.68f),
                                             new Color(0.085f, 0.105f, 0.220f, 0.78f), v);
                        float rim = Mathf.Clamp01(1f + d / 1.8f);
                        c.r = Mathf.Lerp(c.r, 0.42f, rim * 0.28f);
                        c.g = Mathf.Lerp(c.g, 0.56f, rim * 0.28f);
                        c.b = Mathf.Lerp(c.b, 0.88f, rim * 0.28f);
                        c.a *= shape;
                        px[y * w + x] = c;
                    }
                }
            }
            return SaveSprite(assetPath, w, h, px, FilterMode.Bilinear);
        }

        // 胶囊外围柔光：白色 RGB + 衰减的 alpha，运行时乘上等级颜色。
        static Sprite CreateIslandGlow(string assetPath, int w, int h)
        {
            Color[] px = new Color[w * h];
            float halfW = w * 0.5f, halfH = h * 0.5f;
            float coreHalfW = halfW - 75f;
            float coreHalfH = halfH - 75f;
            float radius = coreHalfH;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = SignedRoundedBox(x + 0.5f - halfW, y + 0.5f - halfH, coreHalfW, coreHalfH, radius);
                    float outside = Mathf.Max(0f, d);
                    float a = d <= 0f ? 1f : 1f - Mathf.SmoothStep(0f, 65f, outside);
                    a = Mathf.Pow(a, 1.55f);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            return SaveSprite(assetPath, w, h, px, FilterMode.Bilinear);
        }

        // 底部强调线：中间亮、两端渐隐的白色柔光条，运行时乘等级颜色并动态拉伸。
        static Sprite CreateAccentLine(string assetPath, int w, int h)
        {
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = ((y + 0.5f) / h) * 2f - 1f;
                float vertical = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 1.4f);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float horizontal = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.65f);
                    px[y * w + x] = new Color(1f, 1f, 1f, vertical * horizontal);
                }
            }
            return SaveSprite(assetPath, w, h, px, FilterMode.Bilinear);
        }

        // 顶部深色灵动岛胶囊：深蓝黑渐变、细亮边、轻微磨砂颗粒。
        static Sprite CreateIslandPanel(string assetPath, int w, int h)
        {
            Color[] px = new Color[w * h];
            float halfW = w * 0.5f, halfH = h * 0.5f;
            float radius = halfH;
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float d = SignedRoundedBox(x + 0.5f - halfW, y + 0.5f - halfH, halfW, halfH, radius);
                    float shape = Mathf.Clamp01(0.5f - d);
                    if (shape <= 0.001f) { px[y * w + x] = new Color(0f, 0f, 0f, 0f); continue; }
                    Color top = new Color(0.095f, 0.110f, 0.190f, 0.965f);
                    Color bottom = new Color(0.018f, 0.022f, 0.050f, 0.985f);
                    Color c = Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, v));
                    float grain = Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f;
                    grain -= Mathf.Floor(grain);
                    float g = (grain - 0.5f) * 0.018f;
                    c.r = Mathf.Clamp01(c.r + g);
                    c.g = Mathf.Clamp01(c.g + g);
                    c.b = Mathf.Clamp01(c.b + g * 1.3f);
                    float rim = Mathf.Clamp01(1f + d / 1.9f);
                    float topRim = rim * (0.35f + 0.65f * v);
                    c.r = Mathf.Lerp(c.r, 0.60f, topRim * 0.26f);
                    c.g = Mathf.Lerp(c.g, 0.72f, topRim * 0.26f);
                    c.b = Mathf.Lerp(c.b, 0.95f, topRim * 0.26f);
                    c.a *= shape;
                    px[y * w + x] = c;
                }
            }
            return SaveSprite(assetPath, w, h, px, FilterMode.Bilinear);
        }

        static float SignedRoundedBox(float px, float py, float halfW, float halfH, float radius)
        {
            float qx = Mathf.Abs(px) - (halfW - radius);
            float qy = Mathf.Abs(py) - (halfH - radius);
            float ox = Mathf.Max(qx, 0f);
            float oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        static bool PointInPolygon(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            int j = poly.Length - 1;
            for (int i = 0; i < poly.Length; i++)
            {
                bool cross = ((poly[i].y > p.y) != (poly[j].y > p.y)) &&
                             (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) /
                                    (poly[j].y - poly[i].y + 1e-12f) + poly[i].x);
                if (cross) inside = !inside;
                j = i;
            }
            return inside;
        }

        static Sprite SaveSprite(string assetPath, int w, int h, Color[] pixels, FilterMode filter)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = filter;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.maxTextureSize = 1024;
                imp.spritePixelsPerUnit = 100f;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        static void DeleteIfExists(string assetPath)
        {
            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null)
                AssetDatabase.DeleteAsset(assetPath);
        }
    }
}
#endif
