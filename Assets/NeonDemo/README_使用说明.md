# 选歌大厅 → 3 秒倒计时 → 跟跳 → 结算成绩单与本地排行榜

> **核心集成更新（2026-12-29）**：`CoachCueDemo.unity` 默认开启 `useCoreGameplay`，读取 `StreamingAssets/Songs/catalog.json`，由 `DanceGameController` 接管 UDP、视频时钟、评分和 PlayerPrefs 排行榜。假数据演示仍可通过关闭此开关恢复。
>
> **UI 演示：2026-12-29 第八轮整局流程。** 顶部“工具 → JustDanceLab → 一键搭建领舞小人演示场景”现在生成的是完整可玩的 1080×1920 竖屏 UI 演示：先进入选歌大厅，选择曲目，经过 3 秒倒计时进入带全屏视频背景的领舞跟跳，结束后展示完整成绩单并保存本地排行榜。前七轮的领舞小人、总分五星窄条、顶部灵动评语、六档结算、满分特效和二维遮挡全部保留。
>
> **最新界面调整（2026-12-29）**：①旧版“一键搭建霓虹骨架演示场景”菜单、旧场景和旧生成资源已删除；②跟跳/结算顶部的灵动岛评语恢复英文 `MOVE RATING` / `MISS / KEEP GOING / FAIR / GOOD / GREAT / EXCELLENT`；③跟跳界面的更换视频按钮与 `O` 快捷键已移除，固定使用内置示例视频；④倒计时数字改为正体粗体，不再倾斜。
>
> **演示范围说明**：关闭 `useCoreGameplay` 时，三首内置演示曲共用同一段 8 秒示例视频/音轨，封面、歌名、BPM、难度和成绩都是内置演示设定；分数由 `PoseMatchEvaluator` 对演示姿态逐样本计算。开启真实核心模式后，歌曲、姿态、评分、视频时钟与排行榜均由 `DanceGameController` 提供。
>
> **界面语言**：大厅、倒计时、结算成绩单、排行榜已中文化；顶部评语继续使用原英文评语；歌名、`S/A/B/C` 评级、BPM、键位名称保留英文风格。视频画面里烧录的英文属于内置示例片，暂未改。

### 中文字体

- 工程自带 `Assets/NeonDemo/Fonts/NotoSansSC-Regular.ttf`（Noto Sans SC，SIL Open Font License 1.1；许可文本在同目录 `NotoSansSC-OFL.txt`），换电脑打开不依赖系统字体。
- `工具 → JustDanceLab → 一键搭建领舞小人演示场景` 会通过 `ChineseFontAssetBuilder` 生成 `CoachGenerated/NotoSansSC SDF.asset`（2048×2048、Dynamic，预烘焙 296 个当前界面字符：全部中文文案 + ASCII + `·…—`）。
- 中文界面使用 Noto Sans SC；顶部英文评语仍使用原来的 LiberationSans SDF，`RatingLabelGlowMat.mat` 继续基于 `TextMeshPro/Distance Field` 并开启 `GLOW_ON`。
- 字体资产关闭了 `Clear Dynamic Data On Build`，保证预烘焙图集随工程保存；如果以后新增中文文案出现新字，动态字体可在运行时补齐（或重新执行一键生成菜单预烘焙）。

## 怎么运行（第八轮完整流程）

1. 切回 Unity，等编译转圈结束；有红色报错就先截图。
2. 顶部点 **工具（Tools）→ JustDanceLab → 一键搭建领舞小人演示场景**；已有场景时点 **“重新生成”**。
3. 问保存时点 **“保存”**；它会重建 `Assets/NeonDemo/CoachCueDemo.unity` 和 `CoachGenerated`，不会改你自己的场景。
4. 弹成功提示后点 **“好”**，切到 **游戏（Game）** 窗口，比例选或新建 **1080 × 1920**。
5. 点 **▶ Play**，现在会先看到 **选歌大厅**，不再是旧的直接循环演示。

### 第一次体验的完整步骤

1. **选歌大厅**：3 张曲目卡片分别是 `NEON PULSE`（简单）、`MIDNIGHT ORBIT`（普通）、`CHROMA RUSH`（困难）。点卡片、点 `<` / `>`，或按 `A/D`、左右方向键切换；主卡会显示程序化封面、难度、BPM、每轮时长和本机最高分。最下方 **查看排行榜** 可打开独立排行榜。
2. **开始**：点绿色 **开始跳舞**（或按 `Enter` / `Space`）。
3. **3 秒倒计时**：画面显示 `3 → 2 → 1`，圆环旋转、数字每秒回弹；此时视频保持暂停，HUD 隐藏。倒计时结束自动进入跟跳，视频从 0 秒播放，旧 HUD 全部恢复。
4. **跟跳 10 秒**：右下角磨砂玻璃小人、左侧累计总分与五星窄条、顶部即时评语和之前一样；按 `H` 仍可切换二维遮挡样例。游戏中 `1～6` 的旧六档预览键**不再响应**，避免打断这一轮；六档收尾会在一轮结束时自动按星级播放。想离开这一轮可按 `Esc` 回大厅（本轮不保存）。
5. **完整结算成绩单**：每轮 10 秒结束后自动进入结算页，同时保存成绩。页面包含：曲目封面/歌名/难度/BPM、大号 `S/A/B/C` 评级、0～100 总分、5 颗星、**刷新个人最佳**、本曲名次与本地游玩次数、完美/不错/还行/失误数量、最大连击、本地前五榜单（当前成绩高亮）；若本轮不在前五，会在前五下方单独显示本轮的当前名次行。左侧星级/进度条和顶部英文灵动岛会留在成绩单上层，原来的六档结算/100 分满分特效继续播放。点 **再跳一次** 可直接重玩当前曲目；点 **返回选歌** 回大厅。
6. **排行榜**：大厅点 **查看排行榜**，用三个曲目标签切换查看各自前五。每行显示名次、分数、评级、最大连击和本地时间；无成绩时显示空状态。点 **返回选歌** 回大厅。

### 三首内置演示曲（不是正式曲库）

| 曲目 | 难度 | BPM | 演示设置 | 实测演示成绩 |
|---|---|---|---|---:|
| `NEON PULSE` | EASY | 118 | 常规演示轮，最大摆幅 55° | 92 分 / 5 星 / S |
| `MIDNIGHT ORBIT` | NORMAL | 124 | 常规演示轮，最大摆幅 100° | 76 分 / 4 星 / A |
| `CHROMA RUSH` | HARD | 132 | 满分展示轮，最大摆幅 4° | 100 分 / 5 星 / S |

三首每轮都是 10 秒演示（固定 0.08 秒步长、125 个中点样本），共用 `Assets/NeonDemo/Videos/CoachVideoDemo.mp4`。这些分数是演示姿态经过真实比较器算出的，不是正式舞曲成绩；接真实谱面后应替换这些配置和假数据。

### 成绩与排行榜保存在哪里

- 排行榜由 `DanceLeaderboard` 保存成 JSON，路径在 `Application.persistentDataPath` 下：打包版文件名 `justdancelab_leaderboard.json`；编辑器里按工程路径哈希隔离为 `justdancelab_leaderboard_editor_xxxxxxxx.json`，所以隔离测试副本不会污染实际工程。
- 每首曲目分别排序，分数高者在前；同分看最大连击，再同则先达成者在前。每首最多保留最近 50 条历史，但页面只显示前五。
- 评级规则：`S ≥ 90`、`A ≥ 75`、`B ≥ 60`，其余 `C`。星数由 0～100 总分四舍五入到 0～5 星；92 分是五星普通档，只有真正 100 分才触发满分专属层。
- 要清空本机记录：菜单 **工具 → JustDanceLab → 清除本地排行榜（选歌大厅最高分）**。
- 独立排行榜页面和结算页都是 UI 演示；成绩不会上传到网络，也没有账号。

### 键盘与鼠标

| 位置 | 操作 |
|---|---|
| 选歌大厅 | 鼠标点任意卡片或按钮；`A/D`、左右方向键切换；`Enter`/`Space` 开始；**查看排行榜** 打开排行榜 |
| 独立排行榜 | 点 `NEON PULSE / MIDNIGHT ORBIT / CHROMA RUSH` 标签切换；点 **返回选歌**，或 `Esc/Backspace/B` 返回 |
| 倒计时 / 跟跳 | 倒计时自动进行；跟跳中 `H` 切换二维遮挡样例；`Space` 暂停/继续视频；`R` 从 0 重播视频；`Esc` 放弃本轮回大厅（不保存）。**不再提供更换视频按钮或 `O` 键换片** |
| 结算成绩单 | 点 **再跳一次** 或 `Enter/Space` 重玩当前曲目；点 **返回选歌** 或 `Esc/Backspace` 回大厅 |

倒计时、大厅、排行榜和结算阶段会隐藏视频的暂停提示，也不会响应视频快捷键；只有跟跳阶段响应 `Space` / `R` 与暂停提示。

## 历史：第七轮（2026-12-27 晚）六档最终结算 + 二维深度遮挡

> 以下为第七轮记录；当前默认启动方式已被第八轮整局流程取代。旧数字键 1～6 六档预览只属于历史演示驱动，在当前整局流程中停用；六档效果由结算自动按星级触发。

### 一、左侧最终结算按 0～5 星分成六档

现在是**六套不同档位的收尾配置**，并且 100 分仍然额外加码。次数、时长、颜色、扫光段数都不同，不只是把同一个效果调亮：

| 最终星级 | 顶部评语 | 颜色 | 结算时长 | 星星柔环 | 星屑波次与数量 | 放射星芒 | 竖条扫光 |
|---|---|---|---|---:|---|---|---|
| 0 星 | MISS | 红 | 0.90 秒 | 0 枚 | 无 | 无 | 1 段，最弱 |
| 1 星 | KEEP GOING | 蓝紫 | 1.10 秒 | 1 枚 | 2 波，6＋5 颗 | 无 | 1 段 |
| 2 星 | FAIR | 天蓝 | 1.30 秒 | 2 枚 | 2 波，10＋8 颗 | 很淡 | 1 段 |
| 3 星 | GOOD | 薄荷青 | 1.55 秒 | 3 枚 | 3 波，16＋14＋10 颗 | 中等 | 1 段 |
| 4 星 | GREAT | 金 | 1.80 秒 | 4 枚 | 4 波，24＋22＋18＋16 颗 | 较强 | 2 段 |
| 5 星 | EXCELLENT | 亮金 | 2.00 秒 | 5 枚 | 4 波，30＋28＋24＋20 颗 | 最强 | 2 段 |

具体规则：0 星没有亮星，只有低亮度红色光晕和弱扫光；1～3 星只有单段扫光，1～2 星不出现明显的放射星芒；4～5 星才有双段扫光、更强星芒和四波粒子。实现上由 `StarRatingWidget` 的 `TierDurationScale / TierHaloAlpha / TierRayAlpha / TierSweepAlpha / TierSweepPasses / TierSparkleWaveCount / TierSparkleCount` 统一定义；`settlementDuration=2.0` 是五星档的最大值，低星自动缩短。**100 分仍会在五星档之上额外叠约 2.8 秒的满分效果**（四角星芒、金色呼吸波、额外 34＋30＋26 颗金雨）。

**直接预览六档：** 自动演示正在 Play 时，按主键盘 **1～6**，会分别用 6／22／42／62／82／92 分显示 0～5 星对应的结算（1=MISS，6=EXCELLENT 的 92 分普通档），提前结束这一轮并自动回到演示。这个入口只在演示组件里，接真实数据后不会干扰正式流程；按 7 之类的其他键无效。100 分满分仍看自动演示第 1 轮。

### 二、二维小人的“手在前/在后”和遮挡

可以，而且不用 3D 模型或 3D 动画。给每个关节点增加一个可选的 **`depth`（前后深度）** 标量，就仍用原来的二维 `x、y` 平面图，只靠图层遮挡表达前后：

- 约定：**`depth` 越大越靠近观众，越小越靠后；默认 0 是中间层。** 旧数据不提供这个字段时默认为 0，画面与之前完全一样。
- 12 个点仍用原来的 x、y 坐标；`depth` 只影响线条的前后渲染顺序，不改变位置，也**不参与顶部评分的 8 肢体方向余弦计算**。
- 躯干深度取两肩两髋 4 点的平均值；每根肢体取两端点 `depth` 的平均值。比躯干低超过 `depthTolerance=0.08` 就画在躯干填充后面（会被躯干遮住），高的则画在前面。可以只让“前臂”在后面：让肘接近0、手腕足够负即可；也可以让整条手臂在后面：肘和腕都给负值。
- 绘制层次从后到前是：下划线 → 后方肢体 → 躯干磨砂填充 → 圆头 → 躯干轮廓 → 前方肢体。即使小人被放大到 1.5 倍，这套前后关系也会保留；不同小人之间仍由原来的 0/10 高亮分组排序。

**二维遮挡演示：** 自动演示正在 Play 时按主键盘 **H**，会切到一组四连小人样例（再按 H 切回普通假数据）：

1. 最左蓝衣：**手在身后** —— 肘、腕 `depth` 为负，右臂在躯干填充后，身体表面被挡住。
2. 第二橙衣：**手在身前** —— 和上一个小人的手臂 `x、y` 完全相同，只把肘、腕 `depth` 改成正值，右前臂会画在躯干前面。
3. 第三黄衣：**下蹲** —— 髋降低、膝盖向两侧打开、脚踝收回的二维姿态。
4. 最右蓝衣：**半转身** —— 肩膀变窄、一只手臂横过身体，前景手臂画在上层。

> 这仍然只是二维平面图：没有真正的 Z 坐标运动，也不会自动理解一段视频里的转身；需要离线制谱/姿态提取时给出手腕、肘等点的 `depth`（例如用原 3D 姿态的 z 值或人工标注）。如果只有 x、y 而没有深度，小人会按默认前层画，手在身后就不会自动被遮挡。

### 这轮怎么看、哪些要重新生成

1. 回到 Unity，停掉 Play，等编译完成。
2. 点 **工具 → JustDanceLab → 一键搭建领舞小人演示场景 → 重新生成**（必须重新生成：新字段、`depth` 排序和预览设置要通过菜单写进新场景）。
3. Game 设 1080 × 1920，点 Play。按 **1～6** 预览六档结算；按 **H** 查看二维遮挡样例（再次按 H 恢复自动小人）。
4. 自动演示仍是第 1 轮 100 分 / 2.8 秒满分、第 2 轮 92 分 / 2.0 秒普通档，每轮 10 秒 + 4 秒停留。

## 上一轮（2026-12-27）：结算庆祝再加量

> 下面这一节记录上一轮加入的视觉层；**它们全部保留**。现在“普通2.0秒/四波”等是五星普通档的最大强度，低星按上一节的表逐档缩短/减少。

上一轮把普通结算从 0.9 秒做得更明显，并加入了真正的 100 分满分效果。这一轮继续把收尾做得更丰富，**评分公式以及满分轮/常规轮的交替规则都不变**：

- **五星普通档最高延长到约 2.0 秒**，左侧会成为一套完整的收尾小庆典：
  - 星星和竖条后方亮起更大的临时光晕 `SettlementHalo`（240×800），同时展开一圈 **660×660 的放射星芒** `SettlementRays`，星芒会缓缓旋转，结算结束后关闭。
  - 每颗亮星仍按 0.065 秒的间隔从最下面一颗往上逐颗鼓一下；这次每颗星星还会各自弹出一枚 **136×136 的柔环**（`SettlementRing_0`～`4`），从 0.55 倍扩散到 2 倍并淡出，像一圈圈光波。星环按星星顺序从下往上播放。
  - 窄条上的柔光扫光改成 **两段**从底部升到顶部（第一段 1.0 秒，第二段约 0.72 倍亮度），原来约 64×190 的亮扫光、星辉增强和光点闪动都保留。
  - **星屑从 36 个对象池扩到 96 个**。五星普通档分四波（30／28／24／20 颗）从星星附近**向右上方**喷成星雨，四波间隔约 0.26 秒，2 秒内持续都有金色小星星飞过，不再只是开头闪一下；向右发射也能避免许多粒子飞出屏幕左缘看不见。
- **100 分满分延长到约 2.8 秒**：保留竖条填满到 100%、金色光晕、顶端四角星芒、五颗星呼吸波和暖金条；星芒放射更强、旋转更快，并在普通四波星雨之外，额外加入开场 34 颗、约 1.05 秒处 30 颗、约 1.61 秒处 26 颗金色星雨，所以满分明显比 92 分更盛大。**92 分／5 星只走普通 2.0 秒结算，不会出现满分专属的顶端四角星芒和额外金雨。**
- **演示仍是两轮交替、每轮 10 秒 + 4 秒结算停留**：第 1 轮满分展示轮用 4°，真实走评分器并得到 **100 / 100、5 星、`EXCELLENT`**；第 2 轮常规轮用 55°，途中约 7.8 秒 4 星、约 9.8 秒 5 星，结算 **92 / 100、5 星**。随后再回到满分轮。顶部灵动岛在结算时仍会跟着弹一下。

> 因此：Play 后第 1 轮约 **10 秒**开始满分庆祝（约 2.8 秒，至约 12.8 秒）；继续等到 Play 后约 **24 秒**可对比普通 92 分结算（约 2.0 秒）。Inspector 里 `StarRatingRail` 的 `settlementDuration=2.0`、`fullScoreDuration=2.8`；`CoachCueStrip` 的 `alternateFullScoreRound=true`、`fullScoreRoundMaxRotation=4`。
>
> 这轮新增了 `SettlementRays`、五枚 `SettlementRing_*`、贴图 `CelebrationRays.png` / `SettlementRing.png`，并把星屑池扩到 96。**必须重新点一次 工具 → JustDanceLab → 一键搭建领舞小人演示场景 → 重新生成**；只复制脚本到旧场景不会自动生成这些新对象。

## 第四轮基础（已保留）：能看全四/五星 + 小人下划线 + 不遮挡/裁边 + 结算特效

### 左侧现在计算整轮总分

- 以前左侧的星星/竖条显示“当前这一帧动作值几颗星”，会跟着顶部评语一起上下来回跳。现在**左边专门显示一整轮舞蹈累计的总分**：动作评分仍然是 0～1，乘上该次评分代表的时间后累加。
- 跳舞中，`StarRatingDemoAnimator` 用 `DanceTotalScore` 记录本轮“已拿到的总分进度”：`已累计分 / 本轮满分`，从 0 向上长；左侧竖条和星星只认这个累计进度，不再认某一帧的即时相似度。**竖条是连续的 0～100% 总分进度**（不是只能停在 20%、40%……的整星刻度），星星数由同一份累计进度按原规则四舍五入成 0～5 星。
- 本轮结束（Demo 为 **10 秒**）时结算为**时间加权平均总分**：`平均相似度 × 100`，满分 100；再用这个 0～100 分四舍五入得到最终 0～5 星。结算后左侧停留 **4 秒**展示最终总分，然后自动清零进入下一轮演示（一轮+停留共 14 秒）。顶部灵动岛在跳舞过程中仍是**当前动作的即时评语**；进入结算时顶部也切到最终总分对应的评语，让最后画面上下的总评一致。
- **为了让你能看到四星/五星的累计效果**，常规演示轮的动作摆动用 **55°**（动作更接近 T-Pose、演得更好，**不是改评分公式**）；每轮 10 秒、每 0.08 秒一个中点采样、共 125 个，常规轮最终为 **92 / 100、5 星、`EXCELLENT`**。实测左侧累计总分在 **约 7.8 秒变成 4 星**（竖条约 70%）、**约 9.8 秒变成 5 星**（竖条约 90%），然后才进入结算。满分展示轮另用 4°，会真正评到 100 分，详见上一节。顶部即时评语在常规轮只会在 `EXCELLENT` 和 `GREAT` 之间变化；真实数据分数低时，`MISS/FAIR/GOOD` 等所有等级仍照常显示。
- **竖条变窄**：`ProgressFill` 宽 **22 px**（原 36），`ProgressTrack` 宽 **30 px**（原 44），高度仍 620 / 632 px，光点直径缩到 68 px；仍在原来的中心线 `BarLocalX=68`，星星大小与位置没动。填充仍自下而上，光点跟随总分液面。
- 接真实数据时：禁用 `StarRatingDemoAnimator`，每个摄像头/评估采样调用一次 `DanceTotalScore.AddSample(相似度, 这一采样代表的秒数)`。例如每帧调用时权重传 `Time.unscaledDeltaTime`。**重要：左侧不要再每帧传即时 `r.similarity` 给 `starWidget.ShowScore`**；正确调用见下面“真实接入”。

### 顶部评语：斜体＋渐变＋发光（上一轮已加，保留）

- **顶部主评语**（`MISS / KEEP GOING / FAIR / GOOD / GREAT / EXCELLENT`）是**粗斜体**（`Bold | Italic`），字面用 TMP 四角顶点渐变：五星 `EXCELLENT` 从象牙白向暖金橙过渡，四星 `GREAT` 是更亮的金橙，低星从各自等级色提亮渐变到同色系深色。评语自己用独立材质 `RatingLabelGlowMat`（`TextMeshPro/Distance Field` + `GLOW_ON`），外发光颜色、强度、扩散范围随等级从克制变成明亮，五星还带很轻的流光呼吸；顶部小字 `MOVE RATING`、胶囊底板和下方强调线保持不变。要调整可看 `RatingIslandWidget` 的 `tierColors`、`ApplyLabelGradient` 和生成出来的 `RatingLabelGlowMat`；不需要装 DOTween。
- **下划线 UI**：每个领舞小人的根节点下新增 `Underline` 子物体（LineRenderer，本地坐标从 `(-0.44,-0.96)` 到 `(0.44,-0.96)`、线宽 0.065、同一套 `CoachGlassStrokeMat`）。它的颜色由 `CoachCueIconView.SetColor` 与小人共用同一 `_NeonColor`（实测青/橙/黄完全一致）；**因为它是小人的子物体，所以移动、放大到 1.5 倍、消失/爆炸回收时都自动整体跟随**，不用单独维护一套动画时间。
- **不再遮挡/裁边**：把领舞相机正交尺寸从 `1.3` 放大到 **`1.85`**（看到高度 3.7、`stripHalfWidth=3.7`、`CoachCueExplosionFx.pixelsPerWorldUnit≈70.27`），1.5 倍小人的头顶、脚底和放大后的下划线都有余量留在 520×260 视口里。放大时还给该小人额外向左让位 **`highlightShiftX=-0.56`** 世界单位，与右侧下一位拉开空隙；同时 `CoachCueStrip` 给放大的这个小人及下划线设 `sortingOrder=10`（普通小人 0），让它盖在邻座上方。实测放大时图标 AABB x=[-3.290,-0.938]、y=[-1.609,1.289]，相机视野 x=[-3.70,3.70]、y=[-1.85,1.85]；爆炸前一帧左边界仍有 0.21 世界单位余量，且与相邻小人的 AABB 不再相交。
- **滑动小人放大/爆炸**：到达逻辑位置 `highlightAtX=-1.55` 前 `0.35` 世界单位从 1 倍平滑长高，到点正好 **1.5 倍**、保持完全不透明；继续滑 `explosionHold=0.24` 秒，到逻辑位置 `ExplosionAtX=-2.28728` 时本尊和下划线一起消失，只炸出 **16 片同色玻璃碎片**（径向飞散、旋转、受重力下坠并缩小淡出，约 0.7 秒收干净）。**没有冲击环、中心爆闪、星芒或火星**；对象池只有 32 个 `CueBurstShard`。碎片原点用 `VisualXAt(ExplosionAtX)`（也就是让位后的真实大图中心），不会从旁边炸开。注意 `previousX`/爆炸判定仍使用未偏移的逻辑 X，额外左移只影响视觉位置。
- **结算特效（2026-12-27，按星级分档）**：一轮到 10 秒时，`StarRatingDemoAnimator.FinishRound` 在最终总分/5 星确定后调用 `starWidget.PlaySettlementEffect()` 和 `ratingIsland.PlaySettlementPulse()`。每颗星的档位按上表调用；**五星普通档**约 **2.0 秒**、四波共 102 颗星屑，包含放射星芒 `SettlementRays`、240×800 临时光晕、五颗 `SettlementRing_*` 柔环和两段扫光。真正的 100 分还会自动叠加约 **2.8 秒**的满分效果：金色光晕与更快的旋转星芒、顶端四角星芒、五颗星呼吸波，并在普通四波之外额外补三轮金色星雨。所有档位结束后只保留最终分数显示，**不会一直闪**。结算停留仍是 4 秒。
- 在 Inspector 选中 `CoachCueStrip` 可调：`highlightAtX`（逻辑上在哪里到 1.5 倍）、`highlightRampDistance`（提前多长距离开始放大）、`highlightShiftX`（放大时额外左移多少，默认 -0.56，0 = 不让位）、`highlightScale`（默认 1.5）、`explosionHold`（放大后停多久再爆）、`explosionShardCount`（碎片数量，默认 16，范围 6～24）。`scrollSpeed` 越大滑得越快，也会让间距同步变宽（当前 3.072）；`cueInterval` 越大表越稀、到点节奏越慢。当前动作源为 12 帧/秒，`cueInterval=10/12≈0.833` 秒，即每 10 帧取 1 帧显示，间距 = 3.072 × 0.833 ≈ 2.56（与 1.6 秒/1.6 速度时一致）。领舞相机 `CoachCueCamera` 的 `Orthographic Size` 现在是 1.85，**不要再改回 1.3**，否则 1.5 倍小人会再次被裁上下边缘。
- `explosionFx` 挂在 `Canvas → CueViewport → CueExplosionLayer` 上，搭建菜单会自动绑定；`StarRatingRail` 上可调 `settlementDuration=2.0`（五星档最大值，低星自动缩短）、`fullScoreDuration=2.8`；`CoachCueStrip` 上可调 `alternateFullScoreRound=true`、`fullScoreRoundMaxRotation=4`、`allowTierPreview=true`。重新生成场景会按上面的默认数值重写。

## 全屏视频背景（新增）

### 当前视频行为（已移除更换视频入口）

1. 跟跳使用场景 `Canvas → FullscreenVideo` 上绑定的 **Default Clip**（当前为内置示例 `CoachVideoDemo.mp4`），在 3 秒倒计时结束后从 0 秒播放。
2. 跟跳界面**不再生成左上角 `CHANGE VIDEO` 按钮**；`O` 键、点击画面换片、旧的“清除全屏视频的上次打开记录”菜单均已移除。生成器把 `rememberLastFile` 设为 `false`，不会加载以前选过的外部路径。
3. 跟跳中仍可 **Space** 或 **鼠标左键点视频画面**暂停/继续，**R** 从 0 秒重播；暂停时左上角显示 `PAUSED / SPACE TO CONTINUE`。`H` 切换二维遮挡样例。Esc 放弃本轮回大厅。
4. 以后接真实曲目时，由集成的核心逻辑通过 `FullscreenVideoBackdrop.PlayClip(VideoClip)` / `PlayFile(string)` 选曲，或直接在 Inspector 换 **Default Clip**；当前演示界面不再提供手动换片按钮。

`FullscreenVideo` 下仍有 `VideoReadabilityShade` 柔和暗角，只在视频可见时启用；不需要时可调透明度或 `Dim Amount`。仍可调：

- **Loop**：循环播放，示例片默认开。
- **Dim Amount**：整屏轻微压暗，默认 `0.14`。
- **Max Texture Long Edge**：视频 RenderTexture 最长边上限，默认 `3840`。
- **Start Playback**：生成器设为关闭，由倒计时结束后的流程调用 `Replay()` 才播放。

### 真实核心接入

- `JustDanceGameFlow.useCoreGameplay=true` 时关闭 `CoachCueDemoAnimator` 和 `StarRatingDemoAnimator`，使用正式曲库与核心控制器。
- `PoseFrame` 的毫秒时间戳转换为 `CoachCueChart` 的秒，按 `Cue Interval`（当前 10/12≈0.833 秒，即 12fps 动作源每 10 帧取 1 帧）抽样给 `CoachCueStrip`，`Scroll Speed` 当前为 3.072（间距约 2.56 世界单位）；每帧使用共享 `VideoPlayer.time` 驱动提示条。
- 核心 `PoseJudgement.Similarity` 驱动顶部评语，核心累计分驱动左侧总分；结算将 `SongResult` 转为 UI 成绩单。
- 正式模式只读核心 `LocalLeaderboard`，不写演示排行榜。`FullscreenVideoBackdrop` 负责画面显示，`SongVideoPlayer` 负责播放控制与时钟，两者共享同一个 `VideoPlayer`。
- 核心健康异常会自动暂停，恢复有效输入后自动继续；`CoreStatusOverlay` 显示具体原因，启动或播放失败会返回大厅并显示错误。评分器按玩家与参考画面的宽高比补偿方向向量。
- 已通过真实 `dance_01.mp4` 加假姿态的 PlayMode 测试，覆盖开赛、非零视频时钟、暂停、继续和退出清理；后台未聚焦的 Editor 可能暂停视频，实机运行请保持 Game 窗口前台。完整曲终、音频听感与 Windows 发布仍需验收。

## 左侧整轮总分 UI + 顶部即时/结算评语

评语与总分是**两块分开的 UI**，职责不要混在一起：

1. **左侧 `StarRatingRail`（整轮总分星星 + 窄竖条）**：没有常驻底板、没有文字。靠屏幕左缘竖排 5 颗星，**从最下面一颗开始向上点亮**，和竖条增长方向一致；星星右侧是一根 **22 px 宽**的窄竖条（底轨 30 px），按 **0～100% 的累计总分进度**从底向上连续填充，光点跟随总分液面。每颗星有回弹和背后辉光，总星数越高呼吸/辉光/星屑越强。**它不再显示当前这一帧动作值几星**；具体累计规则和满分轮/常规轮的 Demo 结果见开头最新一节。结算时有约 2.0 秒的“放射星芒 + 五枚星环 + 四波星雨 + 两段扫光”，真正 100 分还会额外叠加约 2.8 秒的金色光晕、顶端四角星芒、五颗星呼吸波和额外金色星雨。
2. **正上方中央 `RatingIsland`（精致的灵动岛评语胶囊）**：独立的深色渐变圆角胶囊，只负责评语：`MISS`(0)、`KEEP GOING`(1)、`FAIR`(2)、`GOOD`(3)、`GREAT`(4)、`EXCELLENT`(5)。胶囊内还有三层装饰：顶部小字 `MOVE RATING`、左右随等级变亮并轻轻摆动的四角星芒、底部随等级变长变亮的柔光强调线；外面有彩色呼吸辉光和飞散星屑。**跳舞中它显示当前动作的即时评语（本版 Demo 的 55° 摆动只在 5 星 `EXCELLENT` 和 4 星 `GREAT` 之间变化）；本轮结束后的 4 秒结算停留里，它也切换到最终总分对应的 `EXCELLENT`，并轻弹一次**，让最后画面上下的总评一致。真实接入时分数低到 0～2 星，`MISS / KEEP GOING / FAIR` 等仍会正常出现。

`StarRatingWidget` 的 `ShowTotalScore(0..1)` 是新的左侧入口：传入总分（或已累计的总分进度），竖条连续填到该值，星数用 `PoseMatchEvaluator.SimilarityToStars` 四舍五入。`ShowStars(n)` 仍可用于只显示固定星级（等价于总分 `n/5`）；旧的 `ShowScore` 名称保留兼容，但现在等价于 `ShowTotalScore`，**别再把单帧即时 `r.similarity` 直接喂给左侧**。

### 真实接入：总分怎么算、怎么调

关闭 `CoachCueDemo` 上的 `StarRatingDemoAnimator`，用 `Runtime/DanceTotalScore.cs` 自己累计：

```csharp
// live：实时摄像头姿态的 12 个 Joint；chart：导入视频提取的 CoachCueChart
PoseMatchResult r = PoseMatchEvaluator.CompareToChart(
    live, liveAspect, videoPlayer.time, chart, tolerance: 0.25f);

// 每次采样都加入总分累计器；每帧调用时权重直接传这一帧的时间。
totalScore.AddSample(r.similarity, Time.unscaledDeltaTime);

// 跳舞中：左侧显示已拿到手的累计总分进度（满分对应整首歌的时长）。
starWidget.ShowTotalScore(totalScore.RunningPoints01(songDurationSeconds));
// 顶部仍是当前动作的即时评语。
ratingIsland.ShowScore(r.similarity);

// 歌曲结束：int 总分 0..100，再按总分显示最终星星和（可选）顶部最终评语。
float finalTotal = totalScore.Total100 / 100f;
starWidget.ShowTotalScore(finalTotal);
ratingIsland.ShowScore(finalTotal);   // 如果结算时也想让顶部显示最终总评
```

`DanceTotalScore` 的关键口径：

- `AddSample(similarity01, weightSeconds)`：存入 `相似度 × 权重秒数`。按帧调用、权重传 `Time.unscaledDeltaTime`，就是**时间加权平均**；忽略暂停/卡死时不要传那段纯停顿时间（或像 Demo 一样传名义采样步长）。NaN、无穷和 0/负权重会被忽略。
- `Average01`：最终平均相似度 0～1；`Total100`：四舍五入后的 0～100 总分；`Stars`：按 `Total100` 取整后再四舍五入成 0～5 星（这样 50 分整一定是 3 星，不会因 49.999% 的浮点误差掉星）。
- `RunningPoints01(roundDuration)`：`已累计加权分 / roundDuration`，随舞蹈进行只增不减；本轮结束分母恰好是整轮时长，所以和最终 `Average01` 一致。
- 演示里采用**固定时间表中点采样**（默认 10 秒 / 0.08 秒 = 125 个样本，名义步长 0.08 秒），不受游戏帧率抖动影响；接真实数据时不需要用这套固定采样，按实际评估频率传时间权重即可。

也可直接比较两帧：`PoseMatchEvaluator.Compare(playerJoints, playerAspect, referenceJoints, referenceAspect)`。比较的是 8 根肢体的方向余弦（肩→肘、肘→腕、髋→膝、膝→踝）；上肢权重合计 0.66、下肢 0.34；置信度低于 0.5 或长度接近 0 的肢体跳过，剩余权重重新归一化。星级换算集中在 `PoseMatchEvaluator.SimilarityToStars`，评语文案在 `RatingIslandWidget.tierLabels`。

本机 Unity 工程需要 TextMeshPro Essentials；生成脚本会尝试自动导入，首次若提示正在导入，稍等再点一次生成菜单即可。界面所用星形、辉光、圆角磨砂底板贴图都由脚本自动生成到 `CoachGenerated`，无需手动画。

## 接入队友的真实数据

数据类在 `Runtime/CoachCueChart.cs`：

```text
CoachCueChart
  aspect: 源视频宽高比（宽 ÷ 高）
  keyframes: 按时间排列的关键帧数组
     time: 秒
     joints: 12 个点，每点 x、y 为归一化坐标（左上原点），conf 为置信度
             depth（可选）：前后层级，越大越靠前、越小越靠后，默认 0
```

12 个点顺序：左肩、右肩、左肘、右肘、左腕、右腕、左髋、右髋、左膝、右膝、左踝、右踝。

接入步骤：

1. 让视觉/谱面同学从参考视频筛出关键动作，建议每拍（约 0.5–0.75 秒）或动作峰值保存一帧 12 关节，导出同结构 JSON；用 `JsonUtility.FromJson<CoachCueChart>(json)` 读取。
2. 调 `strip.SetChart(chart)` 一次。
3. 游玩时每帧调 `strip.SetTime(videoPlayer.time + previewOffset)`。`previewOffset` 是提前预看秒数，让“当前时间要做的动作”提前滑到左边，例如先试 0.5–1 秒；不接视频时可直接用 `videoPlayer.time`。如果真实关键帧太密，先在离线制谱时拉开间隔（只在关键姿态留点），不要把所有原始视频帧都塞进来。
4. 不需要实时画面、MediaPipe、摄像头或 UDP 才能显示提示条；Unity 只消费离线关键姿态。
5. 关闭 `CoachCueDemoAnimator`，否则它内置的演示时间轴会覆盖外部传入的时间。

`CoachCueIconView` 会自动将每帧姿态以髋部中点为原点、以肩到髋长度定比例、把躯干竖直摆正，所以曲线或透视造成的选手位置/大小变化不会让图标忽大忽小。每个图标保留手臂、抬膝等二维姿势差异。若关键点带有 `depth`，相差超过 `depthTolerance=0.08` 的肢体将按前后顺序画在躯干填充后面或前面；不提供 `depth` 时与旧版显示一致。

提示条宽度、速度、疏密、消失位置在 Inspector 选中 `CoachCueStrip` 可调：`scrollSpeed` 越大滑得越快（当前 3.072），但间距也会同步变宽；`cueInterval` 越大表越稀、到点节奏越慢（当前 10/12≈0.833 秒，对应 12fps 动作源每 10 帧取 1 帧显示）；放大点、爆炸延迟、碎片数量见上一节。

## 文件说明（新版）

- `Runtime/NeonSkeletonTypes.cs`：公共 `Joint` 数据结构，包含 `x、y、conf` 和可选的 `depth`。
- `Runtime/CoachCueChart.cs`：关键帧数据结构。
- `Runtime/CoachCueIconView.cs`：把一个关键姿态画成圆头粗笔画小人；脚下同色 `underline`（LineRenderer，子物体随根节点缩放/隐藏）、`SetColor` 同色上色、`SetRenderOrder` 让放大/将消失的小人盖在邻座上方；第六轮加入二维 `depth` 排序：躯干填充在深色后层肢体之前，前层肢体在躯干/头之后，所有顺序都限制在各自的0或10高亮组内。
- `Runtime/CoachCueStrip.cs`：对象池、配色、按时间横向滑动、中间放大（附额外左移让位 `highlightShiftX=-0.56` 与 `VisualXAt`）和碎片爆炸触发；输入接口 `SetChart`、`SetTime`。
- `Runtime/CoachCueExplosionFx.cs`：极简碎片爆炸：32 个 UGUI 玻璃碎片对象池；只做同色碎片径向飞散、重力下坠、旋转缩小淡出，没有光环/爆闪/火星。
- `Runtime/CoachCueDemoAnimator.cs`：仅演示用假关键帧与循环时间轴；接真实数据后禁用。可按 H 切换到四组二维遮挡样例（右臂在后、右臂在前、下蹲、半转身）；调用 `SetDepthShowcase(true/false)` 也可。
- `Runtime/PoseMatchEvaluator.cs`：12 关节八肢体方向余弦加权，支持实时帧 vs 参考帧 / 时间窗口内最佳关键帧 / 星级换算。
- `Runtime/DanceTotalScore.cs`：整轮总分累计器（纯数据）；按相似度×时间加权，提供 `RunningPoints01`、`Average01`、`Total100`、`Stars`，可重置。
- `Runtime/StarRatingWidget.cs`：左侧整轮总分界面：五颗竖排星 + 22px 窄竖条连续填充 0～100% 总分；`ShowTotalScore(0..1)` 是总分入口，发光/星屑随总星数增强。`PlaySettlementEffect()` 按 0～5 星分六档（`settlementStars`、`Tier*` 配置表；0.9～2.0 秒、颜色/光强/星环/波次/扫光段数不同），五星档包含 `settlementRays` 放射星芒 + `settlementHalo` 光晕 + `settlementRings[5]` 星环 + 两段 `settlementSweep` 扫光 + 四波 `BlastCelebrationSparkles` 星雨；`ShowTotalScore(1f)` 才触发约 2.8 秒的满分特效（`fullScoreFlare` 四角星芒 + 金色光晕/星芒 + 五颗星呼吸波 + 额外两波金色星雨，`IsFullScorePlaying/FullScoreProgress`）。`sparkles[96]`，普通 92 分五星不会触发满分分支。`PreviewSettlementAtScore(score)` 是预览快捷入口。
- `Runtime/RatingIslandWidget.cs`：顶部独立评语灵动岛的缩放、外发光、文字回弹与星屑动画；主评语粗斜体、渐变与 TMP 发光材质；新增 `PlaySettlementPulse()` 让结算时顶部再轻弹一次。
- `Runtime/FullscreenVideoBackdrop.cs`：全屏视频层；VideoPlayer + RenderTexture 等比铺满裁切、默认 VideoClip / 外部文件 URL 播放、循环、暂停 / 重播 / 键盘快捷键、Windows 文件选择框、上选文件记忆、左上角按钮与状态提示。
- `Runtime/StarRatingDemoAnimator.cs`：演示用 T-Pose 与旋转实时姿态；`roundDuration=10f`、每 0.08s 中点采样共 125 个。`alternateFullScoreRound=true` 时第 1 轮为满分展示轮（`fullScoreRoundMaxRotation=4°`，真实评出 100 分 / 5 星，触发满分特效），第 2 轮为常规轮（`maxRotation=55°`，约 7.8s 到 4 星、约 9.8s 到 5 星，结算 92 分 / 5 星，只播放五星普通档），两轮交替；每轮停留 4 秒。`allowTierPreview=true` 时主键盘 1～6 分别以示例分数预览 0～5 星六档，`tierPreviewHold=4.2s` 后恢复自动轮；接真实数据后禁用。
- `Runtime/JustDanceGameFlow.cs`：整局流程控制器（大厅 → 倒计时 → 跟跳 → 成绩单）；真实核心模式下读取正式曲库，连接 UDP、视频时钟、核心评分和核心排行榜；关闭 `useCoreGameplay` 时保留三首内置演示曲及 `StartManagedRound` / `BeginManagedTimeline` 演示驱动。
- `Runtime/DanceLeaderboard.cs`：本地 JSON 排行榜数据层（`DanceRunResult`、`DanceLeaderboard`）；每首排序/保留最多 50 条，`Add` 写入并返回名次，`BestScore`/`GetTop`/`ClearAll`；评级 S/A/B/C 与总分行星规则。
- `Editor/GameFlowUiBuilder.cs`：程序化生成大厅、倒计时、成绩单、独立排行榜四套界面，以及 `FlowRounded/FlowGlow/FlowRing/FlowBackdrop/FlowCover_*.png`；创建 `JustDanceGameFlow` 并绑定所有控件、三首演示曲与封面。不依赖 DOTween。
- `Editor/ChineseFontAssetBuilder.cs`：从 `Fonts/NotoSansSC-Regular.ttf` 生成/更新 `CoachGenerated/NotoSansSC SDF.asset`，预烘焙当前全部界面字符并输出 Distance Field 材质；字体和 OFL 许可在 `Assets/NeonDemo/Fonts/`。
- `Shaders/CoachGlassInk.shader`：四肢轮廓与圆头的磨砂玻璃着色器（颗粒、反光、球面高光）。
- `Shaders/CoachGlassFill.shader`：胸腹填色玻璃片的乳浊染色、渐层、反光、内缘亮边。
- `Shaders/CoachGlassUiComposite.shader`：把透明底预乘 Alpha 的 RT 正确叠到游戏 UI 上。
- `Shaders/CoachFlatColor.shader`：上一版平涂色旧材质，保留但新版不再使用。
- `Editor/CoachCueDemoBuilder.cs`：一键生成菜单与场景；领舞相机正交尺寸 1.85、`stripHalfWidth=3.7`、给每个 icon 生成 Underline、绑定 `highlightShiftX=-0.56`、10 秒演示/常规轮 55°/满分轮 4° 交替/4 秒结算，并写入六档预览和 H 遮挡样例的参数。
- `Editor/CoachCueExplosionUiBuilder.cs`：只生成 `CueBurstShard.png` 和 32 个碎片对象池，绑定 `CueExplosionLayer`；重新生成时会删掉旧版 `CueBurstRing/Spark/Flash.png`。
- `Editor/FullscreenVideoUiBuilder.cs`：生成 `FullscreenVideo` 层、仅暂停/报错时出现的状态提示、柔光暗角贴图以及 UI 输入所需的 EventSystem；不再生成更换视频按钮。
- `Editor/StarRatingUiBuilder.cs`：生成左侧窄条（30px 底轨 / 22px 填充 / 68px 光点）、结算扫光 `SettlementSweep`、临时光晕 `SettlementHalo`、放射星芒 `CelebrationRays.png` / `SettlementRays`、星环贴图 `SettlementRing.png` / 五枚 `SettlementRing_*`、满分四角星芒 `FullScoreFlare.png` / `FullScoreFlare`、96 个星屑对象，以及顶部英文灵动岛（LiberationSans SDF、粗斜体渐变发光 `RatingLabelGlowMat`）。
- `Videos/CoachVideoDemo.mp4`：自带的 8 秒示例视频（H.264 + AAC）。

生成的资产在 `Assets/NeonDemo/CoachGenerated` 和 `Assets/NeonDemo/CoachCueDemo.unity`。删除整个 `Assets/NeonDemo` 文件夹可移除全部演示。

## 旧骨架已移除

旧版“一键搭建霓虹骨架演示场景”菜单、`NeonSkeletonDemo.unity` 和旧 `Generated` 资源已删除。现在工具菜单只保留“一键搭建领舞小人演示场景”和“清除本地排行榜（选歌大厅最高分）”。`NeonSkeletonTypes.cs` 仍保留，因为当前评分和二维遮挡复用了其中的 `Joint`、`NeonJudge` 等类型；旧的 `NeonSkeletonView / NeonSkeletonDemoAnimator` 脚本暂留作后续真实玩家骨架复用，但不再有生成菜单或旧场景入口。
