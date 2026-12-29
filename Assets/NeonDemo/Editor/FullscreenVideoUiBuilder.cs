#if UNITY_EDITOR
using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.Video;

namespace JustDanceLab.NeonDemo.EditorTools
{
    /// <summary>
    /// 给 CoachCueDemo 加一层全屏视频背景，以及一个只在暂停/报错时出现的状态提示。
    /// 视频固定使用场景绑定的示例/舞曲剪辑，不再生成“更换视频”按钮。
    /// 视频节点是 Canvas 的第一个子节点，现有 HUD 都是后面的兄弟节点，所以会自然盖在视频上方。
    /// </summary>
    public static class FullscreenVideoUiBuilder
    {
        const string GeneratedDir = "Assets/NeonDemo/CoachGenerated";
        const string PillPng = GeneratedDir + "/VideoChoosePill.png";
        const string ShadePng = GeneratedDir + "/VideoReadabilityShade.png";
        const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        public static FullscreenVideoBackdrop Create(Transform canvas, int uiLayer, VideoClip defaultClip)
        {
            if (canvas == null) throw new ArgumentNullException("canvas");

            StarRatingUiBuilder.EnsureTmpResources();
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null) throw new InvalidOperationException("找不到 TMP 默认字体，无法生成视频暂停状态提示。请重新导入 TMP Essentials。");
            Sprite pill = CreatePillSprite(PillPng);

            EnsureEventSystem();

            // ---------- 全屏视频层（Canvas 的第一个子节点，所以在所有 HUD 后面） ----------
            GameObject rootGo = new GameObject(
                "FullscreenVideo",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage),
                typeof(VideoPlayer), typeof(AudioSource), typeof(FullscreenVideoBackdrop));
            rootGo.layer = uiLayer;
            rootGo.transform.SetParent(canvas, false);

            RectTransform root = rootGo.GetComponent<RectTransform>();
            Stretch(root);
            RawImage surface = rootGo.GetComponent<RawImage>();
            surface.texture = null;
            surface.color = new Color(0.86f, 0.86f, 0.86f, 1f);
            surface.raycastTarget = true;
            surface.enabled = false;
            surface.uvRect = new Rect(0f, 0f, 1f, 1f);

            FullscreenVideoBackdrop controller = rootGo.GetComponent<FullscreenVideoBackdrop>();
            controller.surface = surface;
            controller.defaultClip = defaultClip;

            // 视频之上、HUD 之下的一层柔和暗角：顶部压暗评语胶囊，左侧压暗星星，底部让领舞小人更醒目。
            // 中央仍然透出原视频；只会在视频可见时启用，不会把原来的霓虹背景变黑。
            GameObject shadeGo = new GameObject(
                "VideoReadabilityShade", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            shadeGo.layer = uiLayer;
            shadeGo.transform.SetParent(root, false);
            RawImage shade = shadeGo.GetComponent<RawImage>();
            Stretch(shade.rectTransform);
            shade.texture = CreateReadabilityShade(ShadePng);
            shade.color = Color.white;
            shade.raycastTarget = false;
            shade.uvRect = new Rect(0f, 0f, 1f, 1f);
            controller.readabilityShade = shade;

            // ---------- 左上角：暂停 / 出错时显示的小提示（保留，不再有更换视频按钮） ----------
            GameObject badgeGo = new GameObject(
                "VideoStatusBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            badgeGo.layer = uiLayer;
            badgeGo.transform.SetParent(root, false);
            RectTransform badgeRect = badgeGo.GetComponent<RectTransform>();
            SetTopLeft(badgeRect, 24f, -26f, 244f, 88f);

            Image badgeImage = badgeGo.GetComponent<Image>();
            badgeImage.sprite = pill;
            badgeImage.type = Image.Type.Sliced;
            badgeImage.color = Color.white;
            badgeImage.raycastTarget = false;

            TextMeshProUGUI statusLabel = CreateLabel(
                badgeGo.transform, "Label", uiLayer, font, "",
                20f, 14f, 20f, FontStyles.Bold, new Color(0.88f, 0.97f, 1f, 1f), 2.5f);
            statusLabel.rectTransform.offsetMin = new Vector2(14f, 6f);
            statusLabel.rectTransform.offsetMax = new Vector2(-14f, -6f);

            badgeGo.SetActive(false);
            controller.statusBadge = badgeGo;
            controller.statusPanel = badgeImage;
            controller.statusLabel = statusLabel;

            // 把状态提示层级放在视频画面之上；HUD 是 Canvas 的后继兄弟，仍显示在视频控件之上。
            badgeGo.transform.SetAsLastSibling();

            return controller;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        static TextMeshProUGUI CreateLabel(
            Transform parent, string name, int layer, TMP_FontAsset font, string text,
            float fontSize, float minSize, float maxSize, FontStyles style, Color color, float characterSpacing)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = layer;
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = minSize;
            tmp.fontSizeMax = maxSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = style;
            tmp.characterSpacing = characterSpacing;
            tmp.lineSpacing = 6f;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            return tmp;
        }

        static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            GameObject go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            EventSystem eventSystem = go.GetComponent<EventSystem>();
            eventSystem.sendNavigationEvents = false;
        }

        // 柔和边缘暗角，而不是整屏黑幕：中央 0%，顶部约 50%，左侧约 55%，右下角与底部叠加。
        // 它让原本为深色背景设计的 HUD 在明亮/彩色舞蹈视频上也能保持对比度。
        static Texture2D CreateReadabilityShade(string assetPath)
        {
            const int w = 360;
            const int h = 640;
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float ny = v * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float nx = u * 2f - 1f;

                    float top = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.50f, 1f, ny)) * 0.52f;
                    float left = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, -nx)) * 0.58f;
                    float bottom = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, -ny)) * 0.42f;
                    float brX = (u - 0.78f) / 0.30f;
                    float brY = (v - 0.12f) / 0.25f;
                    float bottomRight = Mathf.Exp(-(brX * brX + brY * brY)) * 0.42f;

                    float keep = (1f - top) * (1f - left) * (1f - bottom) * (1f - bottomRight);
                    pixels[y * w + x] = new Color(0.008f, 0.013f, 0.032f, 1f - keep);
                }
            }

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.SetPixels(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null)
                AssetDatabase.DeleteAsset(assetPath);
            string absolute = Path.Combine(Application.dataPath, "NeonDemo/CoachGenerated/VideoReadabilityShade.png");
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            File.WriteAllBytes(absolute, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("无法导入视频暗角贴图：" + assetPath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();

            Texture2D imported = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (imported == null) throw new InvalidOperationException("视频暗角贴图导入失败：" + assetPath);
            return imported;
        }

        // 生成可九宫格拉伸的深色半透明圆角胶囊：渐变底 + 细青色描边。
        static Sprite CreatePillSprite(string assetPath)
        {
            const int size = 128;
            const float radius = 28f;
            const float border = 2.5f;
            Color top = new Color(0.075f, 0.13f, 0.235f, 0.95f);
            Color bottom = new Color(0.025f, 0.045f, 0.09f, 0.95f);
            Color edgeColor = new Color(0.55f, 0.9f, 1f, 0.55f);

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float sumR = 0f, sumG = 0f, sumB = 0f, sumA = 0f;
                    for (int sy = 0; sy < 4; sy++)
                    {
                        for (int sx = 0; sx < 4; sx++)
                        {
                            float px = x + (sx + 0.5f) / 4f;
                            float py = y + (sy + 0.5f) / 4f;
                            float qx = Mathf.Abs(px - size * 0.5f) - (size * 0.5f - radius);
                            float qy = Mathf.Abs(py - size * 0.5f) - (size * 0.5f - radius);
                            float outsideX = Mathf.Max(qx, 0f);
                            float outsideY = Mathf.Max(qy, 0f);
                            float signedDistance = Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                            if (signedDistance > 0f) continue;

                            float t = py / (size - 1);
                            Color fill = Color.Lerp(bottom, top, t);
                            float depth = -signedDistance;
                            if (depth < border)
                            {
                                fill = Color.Lerp(edgeColor, fill, Mathf.SmoothStep(0f, 1f, depth / border));
                            }
                            sumR += fill.r * fill.a;
                            sumG += fill.g * fill.a;
                            sumB += fill.b * fill.a;
                            sumA += fill.a;
                        }
                    }

                    float alpha = sumA / 16f;
                    if (alpha > 0.0001f)
                        pixels[y * size + x] = new Color(sumR / sumA, sumG / sumA, sumB / sumA, alpha);
                    else
                        pixels[y * size + x] = Color.clear;
                }
            }

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            tex.SetPixels(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null)
                AssetDatabase.DeleteAsset(assetPath);
            string absolute = Path.Combine(Application.dataPath, "NeonDemo/CoachGenerated/VideoChoosePill.png");
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            File.WriteAllBytes(absolute, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("无法导入按钮贴图：" + assetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(30f, 30f, 30f, 30f);
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null) throw new InvalidOperationException("按钮贴图导入后没有生成 Sprite：" + assetPath);
            return sprite;
        }
    }
}
#endif
