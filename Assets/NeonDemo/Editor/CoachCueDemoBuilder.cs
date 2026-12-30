#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using JustDanceLab.NeonDemo;

namespace JustDanceLab.NeonDemo.EditorTools
{
    /// <summary>
    /// 方案调整后的“右下角领舞提示条”演示场景：
    /// 离线关键姿态表 → 彩色圆头小人 → 按时间从右向左滑动。
    /// 只新建 Assets/NeonDemo/CoachCueDemo.unity，不动旧场景和你的 Main。
    /// </summary>
    public static class CoachCueDemoBuilder
    {
        const string DemoRoot = "Assets/NeonDemo";
        const string GeneratedDir = "Assets/NeonDemo/CoachGenerated";
        const string ScenePath = "Assets/NeonDemo/CoachCueDemo.unity";
        const string ProfilePath = GeneratedDir + "/CoachCuePostProfile.asset";
        const string RtPath = GeneratedDir + "/CoachCueRT.renderTexture";
        const string MatPath = GeneratedDir + "/CoachCueMat.mat";
        const string StrokeMatPath = GeneratedDir + "/CoachGlassStrokeMat.mat";
        const string HeadMatPath = GeneratedDir + "/CoachGlassHeadMat.mat";
        const string FillMatPath = GeneratedDir + "/CoachGlassFillMat.mat";
        const string UiMatPath = GeneratedDir + "/CoachGlassComposite.mat";
        const string DiscPath = GeneratedDir + "/CoachDisc.asset";
        const string GradientPath = GeneratedDir + "/CoachCueBackdrop.png";
        const string SampleVideoPath = "Assets/NeonDemo/Videos/CoachVideoDemo.mp4";
        const string LayerName = "NeonSkeleton";
        const string InkShaderName = "JustDanceLab/CoachGlassInk";
        const string FillShaderName = "JustDanceLab/CoachGlassFill";
        const string UiShaderName = "JustDanceLab/UI/CoachGlassPremultiplied";

        const int RtWidth = 520;
        const int RtHeight = 260;
        const int IconCount = 12;
        // 相机看到的世界高度从 2.6 加高到 3.7：给 1.5 倍小人留出足够边距（含下划线），不再被 520×260 领舞视口裁边。
        const float OrthoSize = 1.85f;
        const float CuePixelsPerUnit = RtHeight / (2f * OrthoSize); // 260 / 3.7 ≈ 70.27 px/世界单位

        [MenuItem("Tools/JustDanceLab/一键搭建领舞小人演示场景")]
        public static void BuildInteractive()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("先退出播放模式", "请先点 Play 按钮旁边的停止按钮，回到编辑模式后再生成。", "好");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "重新生成领舞小人演示？",
                    "会覆盖上次生成的 CoachCueDemo 场景。旧的霓虹骨架场景和你自己的场景不受影响。",
                    "重新生成", "取消");
                if (!overwrite) return;
            }

            try
            {
                Build();
                EditorUtility.DisplayDialog(
                    "领舞小人演示场景已生成",
                    "1. 切到 Game（游戏）窗口，选择 1080 × 1920 竖屏。\n2. 点 Play：进入中文选歌大厅，点“开始跳舞”或按回车，经过 3 秒倒计时进入跟跳。\n3. 每轮结束后显示结算成绩单并保存本地排行榜；可“再跳一次”或“返回选歌”。\n4. 跟跳中按空格暂停/继续、按 R 重播视频；界面不再提供更换视频按钮，也不再用 O 键换片。\n\n演示视频与打分仍是内置验收数据，未接入真实谱面/UDP。",
                    "好");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("生成失败", "请打开 Console 窗口，把红色报错完整发给大肥鱼。\n\n" + e.Message, "好");
            }
        }

        // 供命令行编译/冒烟测试调用；不弹窗。
        public static void BuildBatch()
        {
            Build();
            Debug.Log("[CoachCueDemo] BUILD_OK " + ScenePath);
        }

        [MenuItem("Tools/JustDanceLab/清除本地排行榜（选歌大厅最高分）")]
        public static void ClearLeaderboard()
        {
            string path = DanceLeaderboard.ResolveDefaultPath();
            if (File.Exists(path)) File.Delete(path);
            EditorUtility.DisplayDialog(
                "本地排行榜已清除",
                "选歌大厅的最高分与排行榜会重新从空记录开始。\n\n" + path,
                "好");
        }

        static void Build()
        {
            Shader inkShader = Shader.Find(InkShaderName);
            Shader fillShader = Shader.Find(FillShaderName);
            Shader uiShader = Shader.Find(UiShaderName);
            if (inkShader == null || fillShader == null || uiShader == null)
                throw new InvalidOperationException("找不到领舞小人的磨砂玻璃 Shader，请确认整个 NeonDemo 文件夹都已导入并编译完成。");
            if (GraphicsSettings.currentRenderPipeline == null)
                throw new InvalidOperationException("当前项目不是 URP。请用 Universal 2D/3D 模板项目打开。");

            if (!AssetDatabase.IsValidFolder(GeneratedDir))
                AssetDatabase.CreateFolder(DemoRoot, "CoachGenerated");

            int neonLayer = EnsureLayer(LayerName);
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer < 0) uiLayer = 5;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            DeleteIfExists(ProfilePath);
            DeleteIfExists(RtPath);
            DeleteIfExists(MatPath);
            DeleteIfExists(StrokeMatPath);
            DeleteIfExists(HeadMatPath);
            DeleteIfExists(FillMatPath);
            DeleteIfExists(UiMatPath);
            DeleteIfExists(DiscPath);
            DeleteIfExists(GradientPath);

            CreateBackdropCamera();

            // ---------- Canvas：仅右下角提示条，普通 UI 不参与 Bloom ----------
            GameObject canvasGo = new GameObject(
                "Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.layer = uiLayer;
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // ---------- 全屏视频层：Canvas 的第一个子节点，所有 HUD 会叠在它上方 ----------
            VideoClip sampleVideo = AssetDatabase.LoadAssetAtPath<VideoClip>(SampleVideoPath);
            FullscreenVideoBackdrop videoBackdrop = FullscreenVideoUiBuilder.Create(canvasGo.transform, uiLayer, sampleVideo);
            // 换片入口已移除：固定使用场景绑定的示例/曲目视频，不再读取以前记住的外部视频路径。
            videoBackdrop.rememberLastFile = false;

            RawImage backdrop = CreateRawImage(canvasGo.transform, "CueBackdrop", uiLayer);
            SetBottomRight(backdrop.rectTransform, 4f, 9f, 580f, 290f);
            backdrop.texture = CreateBackdropGradient(GradientPath);
            backdrop.color = Color.white;

            // ---------- 透明底 RT 与三层磨砂玻璃材质 ----------
            // 透明底、普通 LDR：这样彩色小人可以用 Alpha 混合真正叠在视频上，而不是黑底加色。
            RenderTexture rt = new RenderTexture(RtWidth, RtHeight, 24, RenderTextureFormat.ARGB32);
            rt.name = "CoachCueRT";
            rt.antiAliasing = 4;
            rt.useMipMap = false;
            rt.autoGenerateMips = false;
            rt.filterMode = FilterMode.Bilinear;
            rt.wrapMode = TextureWrapMode.Clamp;
            AssetDatabase.CreateAsset(rt, RtPath);

            Color initialCyan = new Color(0.10f, 0.90f, 0.96f, 1f);

            // 四肢 + 躯干轮廓：染色的磨砂玻璃管，细颗粒 + 斜向柔光。
            Material strokeMat = new Material(inkShader);
            strokeMat.name = "CoachGlassStrokeMat";
            strokeMat.SetColor("_NeonColor", initialCyan);
            strokeMat.SetFloat("_SphereMode", 0f);
            strokeMat.SetFloat("_Milkiness", 0.11f);
            strokeMat.SetFloat("_NoiseScale", 46f);
            strokeMat.SetFloat("_NoiseStrength", 0.10f);
            strokeMat.SetFloat("_SheenStrength", 0.34f);
            strokeMat.SetFloat("_RimStrength", 0.30f);
            strokeMat.SetFloat("_Opacity", 1.0f);
            AssetDatabase.CreateAsset(strokeMat, StrokeMatPath);

            // 圆头：同样的染色玻璃，加球形高光、边缘透光和上亮下暗。
            Material headMat = new Material(inkShader);
            headMat.name = "CoachGlassHeadMat";
            headMat.SetColor("_NeonColor", initialCyan);
            headMat.SetFloat("_SphereMode", 1f);
            headMat.SetFloat("_Milkiness", 0.16f);
            headMat.SetFloat("_NoiseScale", 58f);
            headMat.SetFloat("_NoiseStrength", 0.10f);
            headMat.SetFloat("_SheenStrength", 0.58f);
            headMat.SetFloat("_RimStrength", 0.42f);
            headMat.SetFloat("_Opacity", 1.0f);
            AssetDatabase.CreateAsset(headMat, HeadMatPath);

            // 胸腹四边形：与外层同色的实心磨砂玻璃，不挖空也不透背景，只靠颗粒、柔和反光和亮边体现材质。
            Material fillMat = new Material(fillShader);
            fillMat.name = "CoachGlassFillMat";
            fillMat.SetColor("_NeonColor", new Color(0.10f, 0.90f, 0.96f, 1f));
            fillMat.SetFloat("_Milkiness", 0.09f);
            fillMat.SetFloat("_TopLight", 0.09f);
            fillMat.SetFloat("_NoiseScale", 60f);
            fillMat.SetFloat("_NoiseStrength", 0.14f);
            fillMat.SetFloat("_SheenStrength", 0.34f);
            fillMat.SetFloat("_RimStrength", 0.42f);
            fillMat.SetFloat("_RimWidth", 0.07f);
            AssetDatabase.CreateAsset(fillMat, FillMatPath);

            // UI 合成：RT 存的是预乘颜色，必须用 One OneMinusSrcAlpha 才能正确显示半透明胸腹。
            Material uiMat = new Material(uiShader);
            uiMat.name = "CoachGlassComposite";
            uiMat.SetColor("_Color", Color.white);
            AssetDatabase.CreateAsset(uiMat, UiMatPath);

            // ---------- 只拍摄彩色小人的相机 ----------
            GameObject camGo = new GameObject("CoachCueCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = OrthoSize;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 20f;
            cam.transform.position = new Vector3(0f, 0f, -3f);
            cam.transform.rotation = Quaternion.identity;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << neonLayer;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.targetTexture = rt;
            cam.depth = 0f;

            UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = false;
            camData.renderShadows = false;
            camData.antialiasing = AntialiasingMode.None;

            // 透明底 RT 用预乘 Alpha 的 UI 材质叠加：半透明玻璃不会二次乘暗，透明区域不遮挡视频。
            RawImage viewport = CreateRawImage(canvasGo.transform, "CueViewport", uiLayer);
            SetBottomRight(viewport.rectTransform, -24f, 24f, RtWidth, RtHeight);
            viewport.texture = rt;
            viewport.material = uiMat;
            viewport.color = Color.white;

            // 爆炸粒子直接叠在领舞 RawImage 上（UGUI 子节点），不经过 RT，能飞出 520×260 视口而不被裁边。
            CoachCueExplosionFx explosionFx = CoachCueExplosionUiBuilder.Create(
                viewport.rectTransform, uiLayer, CuePixelsPerUnit);

            // ---------- 圆头网格 + 一池可复用的彩色领舞小人 ----------
            Mesh disc = CreateDiscMesh(DiscPath, 40);
            GameObject stripGo = new GameObject("CoachCueStrip");
            CoachCueStrip strip = stripGo.AddComponent<CoachCueStrip>();
            CoachCueIconView[] icons = new CoachCueIconView[IconCount];
            string[] boneNames =
            {
                "肩带", "左躯干", "右躯干", "髋带",
                "左上臂", "右上臂", "左前臂", "右前臂",
                "左大腿", "右大腿", "左小腿", "右小腿"
            };

            for (int i = 0; i < IconCount; i++)
            {
                GameObject root = new GameObject("CoachIcon_" + i.ToString("00"));
                root.layer = neonLayer;
                root.transform.SetParent(stripGo.transform, false);
                CoachCueIconView icon = root.AddComponent<CoachCueIconView>();

                LineRenderer[] lines = new LineRenderer[12];
                for (int b = 0; b < lines.Length; b++)
                {
                    GameObject boneGo = new GameObject("Bone_" + b.ToString("00") + "_" + boneNames[b]);
                    boneGo.layer = neonLayer;
                    boneGo.transform.SetParent(root.transform, false);
                    LineRenderer lr = boneGo.AddComponent<LineRenderer>();
                    lr.useWorldSpace = false;
                    lr.positionCount = 2;
                    lr.alignment = LineAlignment.View;
                    lr.textureMode = LineTextureMode.Stretch;
                    // 粗圆角笔画：约 10 像素粗，作为磨砂玻璃小人的四肢和轮廓。
                    lr.widthMultiplier = 0.10f;
                    lr.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
                    lr.numCapVertices = 8;
                    lr.numCornerVertices = 6;
                    lr.sharedMaterial = strokeMat;
                    lr.startColor = Color.white;
                    lr.endColor = Color.white;
                    lr.shadowCastingMode = ShadowCastingMode.Off;
                    lr.receiveShadows = false;
                    lr.lightProbeUsage = LightProbeUsage.Off;
                    lr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    lines[b] = lr;
                }

                // 每个小人脚下的同色短下划线：作为 icon 根节点的子物体，位置/缩放都跟着小人和调色一起走。
                GameObject underlineGo = new GameObject("Underline");
                underlineGo.layer = neonLayer;
                underlineGo.transform.SetParent(root.transform, false);
                LineRenderer underline = underlineGo.AddComponent<LineRenderer>();
                underline.useWorldSpace = false;
                underline.positionCount = 2;
                underline.SetPosition(0, new Vector3(-0.44f, -0.96f, 0f));
                underline.SetPosition(1, new Vector3(0.44f, -0.96f, 0f));
                underline.alignment = LineAlignment.View;
                underline.textureMode = LineTextureMode.Stretch;
                underline.widthMultiplier = 0.065f;
                underline.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
                underline.numCapVertices = 6;
                underline.numCornerVertices = 2;
                underline.sharedMaterial = strokeMat;
                underline.startColor = Color.white;
                underline.endColor = Color.white;
                underline.shadowCastingMode = ShadowCastingMode.Off;
                underline.receiveShadows = false;
                underline.lightProbeUsage = LightProbeUsage.Off;
                underline.reflectionProbeUsage = ReflectionProbeUsage.Off;

                GameObject headGo = new GameObject("Head", typeof(MeshFilter), typeof(MeshRenderer));
                headGo.layer = neonLayer;
                headGo.transform.SetParent(root.transform, false);
                headGo.GetComponent<MeshFilter>().sharedMesh = disc;
                MeshRenderer headRenderer = headGo.GetComponent<MeshRenderer>();
                headRenderer.sharedMaterial = headMat;
                headRenderer.shadowCastingMode = ShadowCastingMode.Off;
                headRenderer.receiveShadows = false;
                headRenderer.lightProbeUsage = LightProbeUsage.Off;
                headRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

                GameObject fillGo = new GameObject("TorsoGlass", typeof(MeshFilter), typeof(MeshRenderer));
                fillGo.layer = neonLayer;
                fillGo.transform.SetParent(root.transform, false);
                MeshFilter fillFilter = fillGo.GetComponent<MeshFilter>();
                MeshRenderer fillRenderer = fillGo.GetComponent<MeshRenderer>();
                fillRenderer.sharedMaterial = fillMat;
                fillRenderer.shadowCastingMode = ShadowCastingMode.Off;
                fillRenderer.receiveShadows = false;
                fillRenderer.lightProbeUsage = LightProbeUsage.Off;
                fillRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

                icon.bones = lines;
                icon.underline = underline;
                icon.headRenderer = headRenderer;
                icon.torsoFillFilter = fillFilter;
                icon.torsoFillRenderer = fillRenderer;
                icon.torsoFillOpacity = 1.0f;
                // 比旧版追踪骨架缩小一圈：给一排小人留出间隔，肢体不互相打架。
                icon.canonicalTorsoLength = 0.60f;
                icon.headRadius = 0.13f;
                icon.neckGap = 0.028f;
                root.SetActive(false);
                icons[i] = icon;
            }

            strip.pool = icons;
            strip.palette = new[]
            {
                new Color(0.10f, 0.90f, 0.96f, 1f), // 青
                new Color(1.00f, 0.58f, 0.18f, 1f), // 橙
                new Color(1.00f, 0.84f, 0.24f, 1f)  // 黄
            };
            strip.colorGain = 1.0f;
            strip.xAtCueTime = -1.55f;
            strip.scrollSpeed = 3.072f;
            strip.columnY = -0.12f;
            strip.stripHalfWidth = OrthoSize * (RtWidth / (float)RtHeight); // 3.7
            strip.iconHalfWidth = 0.85f;
            strip.highlightAtX = -1.55f;
            strip.highlightRampDistance = 0.35f;
            strip.highlightShiftX = -0.56f;
            strip.highlightScale = 1.5f;
            strip.explosionHold = 0.24f;
            strip.explosionShardCount = 16;
            strip.explosionFx = explosionFx;

            CoachCueDemoAnimator animator = stripGo.AddComponent<CoachCueDemoAnimator>();
            animator.strip = strip;
            animator.cueInterval = 10f / 12f;
            animator.allowDepthShowcaseKey = true;
            animator.depthShowcaseLoopDuration = 6.4f;

            // ---------- 打星 UI：左侧纯星级/进度条 + 顶部独立灵动岛评语 ----------
            StarRatingWidget starWidget = StarRatingUiBuilder.CreateStarRail(canvasGo.transform, uiLayer);
            RatingIslandWidget ratingIsland = StarRatingUiBuilder.CreateRatingIsland(canvasGo.transform, uiLayer);
            StarRatingDemoAnimator starDemo = stripGo.AddComponent<StarRatingDemoAnimator>();
            starDemo.starWidget = starWidget;
            starDemo.ratingIsland = ratingIsland;
            starDemo.roundDuration = 10f;
            starDemo.resultHold = 4f;
            starDemo.maxRotation = 55f;
            starDemo.evaluateInterval = 0.08f;
            starDemo.alternateFullScoreRound = true;
            starDemo.fullScoreRoundMaxRotation = 4f;
            starDemo.allowTierPreview = true;
            starDemo.tierPreviewHold = 4.2f;

            // ---------- 第五步整局流程：选歌大厅 → 3 秒倒计时 → 跟跳 → 结算成绩单/本地排行榜 ----------
            GameFlowUiBuilder.Create(
                canvasGo.transform, uiLayer,
                videoBackdrop, strip, animator, starDemo, starWidget, ratingIsland,
                backdrop.gameObject, viewport.gameObject);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("保存演示场景失败：" + ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeGameObject = stripGo;
        }

        static RawImage CreateRawImage(Transform parent, string name, int layer)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            go.layer = layer;
            go.transform.SetParent(parent, false);
            RawImage raw = go.GetComponent<RawImage>();
            raw.raycastTarget = false;
            return raw;
        }

        static void SetBottomRight(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        static Texture2D CreateBackdropGradient(string assetPath)
        {
            const int w = 256;
            const int h = 128;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f;
                    float v = (y + 0.5f) / h * 2f - 1f;
                    // 柔和超椭圆暗角：中心深蓝、边缘渐隐，避免生硬的矩形底板。
                    float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 4f) + Mathf.Pow(Mathf.Abs(v), 4f), 0.25f);
                    float fade = 1f - Mathf.SmoothStep(0.50f, 1.0f, d);
                    px[y * w + x] = new Color(0.012f, 0.018f, 0.045f, fade * 0.58f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            string absolute = Path.Combine(Application.dataPath, "NeonDemo/CoachGenerated/CoachCueBackdrop.png");
            File.WriteAllBytes(absolute, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        static Mesh CreateDiscMesh(string assetPath, int segments)
        {
            // 半径为 0.5 的圆盘；实例缩放 = 直径。
            Vector3[] vertices = new Vector3[segments + 1];
            Color[] colors = new Color[segments + 1];
            Vector2[] uvs = new Vector2[segments + 1];
            int[] triangles = new int[segments * 3];
            vertices[0] = Vector3.zero;
            colors[0] = Color.white;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                float cx = Mathf.Cos(a);
                float sy = Mathf.Sin(a);
                vertices[i + 1] = new Vector3(cx * 0.5f, sy * 0.5f, 0f);
                colors[i + 1] = Color.white;
                uvs[i + 1] = new Vector2(0.5f + cx * 0.5f, 0.5f + sy * 0.5f);
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 1) % segments + 1;
            }
            Mesh mesh = new Mesh();
            mesh.name = "CoachDisc";
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, assetPath);
            return mesh;
        }

        static void CreateBackdropCamera()
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            Camera cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.018f, 0.024f, 0.055f, 1f);
            cam.cullingMask = 0;
            cam.depth = -10f;
            go.transform.position = new Vector3(0f, 0f, -10f);

            UniversalAdditionalCameraData data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            go.AddComponent<AudioListener>();
        }

        static int EnsureLayer(string layerName)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0)
                throw new InvalidOperationException("读不到 ProjectSettings/TagManager.asset。");
            SerializedObject tagManager = new SerializedObject(assets[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            if (layers == null || !layers.isArray)
                throw new InvalidOperationException("TagManager 的 layers 字段格式不符合预期。");

            int freeIndex = -1;
            for (int i = 0; i < layers.arraySize; i++)
            {
                string current = layers.GetArrayElementAtIndex(i).stringValue;
                if (current == layerName) return i;
                if (i >= 8 && freeIndex < 0 && string.IsNullOrEmpty(current)) freeIndex = i;
            }
            if (freeIndex < 0) throw new InvalidOperationException("没有空闲的用户 Layer。");
            layers.GetArrayElementAtIndex(freeIndex).stringValue = layerName;
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return freeIndex;
        }

        static void DeleteIfExists(string assetPath)
        {
            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null)
                AssetDatabase.DeleteAsset(assetPath);
        }
    }
}
#endif
