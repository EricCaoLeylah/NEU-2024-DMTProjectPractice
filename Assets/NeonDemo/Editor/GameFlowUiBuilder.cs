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
    /// 生成第五步缺失的四块整局 UI：选歌大厅、3 秒倒计时、完整结算成绩单、本地排行榜。
    /// 所有界面仍然由 UGUI + TMP + 程序化 PNG 组成，不引入 DOTween 或额外插件。
    /// </summary>
    public static class GameFlowUiBuilder
    {
        const string GeneratedDir = "Assets/NeonDemo/CoachGenerated";
        const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        const string StarPath = "Assets/NeonDemo/CoachGenerated/StarIcon.png";
        const string RoundedPath = GeneratedDir + "/FlowRounded.png";
        const string GlowPath = GeneratedDir + "/FlowGlow.png";
        const string RingPath = GeneratedDir + "/FlowRing.png";
        const string BackdropPath = GeneratedDir + "/FlowBackdrop.png";

        static readonly Color NearWhite = new Color(0.95f, 0.975f, 1f, 1f);
        static readonly Color Muted = new Color(0.60f, 0.69f, 0.84f, 1f);
        static readonly Color Cyan = new Color(0.24f, 0.90f, 1f, 1f);
        static readonly Color Lime = new Color(0.76f, 1f, 0.39f, 1f);
        static readonly Color Gold = new Color(1f, 0.86f, 0.40f, 1f);
        static readonly Color DarkCard = new Color(0.045f, 0.062f, 0.122f, 0.97f);
        static readonly Color DarkFill = new Color(0.032f, 0.045f, 0.084f, 0.95f);

        public static JustDanceGameFlow Create(
            Transform canvas, int uiLayer,
            FullscreenVideoBackdrop video, CoachCueStrip strip, CoachCueDemoAnimator cueDemo,
            StarRatingDemoAnimator starDemo, StarRatingWidget starWidget, RatingIslandWidget ratingIsland,
            GameObject cueBackdrop, GameObject cueViewport)
        {
            if (canvas == null) throw new ArgumentNullException("canvas");
            TMP_FontAsset font = ChineseFontAssetBuilder.EnsureChineseFont();
            if (!AssetDatabase.IsValidFolder(GeneratedDir))
                AssetDatabase.CreateFolder("Assets/NeonDemo", "CoachGenerated");

            Sprite rounded = SaveSprite(RoundedPath, 128, 128, MakeRounded(128, 32), FilterMode.Bilinear, new Vector4(42f, 42f, 42f, 42f));
            Sprite glow = SaveSprite(GlowPath, 128, 128, MakeGlow(128), FilterMode.Bilinear);
            Sprite ring = SaveSprite(RingPath, 512, 512, MakeRing(512), FilterMode.Bilinear);
            Sprite backdrop = SaveSprite(BackdropPath, 540, 960, MakeBackdrop(540, 960), FilterMode.Bilinear);
            Sprite cover0 = SaveSprite(GeneratedDir + "/FlowCover_NeonPulse.png", 512, 512, MakeNeonPulse(512), FilterMode.Bilinear);
            Sprite cover1 = SaveSprite(GeneratedDir + "/FlowCover_MidnightOrbit.png", 512, 512, MakeMidnightOrbit(512), FilterMode.Bilinear);
            Sprite cover2 = SaveSprite(GeneratedDir + "/FlowCover_ChromaRush.png", 512, 512, MakeChromaRush(512), FilterMode.Bilinear);
            Sprite star = AssetDatabase.LoadAssetAtPath<Sprite>(StarPath);
            if (star == null) throw new InvalidOperationException("找不到 StarIcon.png；请确认繁星 UI 已先生成。");

            GameObject flowGo = new GameObject("JustDanceGameFlow", typeof(RectTransform));
            flowGo.layer = uiLayer;
            flowGo.transform.SetParent(canvas, false);
            Stretch(flowGo.GetComponent<RectTransform>());
            JustDanceGameFlow flow = flowGo.AddComponent<JustDanceGameFlow>();
            flow.videoBackdrop = video;
            flow.cueDemo = cueDemo;
            flow.cueStrip = strip;
            flow.starDemo = starDemo;
            flow.starWidget = starWidget;
            flow.ratingIsland = ratingIsland;
            flow.cueBackdrop = cueBackdrop;
            flow.cueViewport = cueViewport;
            flow.starRailRoot = starWidget != null ? starWidget.gameObject : null;
            flow.ratingIslandRoot = ratingIsland != null ? ratingIsland.gameObject : null;
            flow.songs = CreateSongs();
            flow.songCovers = new[] { cover0, cover1, cover2 };
            flow.countdownSeconds = 3f;
            if (cueDemo != null) cueDemo.cueInterval = 2.2f;
            if (strip != null) strip.scrollSpeed = 1.2f;
            if (video != null) video.startPlayback = false;
            Dance.Editor.DanceProjectScaffolding.ConfigureCoreUi(flow);

            BuildLobby(flow, flowGo.transform, uiLayer, font, rounded, glow, backdrop, star);
            BuildCountdown(flow, flowGo.transform, uiLayer, font, rounded, glow, ring, backdrop);
            BuildResults(flow, flowGo.transform, uiLayer, font, rounded, glow, ring, backdrop, star);
            BuildLeaderboard(flow, flowGo.transform, uiLayer, font, rounded, glow, backdrop, star);

            // 结算时把现有的左侧星星/进度条和顶部灵动岛留在最上层：六档结算/满分特效仍能盖在新成绩单之上播放。
            if (starWidget != null) starWidget.transform.SetAsLastSibling();
            if (ratingIsland != null) ratingIsland.transform.SetAsLastSibling();
            BuildCoreStatusPanel(flow);

            // 编辑态默认预览大厅；其余页面保存为未激活，运行到对应阶段再打开。
            if (flow.countdownRoot != null) flow.countdownRoot.SetActive(false);
            if (flow.resultRoot != null) flow.resultRoot.SetActive(false);
            if (flow.leaderboardRoot != null) flow.leaderboardRoot.SetActive(false);
            if (starWidget != null) starWidget.gameObject.SetActive(false);
            if (ratingIsland != null) ratingIsland.gameObject.SetActive(false);
            if (cueBackdrop != null) cueBackdrop.SetActive(false);
            if (cueViewport != null) cueViewport.SetActive(false);
            if (video != null && video.statusBadge != null) video.statusBadge.SetActive(false);
            return flow;
        }

        static GameFlowSong[] CreateSongs()
        {
            return new[]
            {
                new GameFlowSong
                {
                    id = "neon_pulse",
                    title = "NEON PULSE",
                    artist = "动感街机  /  演示混音",
                    difficulty = "EASY",
                    bpm = "118 BPM",
                    durationLabel = "每轮 00:10",
                    primaryColor = new Color(0.20f, 0.90f, 1f, 1f),
                    secondaryColor = new Color(1f, 0.28f, 0.66f, 1f),
                    demoMaxRotation = 55f,
                    fullScoreDemo = false
                },
                new GameFlowSong
                {
                    id = "midnight_orbit",
                    title = "MIDNIGHT ORBIT",
                    artist = "夜行驱动  /  演示混音",
                    difficulty = "NORMAL",
                    bpm = "124 BPM",
                    durationLabel = "每轮 00:10",
                    primaryColor = new Color(0.52f, 0.63f, 1f, 1f),
                    secondaryColor = new Color(1f, 0.55f, 0.23f, 1f),
                    demoMaxRotation = 100f,
                    fullScoreDemo = false
                },
                new GameFlowSong
                {
                    id = "chroma_rush",
                    title = "CHROMA RUSH",
                    artist = "像素热浪  /  演示混音",
                    difficulty = "HARD",
                    bpm = "132 BPM",
                    durationLabel = "每轮 00:10",
                    primaryColor = new Color(0.76f, 1f, 0.38f, 1f),
                    secondaryColor = new Color(1f, 0.32f, 0.60f, 1f),
                    demoMaxRotation = 4f,
                    fullScoreDemo = true
                }
            };
        }

        // ============================================================
        //  选歌大厅
        // ============================================================
        static void BuildLobby(JustDanceGameFlow flow, Transform parent, int layer, TMP_FontAsset font,
            Sprite rounded, Sprite glow, Sprite backdrop, Sprite star)
        {
            GameObject root = CreatePanel(parent, "LobbyOverlay", layer, backdrop, Color.white, true);
            flow.lobbyRoot = root;

            // 背景氛围光：会跟随当前选中曲目的主色变化。
            flow.lobbyHeroGlow = AddImage(root.transform, "HeroAmbientGlow", layer, glow,
                new Color(0.20f, 0.90f, 1f, 0.16f), -30f, 210f, 1140f, 840f, false);
            flow.lobbyHeroGlow.raycastTarget = false;

            Text(root.transform, "Overline", layer, font, "动感街机   /   本地舞台",
                88f, 72f, 780f, 36f, 24f, 18f, 24f, new Color(0.52f, 0.88f, 1f, 1f),
                TextAlignmentOptions.Left, FontStyles.Bold, 5.2f);
            TextMeshProUGUI title = Text(root.transform, "Title", layer, font, "JUST DANCE LAB",
                80f, 112f, 920f, 132f, 108f, 68f, 108f, NearWhite,
                TextAlignmentOptions.Left, FontStyles.Bold | FontStyles.Italic, 1.2f);
            title.enableVertexGradient = true;
            title.colorGradient = new VertexGradient(
                new Color(1f, 1f, 1f, 1f), new Color(0.62f, 0.94f, 1f, 1f),
                new Color(0.76f, 0.72f, 1f, 1f), new Color(0.32f, 0.82f, 1f, 1f));
            Text(root.transform, "Subtitle", layer, font, "选择你的曲目  ·  掌控全场",
                86f, 246f, 820f, 42f, 26f, 18f, 26f, new Color(0.64f, 0.75f, 0.91f, 1f),
                TextAlignmentOptions.Left, FontStyles.Normal, 4.2f);
            // 主卡片：外发光、描边、深色底板、封面。
            Image heroGlow = AddImage(root.transform, "CoverGlow", layer, glow,
                new Color(0.20f, 0.90f, 1f, 0.22f), 38f, 300f, 560f, 560f, true);
            flow.lobbyCoverGlow = heroGlow;
            Image outline = AddImage(root.transform, "HeroOutline", layer, rounded,
                new Color(0.20f, 0.90f, 1f, 0.68f), 76f, 310f, 928f, 628f);
            outline.type = Image.Type.Sliced;
            flow.lobbyHeroOutline = outline;
            Image card = AddImage(root.transform, "HeroCard", layer, rounded, DarkCard, 80f, 314f, 920f, 620f);
            card.type = Image.Type.Sliced;
            card.raycastTarget = true;

            flow.lobbyCoverImage = AddImage(root.transform, "HeroCover", layer, flow.songCovers[0],
                Color.white, 120f, 360f, 410f, 410f, true);
            flow.lobbyCoverImage.preserveAspect = true;

            Text(root.transform, "NowFeatured", layer, font, "当前曲目",
                564f, 356f, 400f, 28f, 20f, 15f, 20f, Cyan,
                TextAlignmentOptions.Left, FontStyles.Bold, 4.0f);
            flow.lobbyTitleLabel = Text(root.transform, "HeroTitle", layer, font, "NEON PULSE",
                562f, 386f, 408f, 112f, 52f, 32f, 52f, NearWhite,
                TextAlignmentOptions.Left, FontStyles.Bold | FontStyles.Italic, 0.5f);
            flow.lobbyArtistLabel = Text(root.transform, "HeroArtist", layer, font, "",
                564f, 492f, 404f, 34f, 21f, 15f, 21f, Muted,
                TextAlignmentOptions.Left, FontStyles.Normal, 1.1f);

            Image diffPill = AddImage(root.transform, "DifficultyPill", layer, rounded, new Color(0.2f, 0.9f, 1f, 0.2f),
                564f, 542f, 164f, 48f);
            diffPill.type = Image.Type.Sliced;
            flow.lobbyDifficultyPill = diffPill;
            flow.lobbyDifficultyLabel = Text(root.transform, "Difficulty", layer, font, "简单",
                572f, 542f, 148f, 48f, 21f, 15f, 21f, Cyan,
                TextAlignmentOptions.Center, FontStyles.Bold, 3f);
            flow.lobbyMetaLabel = Text(root.transform, "HeroMeta", layer, font, "",
                740f, 546f, 228f, 40f, 21f, 14f, 21f, new Color(0.66f, 0.76f, 0.90f, 1f),
                TextAlignmentOptions.Left, FontStyles.Bold, 1.2f);

            Text(root.transform, "BestCaption", layer, font, "历史最佳",
                564f, 623f, 400f, 30f, 20f, 15f, 20f, new Color(0.56f, 0.67f, 0.82f, 1f),
                TextAlignmentOptions.Left, FontStyles.Bold, 3.2f);
            flow.lobbyBestScoreLabel = Text(root.transform, "BestScore", layer, font, "--",
                562f, 645f, 216f, 108f, 90f, 60f, 92f, Gold,
                TextAlignmentOptions.Left, FontStyles.Bold | FontStyles.Italic, 0f);
            Text(root.transform, "BestOutOf", layer, font, "/ 100",
                770f, 696f, 100f, 38f, 23f, 16f, 23f, new Color(0.58f, 0.68f, 0.82f, 0.95f),
                TextAlignmentOptions.Left, FontStyles.Bold, 0.5f);
            flow.lobbyBestStars = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                flow.lobbyBestStars[i] = AddImage(root.transform, "BestStar_" + i, layer, star,
                    new Color(1f, 1f, 1f, 0.16f), 564f + i * 43f, 759f, 36f, 36f);
            }
            flow.lobbyBestMetaLabel = Text(root.transform, "BestMeta", layer, font, "",
                564f, 805f, 412f, 30f, 18f, 13f, 18f, new Color(0.56f, 0.68f, 0.84f, 1f),
                TextAlignmentOptions.Left, FontStyles.Bold, 1.2f);

            flow.lobbyPrevButton = CreateTintButton(root.transform, "PreviousButton", layer, font, rounded, "<",
                24f, 572f, 86f, 86f, new Color(0.07f, 0.10f, 0.19f, 0.96f),
                new Color(0.16f, 0.23f, 0.36f, 1f), new Color(0.03f, 0.06f, 0.11f, 1f), NearWhite, 46f, 26f, 46f);
            flow.lobbyNextButton = CreateTintButton(root.transform, "NextButton", layer, font, rounded, ">",
                970f, 572f, 86f, 86f, new Color(0.07f, 0.10f, 0.19f, 0.96f),
                new Color(0.16f, 0.23f, 0.36f, 1f), new Color(0.03f, 0.06f, 0.11f, 1f), NearWhite, 46f, 26f, 46f);

            flow.lobbyIndexLabel = Text(root.transform, "TrackIndex", layer, font, "曲目 01 / 03",
                342f, 949f, 396f, 34f, 21f, 15f, 21f, new Color(0.57f, 0.75f, 0.93f, 1f),
                TextAlignmentOptions.Center, FontStyles.Bold, 3.4f);
            // 把索引放在主卡底边下方；轨道列表之前留出透气间隔。
            Place(flow.lobbyIndexLabel.rectTransform, 342f, 946f, 396f, 32f);

            Text(root.transform, "AllTracks", layer, font, "全部曲目",
                88f, 980f, 360f, 38f, 28f, 19f, 28f, NearWhite,
                TextAlignmentOptions.Left, FontStyles.Bold | FontStyles.Italic, 1.2f);
            Text(root.transform, "TapHint", layer, font, "点击选歌",
                690f, 984f, 302f, 30f, 19f, 14f, 19f, new Color(0.57f, 0.67f, 0.82f, 0.90f),
                TextAlignmentOptions.Right, FontStyles.Bold, 2.8f);

            flow.lobbyTrackButtons = new Button[3];
            flow.lobbyTrackBackgrounds = new Image[3];
            flow.lobbyTrackOutlines = new Image[3];
            flow.lobbyTrackTitles = new TMP_Text[3];
            flow.lobbyTrackDifficultyLabels = new TMP_Text[3];
            flow.lobbyTrackBestLabels = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                float x = 93f + i * 306f;
                GameObject tile = new GameObject("TrackTile_" + i, typeof(RectTransform), typeof(Button));
                tile.layer = layer;
                tile.transform.SetParent(root.transform, false);
                Place(tile.GetComponent<RectTransform>(), x, 1026f, 282f, 268f);

                Image tileOutline = AddImage(tile.transform, "Outline", layer, rounded, new Color(1f, 1f, 1f, 0.12f),
                    0f, 0f, 282f, 268f);
                tileOutline.type = Image.Type.Sliced;
                Image tileBg = AddImage(tile.transform, "Background", layer, rounded, new Color(0.035f, 0.050f, 0.095f, 1f),
                    2f, 2f, 278f, 264f, false);
                tileBg.type = Image.Type.Sliced;
                tileBg.raycastTarget = true;

                Button button = tile.GetComponent<Button>();
                button.targetGraphic = tileBg;
                button.transition = Selectable.Transition.ColorTint;
                Navigation nav = button.navigation;
                nav.mode = Navigation.Mode.None;
                button.navigation = nav;
                flow.lobbyTrackButtons[i] = button;
                flow.lobbyTrackBackgrounds[i] = tileBg;
                flow.lobbyTrackOutlines[i] = tileOutline;

                Image thumb = AddImage(tile.transform, "Cover", layer, flow.songCovers[i], Color.white,
                    85f, 20f, 112f, 112f);
                thumb.preserveAspect = true;
                flow.lobbyTrackTitles[i] = Text(tile.transform, "Title", layer, font, "", 10f, 143f, 262f, 38f,
                    25f, 16f, 25f, NearWhite, TextAlignmentOptions.Center, FontStyles.Bold | FontStyles.Italic, 0.2f);
                flow.lobbyTrackDifficultyLabels[i] = Text(tile.transform, "Difficulty", layer, font, "简单",
                    18f, 192f, 118f, 28f, 17f, 12f, 17f, Cyan,
                    TextAlignmentOptions.Left, FontStyles.Bold, 1.8f);
                flow.lobbyTrackBestLabels[i] = Text(tile.transform, "Best", layer, font, "最佳 --",
                    128f, 192f, 136f, 28f, 17f, 12f, 17f, Gold,
                    TextAlignmentOptions.Right, FontStyles.Bold, 1.3f);
                Text(tile.transform, "TrackMark", layer, font, "曲目 " + (i + 1).ToString("00"),
                    10f, 230f, 262f, 24f, 15f, 11f, 15f, new Color(0.51f, 0.61f, 0.76f, 0.8f),
                    TextAlignmentOptions.Center, FontStyles.Bold, 2.6f);
            }

            flow.lobbyStartButton = CreateTintButton(root.transform, "StartDanceButton", layer, font, rounded,
                "开始跳舞   >", 110f, 1340f, 860f, 132f,
                new Color(0.76f, 1f, 0.39f, 1f), new Color(0.90f, 1f, 0.65f, 1f),
                new Color(0.54f, 0.82f, 0.26f, 1f), new Color(0.035f, 0.075f, 0.08f, 1f), 44f, 30f, 46f);
            flow.lobbyStartButton.GetComponentInChildren<TextMeshProUGUI>().fontStyle = FontStyles.Bold | FontStyles.Italic;
            flow.lobbyStartButton.GetComponentInChildren<TextMeshProUGUI>().characterSpacing = 2.4f;
            flow.lobbyLeaderboardButton = CreateTintButton(root.transform, "ViewLeaderboardButton", layer, font, rounded,
                "查看排行榜", 220f, 1494f, 640f, 88f,
                new Color(0.075f, 0.105f, 0.20f, 0.97f), new Color(0.14f, 0.21f, 0.35f, 1f),
                new Color(0.035f, 0.060f, 0.12f, 1f), NearWhite, 28f, 20f, 28f);
            flow.lobbyLeaderboardButton.GetComponentInChildren<TextMeshProUGUI>().characterSpacing = 3f;

            Text(root.transform, "KeyboardHint", layer, font, "A / D 或方向键选歌   ·   回车键开始",
                90f, 1628f, 900f, 38f, 21f, 15f, 21f, new Color(0.57f, 0.67f, 0.82f, 1f),
                TextAlignmentOptions.Center, FontStyles.Bold, 1.8f);
            Text(root.transform, "FooterNote", layer, font, "内置演示曲目   ·   成绩保存在本机",
                90f, 1810f, 900f, 32f, 18f, 12f, 18f, new Color(0.45f, 0.55f, 0.72f, 0.9f),
                TextAlignmentOptions.Center, FontStyles.Bold, 1.8f);
        }

        // ============================================================
        //  3 秒倒计时
        // ============================================================
        static void BuildCountdown(JustDanceGameFlow flow, Transform parent, int layer, TMP_FontAsset font,
            Sprite rounded, Sprite glow, Sprite ring, Sprite backdrop)
        {
            GameObject root = CreatePanel(parent, "CountdownOverlay", layer, null, new Color(0.018f, 0.026f, 0.060f, 0.91f), true);
            flow.countdownRoot = root;

            Image ambientA = AddImage(root.transform, "AmbientGlow", layer, glow, new Color(0.24f, 0.9f, 1f, 0.18f),
                40f, 500f, 1000f, 1000f);
            ambientA.raycastTarget = false;
            Image ambientB = AddImage(root.transform, "AmbientGlowB", layer, glow, new Color(1f, 0.28f, 0.66f, 0.12f),
                460f, 1080f, 720f, 720f);
            ambientB.raycastTarget = false;

            flow.countdownIndexLabel = Text(root.transform, "TrackIndex", layer, font, "曲目 01 / 03",
                140f, 184f, 800f, 38f, 25f, 18f, 25f, new Color(0.55f, 0.80f, 0.96f, 1f),
                TextAlignmentOptions.Center, FontStyles.Bold, 5.0f);
            TextMeshProUGUI ready = Text(root.transform, "Ready", layer, font, "准备开始",
                140f, 232f, 800f, 76f, 58f, 36f, 58f, NearWhite,
                TextAlignmentOptions.Center, FontStyles.Bold | FontStyles.Italic, 3.0f);
            ready.enableVertexGradient = true;
            ready.colorGradient = new VertexGradient(Color.white, new Color(0.56f, 0.94f, 1f), new Color(0.80f, 0.71f, 1f), new Color(0.32f, 0.79f, 1f));

            flow.countdownCoverGlow = AddImage(root.transform, "CoverGlow", layer, glow, new Color(0.24f, 0.9f, 1f, 0.24f),
                336f, 300f, 408f, 408f, true);
            flow.countdownCoverImage = AddImage(root.transform, "Cover", layer, flow.songCovers[0], Color.white,
                435f, 364f, 210f, 210f);
            flow.countdownCoverImage.preserveAspect = true;

            flow.countdownTitleLabel = Text(root.transform, "SongTitle", layer, font, "NEON PULSE",
                140f, 588f, 800f, 74f, 54f, 30f, 54f, NearWhite,
                TextAlignmentOptions.Center, FontStyles.Bold | FontStyles.Italic, 0.9f);
            flow.countdownMetaLabel = Text(root.transform, "SongMeta", layer, font, "",
                160f, 664f, 760f, 38f, 22f, 15f, 22f, Muted,
                TextAlignmentOptions.Center, FontStyles.Bold, 1.6f);

            flow.countdownGlow = AddImage(root.transform, "CountdownGlow", layer, glow, new Color(0.24f, 0.9f, 1f, 0.22f),
                180f, 674f, 720f, 720f, true);
            flow.countdownGlow.raycastTarget = false;
            flow.countdownRing = AddImage(root.transform, "CountdownRing", layer, ring, new Color(0.24f, 0.9f, 1f, 0.88f),
                300f, 794f, 480f, 480f, true);
            flow.countdownRing.raycastTarget = false;
            flow.countdownRingRect = flow.countdownRing.rectTransform;

            flow.countdownNumberLabel = Text(root.transform, "Number", layer, font, "3",
                270f, 794f, 540f, 480f, 300f, 190f, 300f, NearWhite,
                TextAlignmentOptions.Center, FontStyles.Bold, 0f);
            flow.countdownNumberRect = flow.countdownNumberLabel.rectTransform;
            MakeCenteredPivot(flow.countdownNumberRect);

            flow.countdownHintLabel = Text(root.transform, "Hint", layer, font, "准备好  ·  舞台属于你",
                140f, 1438f, 800f, 40f, 23f, 16f, 23f, new Color(0.59f, 0.71f, 0.86f, 1f),
                TextAlignmentOptions.Center, FontStyles.Bold, 4f);
            Text(root.transform, "FootNote", layer, font, "3   ·   2   ·   1   ·   开跳",
                140f, 1760f, 800f, 36f, 20f, 14f, 20f, new Color(0.46f, 0.58f, 0.74f, 0.9f),
                TextAlignmentOptions.Center, FontStyles.Bold, 4.4f);
        }

        // ============================================================
        //  完整结算成绩单
        // ============================================================
        static void BuildResults(JustDanceGameFlow flow, Transform parent, int layer, TMP_FontAsset font,
            Sprite rounded, Sprite glow, Sprite ring, Sprite backdrop, Sprite star)
        {
            GameObject root = CreatePanel(parent, "ResultOverlay", layer, backdrop, Color.white, true);
            flow.resultRoot = root;

            GameObject contentGo = new GameObject("ResultContent", typeof(RectTransform));
            contentGo.layer = layer;
            contentGo.transform.SetParent(root.transform, false);
            RectTransform content = contentGo.GetComponent<RectTransform>();
            Place(content, 296f, 302f, 744f, 1440f);
            flow.resultContent = content;

            flow.resultAccent = AddImage(content, "Accent", layer, rounded, Cyan, 0f, 4f, 72f, 8f);
            flow.resultAccent.type = Image.Type.Sliced;
            Text(content, "Complete", layer, font, "本轮完成",
                90f, -8f, 460f, 34f, 22f, 15f, 22f, new Color(0.55f, 0.83f, 1f, 1f),
                TextAlignmentOptions.Left, FontStyles.Bold, 5.2f);

            flow.resultCoverImage = AddImage(content, "SongCover", layer, flow.songCovers[0], Color.white,
                0f, 54f, 144f, 144f);
            flow.resultCoverImage.preserveAspect = true;
            flow.resultSongTitle = Text(content, "SongTitle", layer, font, "NEON PULSE",
                166f, 46f, 466f, 76f, 49f, 28f, 50f, NearWhite,
                TextAlignmentOptions.Left, FontStyles.Bold | FontStyles.Italic, 0.4f);
            flow.resultSongArtist = Text(content, "SongArtist", layer, font, "",
                168f, 124f, 466f, 32f, 20f, 13f, 20f, Muted,
                TextAlignmentOptions.Left, FontStyles.Normal, 1.0f);
            flow.resultMetaLabel = Text(content, "SongMeta", layer, font, "",
                168f, 160f, 520f, 30f, 19f, 13f, 19f, new Color(0.56f, 0.79f, 0.95f, 1f),
                TextAlignmentOptions.Left, FontStyles.Bold, 1.4f);

            flow.resultGradeGlow = AddImage(content, "GradeGlow", layer, glow, new Color(1f, 0.86f, 0.4f, 0.24f),
                -8f, 200f, 288f, 288f, true);
            flow.resultGradeGlow.raycastTarget = false;
            flow.resultGradeRing = AddImage(content, "GradeRing", layer, ring, new Color(1f, 0.86f, 0.4f, 0.86f),
                4f, 212f, 264f, 264f, true);
            flow.resultGradeRing.raycastTarget = false;
            flow.resultGradeLabel = Text(content, "Grade", layer, font, "S",
                40f, 220f, 192f, 232f, 188f, 124f, 188f, Gold,
                TextAlignmentOptions.Center, FontStyles.Bold | FontStyles.Italic, 0f);
            MakeCenteredPivot(flow.resultGradeLabel.rectTransform);

            Text(content, "ScoreCaption", layer, font, "最终得分",
                322f, 202f, 360f, 30f, 21f, 15f, 21f, new Color(0.60f, 0.73f, 0.90f, 1f),
                TextAlignmentOptions.Left, FontStyles.Bold, 4f);
            flow.resultScoreLabel = Text(content, "Score", layer, font, "92",
                316f, 226f, 292f, 166f, 150f, 104f, 150f, NearWhite,
                TextAlignmentOptions.Left, FontStyles.Bold | FontStyles.Italic, 0f);
            Text(content, "OutOf", layer, font, "/ 100",
                594f, 330f, 130f, 42f, 27f, 18f, 27f, new Color(0.58f, 0.68f, 0.82f, 0.95f),
                TextAlignmentOptions.Left, FontStyles.Bold, 0.5f);
            flow.resultStars = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                Image starImage = AddImage(content, "ScoreStar_" + i, layer, star,
                    new Color(1f, 1f, 1f, 0.16f), 324f + i * 54f, 394f, 46f, 46f);
                starImage.preserveAspect = true;
                flow.resultStars[i] = starImage;
            }
            flow.resultNewBestLabel = Text(content, "NewBest", layer, font, "刷新个人最佳",
                323f, 444f, 310f, 30f, 18f, 12f, 18f, Gold,
                TextAlignmentOptions.Left, FontStyles.Bold, 2.3f);
            flow.resultRankLabel = Text(content, "RankLine", layer, font, "",
                556f, 444f, 188f, 30f, 18f, 12f, 18f, new Color(0.61f, 0.72f, 0.88f, 1f),
                TextAlignmentOptions.Right, FontStyles.Bold, 0.8f);

            // 四类判定数量。
            string[] statTitles = { "完美", "不错", "还行", "失误" };
            Color[] statColors = { new Color(0.42f, 1f, 0.72f, 1f), new Color(0.36f, 0.86f, 1f, 1f), new Color(0.72f, 0.64f, 1f, 1f), new Color(1f, 0.42f, 0.54f, 1f) };
            flow.resultStatValues = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
            {
                float x = i * 189f;
                Image card = AddImage(content, "Stat_" + statTitles[i], layer, rounded,
                    new Color(0.045f, 0.065f, 0.13f, 0.96f), x, 490f, 177f, 118f);
                card.type = Image.Type.Sliced;
                AddImage(card.transform, "Stripe", layer, rounded, statColors[i], 64f, 15f, 49f, 4f).type = Image.Type.Sliced;
                Text(card.transform, "Title", layer, font, statTitles[i], 4f, 28f, 169f, 28f, 18f, 12f, 18f, statColors[i],
                    TextAlignmentOptions.Center, FontStyles.Bold, 2.2f);
                flow.resultStatValues[i] = Text(card.transform, "Value", layer, font, "0", 4f, 54f, 169f, 58f, 45f, 28f, 45f, NearWhite,
                    TextAlignmentOptions.Center, FontStyles.Bold | FontStyles.Italic, 0f);
            }

            Image comboBg = AddImage(content, "MaxComboBg", layer, rounded, new Color(0.055f, 0.078f, 0.15f, 0.96f),
                0f, 618f, 744f, 68f);
            comboBg.type = Image.Type.Sliced;
            flow.resultMaxComboLabel = Text(content, "MaxCombo", layer, font, "最大连击   0",
                12f, 618f, 720f, 68f, 26f, 18f, 26f, NearWhite,
                TextAlignmentOptions.Center, FontStyles.Bold, 2.8f);

            flow.resultLeaderboardTitle = Text(content, "BoardTitle", layer, font, "最高分榜",
                0f, 704f, 600f, 36f, 25f, 17f, 25f, NearWhite,
                TextAlignmentOptions.Left, FontStyles.Bold | FontStyles.Italic, 0.6f);
            Text(content, "BoardCaption", layer, font, "本地前五",
                500f, 706f, 244f, 30f, 18f, 12f, 18f, new Color(0.57f, 0.69f, 0.86f, 1f),
                TextAlignmentOptions.Right, FontStyles.Bold, 2.2f);
            flow.resultRows = new GameFlowRow[5];
            for (int i = 0; i < 5; i++)
                flow.resultRows[i] = CreateRow(content, "ResultRow_" + i, layer, font, rounded, 0f, 760f + i * 76f, 744f, 68f, 0.50f);

            flow.resultCurrentRow = CreateRow(content, "CurrentOutsideTop", layer, font, rounded, 0f, 1140f, 744f, 64f, 0.50f);
            if (flow.resultCurrentRow.root != null) flow.resultCurrentRow.root.SetActive(false);

            flow.resultAgainButton = CreateTintButton(content, "DanceAgainButton", layer, font, rounded,
                "再跳一次", 0f, 1250f, 452f, 112f,
                Lime, new Color(0.90f, 1f, 0.64f, 1f), new Color(0.54f, 0.82f, 0.27f, 1f),
                new Color(0.03f, 0.07f, 0.075f, 1f), 37f, 24f, 39f);
            flow.resultAgainButton.GetComponentInChildren<TextMeshProUGUI>().fontStyle = FontStyles.Bold | FontStyles.Italic;
            flow.resultSongsButton = CreateTintButton(content, "BackToSongsButton", layer, font, rounded,
                "返回选歌", 468f, 1250f, 276f, 112f,
                new Color(0.075f, 0.105f, 0.20f, 0.97f), new Color(0.14f, 0.21f, 0.35f, 1f),
                new Color(0.035f, 0.060f, 0.12f, 1f), NearWhite, 29f, 20f, 31f);
            Text(content, "SaveNote", layer, font, "成绩已保存在本机",
                0f, 1384f, 744f, 28f, 17f, 11f, 17f, new Color(0.46f, 0.58f, 0.74f, 0.92f),
                TextAlignmentOptions.Center, FontStyles.Bold, 2f);
        }

        static GameFlowRow CreateRow(Transform parent, string name, int layer, TMP_FontAsset font, Sprite rounded,
            float x, float y, float w, float h, float metaX)
        {
            GameObject root = new GameObject(name, typeof(RectTransform));
            root.layer = layer;
            root.transform.SetParent(parent, false);
            Place(root.GetComponent<RectTransform>(), x, y, w, h);
            Image bg = AddImage(root.transform, "Background", layer, rounded, new Color(0.050f, 0.070f, 0.135f, 0.96f),
                0f, 0f, w, h);
            bg.type = Image.Type.Sliced;
            Image accent = AddImage(root.transform, "Accent", layer, rounded, Cyan, 0f, (h - 44f) * 0.5f, 5f, 44f);
            accent.type = Image.Type.Sliced;
            accent.enabled = false;
            TMP_Text rank = Text(root.transform, "Rank", layer, font, "#1", 20f, 0f, 62f, h, 28f, 18f, 28f, Cyan,
                TextAlignmentOptions.Center, FontStyles.Bold | FontStyles.Italic, 0f);
            TMP_Text score = Text(root.transform, "Score", layer, font, "0", 88f, 0f, 100f, h, h >= 100f ? 48f : 38f, 26f, 48f, Gold,
                TextAlignmentOptions.Left, FontStyles.Bold | FontStyles.Italic, 0f);
            TMP_Text meta = Text(root.transform, "Meta", layer, font, "", metaX * w, 0f, w - metaX * w - 18f, h,
                h >= 100f ? 23f : 20f, 13f, 24f, new Color(0.67f, 0.77f, 0.90f, 1f),
                TextAlignmentOptions.Left, FontStyles.Bold, 0.5f, true);
            return new GameFlowRow { root = root, background = bg, accent = accent, rankText = rank, scoreText = score, metaText = meta };
        }

        // ============================================================
        //  本地排行榜页面
        // ============================================================
        static void BuildLeaderboard(JustDanceGameFlow flow, Transform parent, int layer, TMP_FontAsset font,
            Sprite rounded, Sprite glow, Sprite backdrop, Sprite star)
        {
            GameObject root = CreatePanel(parent, "LeaderboardOverlay", layer, backdrop, Color.white, true);
            flow.leaderboardRoot = root;

            Image ambient = AddImage(root.transform, "AmbientGlow", layer, glow, new Color(0.45f, 0.55f, 1f, 0.16f),
                100f, 620f, 880f, 880f);
            ambient.raycastTarget = false;
            Text(root.transform, "Overline", layer, font, "本地排行榜",
                90f, 104f, 900f, 36f, 24f, 17f, 24f, new Color(0.52f, 0.87f, 1f, 1f),
                TextAlignmentOptions.Left, FontStyles.Bold, 5.2f);
            flow.leaderboardTitleLabel = Text(root.transform, "Title", layer, font, "荣耀殿堂",
                84f, 142f, 912f, 112f, 88f, 56f, 92f, NearWhite,
                TextAlignmentOptions.Left, FontStyles.Bold | FontStyles.Italic, 1.0f);
            flow.leaderboardSubtitleLabel = Text(root.transform, "Subtitle", layer, font, "",
                90f, 258f, 900f, 40f, 24f, 16f, 24f, new Color(0.64f, 0.75f, 0.90f, 1f),
                TextAlignmentOptions.Left, FontStyles.Bold, 1.6f);

            flow.leaderboardTabButtons = new Button[3];
            flow.leaderboardTabBackgrounds = new Image[3];
            flow.leaderboardTabLabels = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                float x = 93f + i * 306f;
                GameObject tab = new GameObject("BoardTab_" + i, typeof(RectTransform), typeof(Button));
                tab.layer = layer;
                tab.transform.SetParent(root.transform, false);
                Place(tab.GetComponent<RectTransform>(), x, 330f, 282f, 76f);
                Image bg = AddImage(tab.transform, "Background", layer, rounded, new Color(0.045f, 0.062f, 0.12f, 0.98f),
                    0f, 0f, 282f, 76f, false);
                bg.type = Image.Type.Sliced;
                bg.raycastTarget = true;
                Image underline = AddImage(tab.transform, "Underline", layer, rounded, new Color(1f, 1f, 1f, 0.04f),
                    16f, 67f, 250f, 4f);
                underline.type = Image.Type.Sliced;
                Button button = tab.GetComponent<Button>();
                button.targetGraphic = bg;
                button.transition = Selectable.Transition.ColorTint;
                Navigation nav = button.navigation;
                nav.mode = Navigation.Mode.None;
                button.navigation = nav;
                flow.leaderboardTabButtons[i] = button;
                flow.leaderboardTabBackgrounds[i] = underline;
                flow.leaderboardTabLabels[i] = Text(tab.transform, "Label", layer, font, flow.songs[i].title,
                    8f, 4f, 266f, 58f, 22f, 15f, 22f, NearWhite,
                    TextAlignmentOptions.Center, FontStyles.Bold, 1.2f);
            }

            flow.leaderboardRows = new GameFlowRow[5];
            for (int i = 0; i < 5; i++)
                flow.leaderboardRows[i] = CreateRow(root.transform, "BoardRow_" + i, layer, font, rounded,
                    90f, 450f + i * 148f, 900f, 130f, 0.30f);

            flow.leaderboardEmptyLabel = Text(root.transform, "Empty", layer, font, "暂无成绩\n来创造第一条记录吧",
                100f, 530f, 880f, 170f, 38f, 26f, 40f, new Color(0.60f, 0.73f, 0.90f, 0.92f),
                TextAlignmentOptions.Center, FontStyles.Bold | FontStyles.Italic, 1.8f, true);
            flow.leaderboardFooterLabel = Text(root.transform, "Footer", layer, font, "",
                90f, 1570f, 900f, 34f, 20f, 14f, 20f, new Color(0.52f, 0.64f, 0.82f, 1f),
                TextAlignmentOptions.Center, FontStyles.Bold, 2.2f);
            flow.leaderboardBackButton = CreateTintButton(root.transform, "BackButton", layer, font, rounded,
                "<  返回选歌", 260f, 1720f, 560f, 100f,
                new Color(0.075f, 0.105f, 0.20f, 0.97f), new Color(0.14f, 0.21f, 0.35f, 1f),
                new Color(0.035f, 0.060f, 0.12f, 1f), NearWhite, 28f, 20f, 28f);
        }

        // ============================================================
        //  UGUI 小工具
        // ============================================================
        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
        }

        static void MakeCenteredPivot(RectTransform rect)
        {
            Vector2 p = rect.anchoredPosition;
            Vector2 s = rect.sizeDelta;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(p.x + s.x * 0.5f, p.y - s.y * 0.5f);
        }

        public static void BuildCoreStatusPanel(JustDanceGameFlow flow)
        {
            if (flow.coreStatusRoot != null)
            {
                flow.coreStatusRoot.SetActive(false);
                return;
            }

            TMP_FontAsset font = ChineseFontAssetBuilder.EnsureChineseFont();
            Sprite rounded = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedPath);
            GameObject root = CreatePanel(
                flow.transform,
                "CoreStatusOverlay",
                flow.gameObject.layer,
                null,
                new Color(0.018f, 0.026f, 0.060f, 0.97f),
                true);
            flow.coreStatusRoot = root;
            flow.coreStatusLabel = Text(
                root.transform, "Message", flow.gameObject.layer, font, "运行状态",
                100f, 650f, 880f, 300f, 38f, 24f, 38f, NearWhite,
                TextAlignmentOptions.Center, FontStyles.Bold, 1.2f, true);
            flow.coreStatusButton = CreateTintButton(
                root.transform, "Action", flow.gameObject.layer, font, rounded,
                "返回选歌", 340f, 1040f, 400f, 100f,
                new Color(0.10f, 0.55f, 0.48f, 1f), new Color(0.16f, 0.72f, 0.62f, 1f),
                new Color(0.06f, 0.36f, 0.32f, 1f), Color.white, 30f, 22f, 30f);
            flow.coreStatusButtonLabel = flow.coreStatusButton.GetComponentInChildren<TMP_Text>();
            root.SetActive(false);
            EditorUtility.SetDirty(flow);
        }

        static GameObject CreatePanel(Transform parent, string name, int layer, Sprite sprite, Color color, bool raycast)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = layer;
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            Stretch(rect);
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = raycast;
            return go;
        }

        static Image AddImage(Transform parent, string name, int layer, Sprite sprite, Color color,
            float x, float y, float w, float h, bool centerPivot = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = layer;
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            Place(rect, x, y, w, h);
            if (centerPivot) MakeCenteredPivot(rect);
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static TextMeshProUGUI Text(Transform parent, string name, int layer, TMP_FontAsset font, string content,
            float x, float y, float w, float h, float fontSize, float minSize, float maxSize, Color color,
            TextAlignmentOptions alignment, FontStyles style, float characterSpacing, bool wrap = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = layer;
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            Place(rect, x, y, w, h);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.enableAutoSizing = maxSize > minSize;
            tmp.fontSizeMin = minSize;
            tmp.fontSizeMax = maxSize;
            tmp.alignment = alignment;
            tmp.fontStyle = style;
            tmp.characterSpacing = characterSpacing;
            tmp.color = color;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            return tmp;
        }

        static Button CreateTintButton(Transform parent, string name, int layer, TMP_FontAsset font, Sprite rounded,
            string label, float x, float y, float w, float h, Color normal, Color highlighted, Color pressed,
            Color textColor, float fontSize, float minSize, float maxSize)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.layer = layer;
            go.transform.SetParent(parent, false);
            Place(go.GetComponent<RectTransform>(), x, y, w, h);
            Image bg = go.GetComponent<Image>();
            bg.sprite = rounded;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
            bg.raycastTarget = true;
            Button button = go.GetComponent<Button>();
            button.targetGraphic = bg;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = normal;
            colors.highlightedColor = highlighted;
            colors.pressedColor = pressed;
            colors.selectedColor = normal;
            colors.disabledColor = new Color(normal.r, normal.g, normal.b, 0.35f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            Text(go.transform, "Label", layer, font, label, 14f, 4f, w - 28f, h - 8f, fontSize, minSize, maxSize, textColor,
                TextAlignmentOptions.Center, FontStyles.Bold, 1.4f);
            return button;
        }

        // ============================================================
        //  程序化贴图
        // ============================================================
        static float SdRoundBox(float u, float v, float radius)
        {
            float r = radius;
            float qx = Mathf.Abs(u - 0.5f) - (0.5f - r);
            float qy = Mathf.Abs(v - 0.5f) - (0.5f - r);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static float RoundedMask(float u, float v, float radiusFraction, int size)
        {
            return Mathf.Clamp01(0.5f - SdRoundBox(u, v, radiusFraction) * size);
        }

        static Color[] MakeRounded(int size, int radiusPx)
        {
            Color[] px = new Color[size * size];
            float r = radiusPx / (float)size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = RoundedMask((x + 0.5f) / size, (y + 0.5f) / size, r, size);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            return px;
        }

        static Color[] MakeGlow(int size)
        {
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(1f - d, 2.4f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            return px;
        }

        static Color[] MakeRing(int size)
        {
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float band = Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.052f);
                    band = band * band * (3f - 2f * band);
                    float ang = Mathf.Atan2(dy, dx);
                    float sweep = 0.18f + 0.82f * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(ang + 0.65f), 1.7f);
                    px[y * size + x] = new Color(1f, 1f, 1f, band * sweep);
                }
            return px;
        }

        static void AddLight(ref Color dst, Color light, float amount)
        {
            if (amount <= 0f) return;
            dst.r += light.r * amount;
            dst.g += light.g * amount;
            dst.b += light.b * amount;
        }

        static void Blend(ref Color dst, Color src, float alpha)
        {
            alpha = Mathf.Clamp01(alpha);
            dst.r = Mathf.Lerp(dst.r, src.r, alpha);
            dst.g = Mathf.Lerp(dst.g, src.g, alpha);
            dst.b = Mathf.Lerp(dst.b, src.b, alpha);
        }

        static void AddDot(Color[] px, int w, int h, float cx, float cy, float radius, Color color, float strength)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - radius * 3f));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(cx + radius * 3f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - radius * 3f));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(cy + radius * 3f));
            float sigma = Mathf.Max(0.35f, radius);
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = dx * dx + dy * dy;
                    float a = Mathf.Exp(-d / (2f * sigma * sigma)) * strength;
                    Color c = px[y * w + x];
                    AddLight(ref c, color, a);
                    px[y * w + x] = c;
                }
        }

        static Color ClampColor(Color c)
        {
            return new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(c.a));
        }

        static Color[] MakeBackdrop(int w, int h)
        {
            Color[] px = new Color[w * h];
            Color top = new Color(0.020f, 0.041f, 0.105f, 1f);
            Color bottom = new Color(0.030f, 0.010f, 0.062f, 1f);
            Color cyan = new Color(0.10f, 0.74f, 1f, 1f);
            Color magenta = new Color(1f, 0.22f, 0.62f, 1f);
            Color violet = new Color(0.45f, 0.32f, 1f, 1f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    Color c = Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, v));
                    float d1 = (u - 0.06f) * (u - 0.06f) + (v - 0.90f) * (v - 0.90f);
                    float d2 = (u - 0.98f) * (u - 0.98f) + (v - 0.15f) * (v - 0.15f);
                    float d3 = (u - 0.55f) * (u - 0.55f) + (v - 0.48f) * (v - 0.48f);
                    AddLight(ref c, cyan, Mathf.Exp(-d1 / 0.22f) * 0.24f);
                    AddLight(ref c, magenta, Mathf.Exp(-d2 / 0.27f) * 0.22f);
                    AddLight(ref c, violet, Mathf.Exp(-d3 / 0.23f) * 0.10f);
                    // 细网格只作为很淡的舞台结构，不能压过文字。
                    if (x % 54 == 0 || y % 54 == 0) AddLight(ref c, new Color(0.44f, 0.64f, 1f, 1f), 0.022f);
                    // 右上/左下很淡的圆弧装饰。
                    float arc1 = Mathf.Abs(Mathf.Sqrt((u - 0.92f) * (u - 0.92f) + (v - 0.10f) * (v - 0.10f)) - 0.24f);
                    float arc2 = Mathf.Abs(Mathf.Sqrt((u - 0.04f) * (u - 0.04f) + (v - 0.08f) * (v - 0.08f)) - 0.17f);
                    if (arc1 < 0.004f) AddLight(ref c, cyan, 0.08f);
                    if (arc2 < 0.004f) AddLight(ref c, magenta, 0.07f);
                    float vx = (u - 0.5f) * 2f, vy = (v - 0.5f) * 2f;
                    float vignette = 1f - 0.22f * Mathf.Clamp01(vx * vx * 0.55f + vy * vy * 0.45f);
                    c.r *= vignette; c.g *= vignette; c.b *= vignette; c.a = 1f;
                    px[y * w + x] = c;
                }
            System.Random rnd = new System.Random(20261229);
            for (int i = 0; i < 105; i++)
            {
                Color tint = i % 7 == 0 ? new Color(1f, 0.80f, 0.52f, 1f) : new Color(0.65f, 0.86f, 1f, 1f);
                AddDot(px, w, h, (float)rnd.NextDouble() * w, (float)rnd.NextDouble() * h,
                    0.55f + (float)rnd.NextDouble() * 0.95f, tint, 0.22f + (float)rnd.NextDouble() * 0.44f);
            }
            for (int i = 0; i < px.Length; i++) px[i] = ClampColor(px[i]);
            return px;
        }

        static Color[] MakeNeonPulse(int s)
        {
            Color[] px = new Color[s * s];
            Color cyan = new Color(0.10f, 0.88f, 1f, 1f);
            Color magenta = new Color(1f, 0.22f, 0.62f, 1f);
            Color violet = new Color(0.48f, 0.28f, 1f, 1f);
            Color warm = new Color(1f, 0.68f, 0.26f, 1f);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                    Color c = Color.Lerp(new Color(0.018f, 0.042f, 0.115f, 1f), new Color(0.052f, 0.016f, 0.125f, 1f),
                        Mathf.SmoothStep(0f, 1f, v));
                    AddLight(ref c, cyan, Mathf.Exp(-((u - 0.12f) * (u - 0.12f) + (v - 0.84f) * (v - 0.84f)) / 0.14f) * 0.34f);
                    AddLight(ref c, magenta, Mathf.Exp(-((u - 0.86f) * (u - 0.86f) + (v - 0.19f) * (v - 0.19f)) / 0.15f) * 0.34f);
                    AddLight(ref c, violet, Mathf.Exp(-((u - 0.5f) * (u - 0.5f) + (v - 0.50f) * (v - 0.50f)) / 0.22f) * 0.13f);

                    float dx = u - 0.5f, dy = v - 0.50f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    for (int k = 0; k < 6; k++)
                    {
                        float r0 = 0.115f + k * 0.082f;
                        float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(r - r0) / 0.021f), 2f);
                        if (a > 0f)
                        {
                            Color tint = Color.Lerp(cyan, magenta, k / 5f);
                            AddLight(ref c, tint, a * (0.70f - k * 0.075f));
                        }
                    }
                    AddLight(ref c, warm, Mathf.Exp(-(r * r) / 0.008f) * 0.28f);

                    // 底部均衡器：条形高度由相位错开，视觉上像正在播放的节拍。
                    float barPhase = 0.07f + (u - 0.08f) / 0.034f;
                    if (u > 0.08f && u < 0.92f)
                    {
                        int bi = Mathf.FloorToInt(barPhase);
                        float lx = barPhase - bi;
                        float barW = 0.22f;
                        float edge = Mathf.Clamp01(Mathf.Min(lx / barW, (1f - lx) / barW));
                        edge = edge * edge * (3f - 2f * edge);
                        float hBar = 0.085f + 0.17f * Mathf.Abs(Mathf.Sin(bi * 1.37f + 0.6f)) +
                                     0.055f * Mathf.Abs(Mathf.Sin(bi * 0.53f + 2.1f));
                        float top = 0.075f + hBar;
                        if (v > 0.072f && v < top)
                        {
                            float fade = Mathf.Clamp01((v - 0.072f) / 0.012f) * Mathf.Clamp01((top - v) / 0.018f);
                            Color bar = Color.Lerp(cyan, magenta, Mathf.Clamp01((u - 0.08f) / 0.84f));
                            bar = Color.Lerp(bar, Color.white, 0.15f);
                            AddLight(ref c, bar, edge * fade * 0.56f);
                        }
                    }
                    // 斜向柔光。
                    float sweep = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs((u + v * 0.55f) - 0.95f) / 0.12f), 3f) * 0.07f;
                    AddLight(ref c, new Color(0.80f, 0.92f, 1f, 1f), sweep);
                    c.a = RoundedMask(u, v, 0.074f, s);
                    px[y * s + x] = ClampColor(c);
                }
            return px;
        }

        static float EllipseDistance(float u, float v, float cx, float cy, float rx, float ry, float radians)
        {
            float du = u - cx, dv = v - cy;
            float cs = Mathf.Cos(radians), sn = Mathf.Sin(radians);
            float xr = du * cs + dv * sn;
            float yr = -du * sn + dv * cs;
            return Mathf.Sqrt((xr * xr) / (rx * rx) + (yr * yr) / (ry * ry));
        }

        static Color[] MakeMidnightOrbit(int s)
        {
            Color[] px = new Color[s * s];
            Color blue = new Color(0.20f, 0.57f, 1f, 1f);
            Color violet = new Color(0.58f, 0.38f, 1f, 1f);
            Color orange = new Color(1f, 0.56f, 0.27f, 1f);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                    Color c = Color.Lerp(new Color(0.022f, 0.034f, 0.095f, 1f), new Color(0.050f, 0.042f, 0.135f, 1f),
                        Mathf.SmoothStep(0f, 1f, v));
                    float dBlue = (u - 0.18f) * (u - 0.18f) + (v - 0.82f) * (v - 0.82f);
                    float dOrange = (u - 0.14f) * (u - 0.14f) + (v - 0.18f) * (v - 0.18f);
                    AddLight(ref c, blue, Mathf.Exp(-dBlue / 0.20f) * 0.30f);
                    AddLight(ref c, orange, Mathf.Exp(-dOrange / 0.16f) * 0.28f);
                    AddLight(ref c, violet, Mathf.Exp(-((u - 0.82f) * (u - 0.82f) + (v - 0.72f) * (v - 0.72f)) / 0.22f) * 0.16f);
                    px[y * s + x] = c;
                }

            System.Random rnd = new System.Random(4242);
            for (int i = 0; i < 90; i++)
            {
                Color tint = i % 9 == 0 ? new Color(1f, 0.75f, 0.55f, 1f) : new Color(0.68f, 0.83f, 1f, 1f);
                AddDot(px, s, s, (float)rnd.NextDouble() * s, (float)rnd.NextDouble() * s,
                    0.5f + (float)rnd.NextDouble() * 1.25f, tint, 0.28f + (float)rnd.NextDouble() * 0.48f);
            }

            float cx = 0.52f, cy = 0.49f, planetR = 0.215f;
            float orbitAngle = -22f * Mathf.Deg2Rad;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                    Color c = px[y * s + x];
                    float q1 = EllipseDistance(u, v, 0.5f, 0.5f, 0.405f, 0.135f, orbitAngle);
                    float q2 = EllipseDistance(u, v, 0.5f, 0.5f, 0.345f, 0.235f, 0.46f);
                    float a1 = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(q1 - 1f) / 0.035f), 2f);
                    float a2 = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(q2 - 1f) / 0.032f), 2f);
                    AddLight(ref c, orange, a1 * 0.62f);
                    AddLight(ref c, new Color(0.70f, 0.64f, 1f, 1f), a2 * 0.45f);

                    float dx = (u - cx) / planetR, dy = (v - cy) / planetR;
                    float rr = dx * dx + dy * dy;
                    if (rr < 1.23f)
                    {
                        float inside = Mathf.Clamp01((1f - Mathf.Sqrt(rr)) * planetR * s);
                        float nz = Mathf.Sqrt(Mathf.Max(0f, 1f - rr));
                        float light = Mathf.Clamp01(0.50f + 0.52f * (-0.44f * dx + 0.55f * dy + 0.70f * nz));
                        Color planet = Color.Lerp(new Color(0.035f, 0.10f, 0.30f, 1f), new Color(0.34f, 0.72f, 1f, 1f), light);
                        AddLight(ref planet, new Color(0.78f, 0.95f, 1f, 1f), Mathf.Pow(light, 5f) * 0.38f);
                        Blend(ref c, planet, inside);
                        float rim = Mathf.Pow(Mathf.Clamp01(1f - nz), 3f) * inside;
                        AddLight(ref c, new Color(0.36f, 0.72f, 1f, 1f), rim * 0.32f);
                    }
                    // 轨道上的一颗小卫星。
                    float mdx = u - 0.784f, mdy = v - 0.626f, md = Mathf.Sqrt(mdx * mdx + mdy * mdy);
                    float moon = Mathf.Clamp01((0.034f - md) * s * 0.5f + 0.5f);
                    Blend(ref c, Color.Lerp(new Color(0.70f, 0.28f, 0.08f, 1f), new Color(1f, 0.75f, 0.44f, 1f),
                        Mathf.Clamp01(0.55f - mdx * 10f - mdy * 10f)), moon);
                    AddLight(ref c, orange, Mathf.Clamp01(1f - md / 0.045f) * 0.08f);
                    c.a = RoundedMask(u, v, 0.074f, s);
                    px[y * s + x] = ClampColor(c);
                }
            return px;
        }

        static Color[] MakeChromaRush(int s)
        {
            Color[] px = new Color[s * s];
            Color lime = new Color(0.76f, 1f, 0.32f, 1f);
            Color pink = new Color(1f, 0.25f, 0.57f, 1f);
            Color yellow = new Color(1f, 0.86f, 0.27f, 1f);
            Color cyan = new Color(0.18f, 0.86f, 1f, 1f);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                    Color c = Color.Lerp(new Color(0.075f, 0.020f, 0.082f, 1f), new Color(0.032f, 0.022f, 0.092f, 1f),
                        Mathf.SmoothStep(0f, 1f, v));
                    float t = u * 0.74f + v * 0.58f + 0.045f * Mathf.Sin((u - v) * 9f);
                    float b = Mathf.Repeat(t * 1.58f + 0.16f, 1f);
                    Color stripe = c;
                    bool hit = true;
                    if (b < 0.20f) stripe = lime;
                    else if (b < 0.39f) stripe = pink;
                    else if (b < 0.54f) stripe = yellow;
                    else if (b < 0.69f) stripe = cyan;
                    else hit = false;
                    if (hit)
                    {
                        float edge = Mathf.Clamp01(Mathf.Min(b, 0.69f - b) / 0.022f);
                        Blend(ref c, stripe, 0.80f * edge);
                        // 条带边缘的发光。
                        float glow = Mathf.Clamp01(1f - Mathf.Abs(b - 0.69f) / 0.07f);
                        AddLight(ref c, stripe, glow * 0.10f);
                    }
                    float sweep = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs((u - v * 0.42f) - 0.58f) / 0.08f), 3f) * 0.12f;
                    AddLight(ref c, new Color(1f, 0.95f, 0.9f, 1f), sweep);

                    float dx = (u - 0.50f) / 0.218f, dy = (v - 0.50f) / 0.218f;
                    float rr = dx * dx + dy * dy;
                    if (rr < 1.13f)
                    {
                        float inside = Mathf.Clamp01((1f - Mathf.Sqrt(rr)) * 0.218f * s * 1.4f);
                        Color vinyl = new Color(0.030f, 0.028f, 0.080f, 1f);
                        float groove = 0.5f + 0.5f * Mathf.Sin((Mathf.Sqrt(rr) * 26f) - 0.5f);
                        AddLight(ref vinyl, new Color(0.42f, 0.40f, 1f, 1f), 0.05f + groove * 0.07f);
                        // 左上高光。
                        AddLight(ref vinyl, new Color(0.9f, 0.8f, 1f, 1f),
                            Mathf.Exp(-((u - 0.43f) * (u - 0.43f) + (v - 0.61f) * (v - 0.61f)) / 0.0045f) * 0.26f);
                        Blend(ref c, vinyl, inside);
                        float rim = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(Mathf.Sqrt(rr) - 1f) / 0.045f), 2f);
                        AddLight(ref c, Color.Lerp(lime, yellow, 0.45f), rim * 0.65f * inside);
                    }
                    // 唱片中心彩色标签。
                    float rr2 = Mathf.Sqrt((u - 0.50f) * (u - 0.50f) + (v - 0.50f) * (v - 0.50f));
                    if (rr2 < 0.087f)
                    {
                        float inside = Mathf.Clamp01((0.087f - rr2) * s * 0.8f);
                        Color label = Color.Lerp(pink, new Color(1f, 0.60f, 0.22f, 1f), Mathf.Clamp01((v - 0.43f) / 0.14f));
                        AddLight(ref label, Color.white, Mathf.Clamp01(1f - rr2 / 0.05f) * 0.18f);
                        Blend(ref c, label, inside);
                    }
                    if (rr2 < 0.018f)
                    {
                        float inside = Mathf.Clamp01((0.018f - rr2) * s * 0.8f);
                        Blend(ref c, new Color(0.025f, 0.025f, 0.065f, 1f), inside);
                    }
                    float fadeTop = Mathf.Lerp(1f, 0.86f, v);
                    c.r *= fadeTop; c.g *= fadeTop; c.b *= fadeTop;
                    c.a = RoundedMask(u, v, 0.074f, s);
                    px[y * s + x] = ClampColor(c);
                }
            return px;
        }

        static Sprite SaveSprite(string assetPath, int w, int h, Color[] pixels, FilterMode filter, Vector4 border = default(Vector4))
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
                imp.maxTextureSize = 2048;
                imp.spritePixelsPerUnit = 100f;
                imp.spriteBorder = border;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }
    }
}
#endif
