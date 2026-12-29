#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace JustDanceLab.NeonDemo.EditorTools
{
    /// <summary>
    /// 给领舞提示条叠一层极简爆炸：只有同色玻璃碎片对象池（32 个 UGUI Image）。
    /// 不再生成/使用光环、爆闪、星芒或火星贴图，也不依赖 DOTween 或粒子系统。
    /// </summary>
    public static class CoachCueExplosionUiBuilder
    {
        const string GeneratedDir = "Assets/NeonDemo/CoachGenerated";
        const string ShardPng = GeneratedDir + "/CueBurstShard.png";
        const int ShardPoolSize = 32;

        public static CoachCueExplosionFx Create(RectTransform viewport, int uiLayer, float pixelsPerWorldUnit = 100f)
        {
            if (viewport == null) throw new ArgumentNullException("viewport");
            // 第二轮复杂爆炸留下但已不再使用的贴图，重新生成时清理，避免工程里留垃圾资源。
            DeleteIfExists(GeneratedDir + "/CueBurstRing.png");
            DeleteIfExists(GeneratedDir + "/CueBurstSpark.png");
            DeleteIfExists(GeneratedDir + "/CueBurstFlash.png");

            Sprite shard = CreateShard(ShardPng, 64);

            GameObject rootGo = new GameObject("CueExplosionLayer", typeof(RectTransform), typeof(CoachCueExplosionFx));
            rootGo.layer = uiLayer;
            rootGo.transform.SetParent(viewport, false);
            RectTransform root = rootGo.GetComponent<RectTransform>();
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(520f, 260f);
            root.localScale = Vector3.one;

            CoachCueExplosionFx fx = rootGo.GetComponent<CoachCueExplosionFx>();
            fx.pixelsPerWorldUnit = pixelsPerWorldUnit;

            List<Image> images = new List<Image>();
            for (int i = 0; i < ShardPoolSize; i++)
            {
                GameObject go = new GameObject(
                    "BurstShard_" + i.ToString("00"), typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.layer = uiLayer;
                go.transform.SetParent(root.transform, false);
                RectTransform rect = go.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(16f, 16f);
                Image image = go.GetComponent<Image>();
                image.sprite = shard;
                image.type = Image.Type.Simple;
                image.color = Color.white;
                image.raycastTarget = false;
                image.preserveAspect = false;
                image.enabled = false;
                images.Add(image);
            }

            fx.images = images.ToArray();
            return fx;
        }

        static void DeleteIfExists(string assetPath)
        {
            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null) AssetDatabase.DeleteAsset(assetPath);
        }

        // 不规则多边形玻璃碎片；4×4 超采样抗锯齿。白色贴图，实际颜色由 Image.color 染色。
        static Sprite CreateShard(string assetPath, int size)
        {
            Vector2[] poly =
            {
                new Vector2(0.50f, 0.12f), new Vector2(0.30f, 0.40f),
                new Vector2(-0.16f, 0.46f), new Vector2(-0.50f, 0.08f),
                new Vector2(-0.31f, -0.30f), new Vector2(0.20f, -0.44f),
                new Vector2(0.42f, -0.20f)
            };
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
                            if (Inside(poly, new Vector2(u, v))) hits++;
                        }
                    }
                    px[y * size + x] = new Color(1f, 1f, 1f, hits / (float)(ss * ss));
                }
            }
            return SaveSprite(assetPath, size, size, px);
        }

        static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            int j = poly.Length - 1;
            for (int i = 0; i < poly.Length; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[j];
                if (((a.y > p.y) != (b.y > p.y)) &&
                    (p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x))
                    inside = !inside;
                j = i;
            }
            return inside;
        }

        static Sprite SaveSprite(string assetPath, int w, int h, Color[] pixels)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.SetPixels(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null)
                AssetDatabase.DeleteAsset(assetPath);
            string absolute = Path.Combine(Application.dataPath, "NeonDemo/CoachGenerated/" + Path.GetFileName(assetPath));
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            File.WriteAllBytes(absolute, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("无法导入爆炸碎片贴图：" + assetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null) throw new InvalidOperationException("爆炸碎片贴图没有生成 Sprite：" + assetPath);
            return sprite;
        }
    }
}
#endif
