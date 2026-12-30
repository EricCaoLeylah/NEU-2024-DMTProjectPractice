#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace JustDanceLab.NeonDemo.EditorTools
{
    /// <summary>
    /// 生成项目自带的开源 Noto Sans SC 中文字体 TMP 资产，并预先烘焙当前界面用到的汉字。
    /// 使用 TextMeshPro/Distance Field 材质，让顶部评语的中文也能继续套用原有发光材质。
    /// </summary>
    public static class ChineseFontAssetBuilder
    {
        const string FontDir = "Assets/NeonDemo/Fonts";
        const string SourceFontPath = FontDir + "/NotoSansSC-Regular.ttf";
        const string FontAssetPath = "Assets/NeonDemo/CoachGenerated/NotoSansSC SDF.asset";

        // 所有界面字符串里实际出现的中文（含运行时会切换的提示、名次、次数、评级等）。
        // 配合可打印 ASCII，一起预先烘焙，避免进入 Play 后临时补字修改字体资产。
        const string ChineseCharacters =
            "吧败般绑榜棒保备本变标不部菜查场车成程创次存错搭大单但当导到倒得地的等第点殿定动发法繁返方分感高歌个光还好很后回会混或击机级计记继绩加佳价简建渐键脚街结距开看控困来浪离历连留流录轮没每美面秒名命目难内你排配评普启前请曲驱全确热人认荣入若色尚稍生失时史使始示首属束数刷素算它台堂体条跳厅通外完为未无五舞误下先现向像斜新星行续选演耀页夜一已音用由油有于与语源再在暂造择掌找整正置中终重准资自字总最作" +
            "姿态输常检测效玩家摄画进头帧超设备据停滞包采集戳视觉退出等待运恢复持收间";

        public static TMP_FontAsset EnsureChineseFont()
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (existing != null && existing.material != null && existing.material.shader != null &&
                existing.material.shader.name == "TextMeshPro/Distance Field" &&
                existing.characterTable != null && existing.characterTable.Count > 0 &&
                existing.atlasTextures != null && existing.atlasTextures.Length > 0 &&
                existing.atlasTextures[0] != null && existing.atlasTextures[0].width > 1)
                return PrewarmAndPersist(existing);

            StarRatingUiBuilder.EnsureTmpResources();
            if (!File.Exists(SourceFontPath))
                throw new InvalidOperationException("缺少中文字体文件：" + SourceFontPath + "。请确认 NotoSansSC-Regular.ttf 已随 NeonDemo/Fonts 一起导入。");

            AssetDatabase.ImportAsset(SourceFontPath, ImportAssetOptions.ForceUpdate);
            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (sourceFont == null)
                throw new InvalidOperationException("Unity 没有把 NotoSansSC-Regular.ttf 识别为 Font 资产。");

            if (existing != null) AssetDatabase.DeleteAsset(FontAssetPath);

            // 2048×2048 + Dynamic + 多图集：当前屏幕上百个汉字足够使用；后续新增汉字可继续自动加入。
            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (fontAsset == null)
                throw new InvalidOperationException("无法从 NotoSansSC-Regular.ttf 创建 TextMeshPro 字体资产。");

            fontAsset.name = "NotoSansSC SDF";
            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);
            // TMP 全局默认会在保存/构建时清空 Dynamic 图集；这个资产要保留预烘焙汉字，单资产关掉该行为。
            SerializedObject serializedFont = new SerializedObject(fontAsset);
            SerializedProperty clearOnBuild = serializedFont.FindProperty("m_ClearDynamicDataOnBuild");
            if (clearOnBuild != null)
            {
                clearOnBuild.boolValue = false;
                serializedFont.ApplyModifiedPropertiesWithoutUndo();
            }

            // CreateFontAsset 默认给的是 Mobile SDF 材质；顶部评语要 GLOW_ON，所以换成完整 Distance Field 材质。
            Shader dfShader = Shader.Find("TextMeshPro/Distance Field");
            if (dfShader == null) throw new InvalidOperationException("找不到 TextMeshPro/Distance Field Shader。");
            Material oldMaterial = fontAsset.material;
            Material material = new Material(dfShader);
            material.name = "NotoSansSC SDF Material";
            if (oldMaterial != null) material.CopyPropertiesFromMaterial(oldMaterial);
            material.SetTexture("_MainTex", fontAsset.atlasTextures[0]);
            material.SetFloat("_TextureWidth", fontAsset.atlasWidth);
            material.SetFloat("_TextureHeight", fontAsset.atlasHeight);
            material.SetFloat("_GradientScale", fontAsset.atlasPadding + 1f);
            material.SetFloat("_WeightNormal", fontAsset.normalStyle);
            material.SetFloat("_WeightBold", fontAsset.boldStyle);
            material.hideFlags = HideFlags.None;
            fontAsset.material = material;
            fontAsset.materialHashCode = 0;

            Texture2D atlas = fontAsset.atlasTextures != null && fontAsset.atlasTextures.Length > 0
                ? fontAsset.atlasTextures[0] : null;
            if (atlas == null) throw new InvalidOperationException("中文字体资产没有创建图集贴图。");
            atlas.name = "NotoSansSC Atlas";
            atlas.hideFlags = HideFlags.None;
            if (!AssetDatabase.Contains(atlas)) AssetDatabase.AddObjectToAsset(atlas, fontAsset);
            if (!AssetDatabase.Contains(material)) AssetDatabase.AddObjectToAsset(material, fontAsset);
            if (oldMaterial != null) UnityEngine.Object.DestroyImmediate(oldMaterial);

            fontAsset.ReadFontAssetDefinition();
            return PrewarmAndPersist(fontAsset);
        }

        static string BuildPrewarmCharacters()
        {
            StringBuilder prewarm = new StringBuilder();
            for (char c = ' '; c <= '~'; c++) prewarm.Append(c);
            prewarm.Append("·…—，。！？：；、");
            prewarm.Append(ChineseCharacters);
            return prewarm.ToString();
        }

        static TMP_FontAsset PrewarmAndPersist(TMP_FontAsset fontAsset)
        {
            string allCharacters = BuildPrewarmCharacters();
            bool needsAdd = false;
            for (int i = 0; i < allCharacters.Length; i++)
            {
                if (!fontAsset.HasCharacter(allCharacters[i], false, false)) { needsAdd = true; break; }
            }
            if (needsAdd)
            {
                string missing;
                bool ok = fontAsset.TryAddCharacters(allCharacters, out missing);
                Debug.Log("[ChineseFont] PREWARM ok=" + ok + " missing=" + (string.IsNullOrEmpty(missing) ? "(none)" : missing) +
                          " atlas=" + fontAsset.atlasTextures[0].width + "x" + fontAsset.atlasTextures[0].height);
            }
            else
            {
                Debug.Log("[ChineseFont] PREWARM ok=True already-present count=" + fontAsset.characterTable.Count +
                          " atlas=" + fontAsset.atlasTextures[0].width + "x" + fontAsset.atlasTextures[0].height);
            }

            // 多图集或扩容后的贴图也必须是字体资产的子资源，重新生成场景后才能稳定保存。
            for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
            {
                Texture2D tex = fontAsset.atlasTextures[i];
                if (tex == null) continue;
                tex.hideFlags = HideFlags.None;
                if (!AssetDatabase.Contains(tex)) AssetDatabase.AddObjectToAsset(tex, fontAsset);
            }
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            TMP_FontAsset saved = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (saved == null) throw new InvalidOperationException("中文字体资产保存后无法重新读取。");
            Debug.Log("[ChineseFont] READY " + FontAssetPath + " shader=" + saved.material.shader.name +
                      " glyphs=" + saved.characterTable.Count);
            return saved;
        }
    }
}
#endif
