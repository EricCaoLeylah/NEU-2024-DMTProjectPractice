# Unity 核心运行与交付说明

## 环境

- TODO: B23 写明 Unity 6000.7.1f1、Python 3.11+、Rider 和 Windows 依赖。
- TODO: B23 记录仓库克隆、Python 环境安装和 Unity 打开项目的步骤。

## 开发运行

- 在 Unity 中打开 `Assets/Scenes/Development/B_CoreDemo.unity`，进入 Play Mode 即可运行假数据演示。场景组件缺失时，可执行菜单 `Dance/Create or Configure B Core Demo` 补齐。
- `FakeDanceDemo` 自动开始 3 秒倒计时，随后等待首个假姿态帧，再进行 4 秒逐拍评分。左侧显示状态、分数、Combo、判定、结算和排行榜；结束后点击“再玩一次”验证状态重置。
- 演示使用模拟歌曲时钟，不启动 Python 后端、不绑定 UDP 5055，也不读取 MP4。正式 UI 可读取 `CurrentFlow`、`LastResult`、`Leaderboard`，并订阅 `DemoStarted`、`Judged`、`DemoCompleted`。
- TODO: B13 记录摄像头镜像、坐标原点、站位和实机校准方法。
- 视觉后端通过 UDP 5055 发送 12 关节数据，通过 UDP 5056 发送 320×180 JPEG 摄像头预览。右上角姿态窗将预览与骨架按同一 `MirrorX` 方向叠加，便于核对摄像头方向；“旋转 90°”图标按钮让图像和骨架同步顺时针旋转，姿态评分不受预览帧率影响；姿态窗高度随摄像头比例自适应，不留黑边。跟跳或暂停时可使用左上角“暂停 / 继续”和“退出”图标按钮，触屏无需空格键。
- Windows 默认在打开摄像头时依次探测 MSMF、DirectShow 和自动后端，只有读到实际画面才继续；某个后端失败时会释放设备并尝试下一个。可用 `PoseBackend/tests/check_camera_fallback.py` 验证回退逻辑，用 `DanceVisionPose.exe --duration 5 --no-preview` 独立检查发布机摄像头。

### 歌曲目录与谱面加载

- 默认目录文件为 `Assets/StreamingAssets/Songs/catalog.json`，根节点为 `Songs` 数组。每首歌使用 `SongId`、`DisplayName`、`VideoRelativePath`、`ChartRelativePath`、`CoverRelativePath`、`Difficulty`、`JudgementIntervalMs` 字段；资源路径相对于 `StreamingAssets`。
- 控制器通过 `StartSong(songId)` 加载目录和谱面。测试或自定义资源目录可先调用 `ConfigureSongs(catalog, streamingAssetsRoot)`；原有四参数 `StartSong` 入口继续用于假数据和底层联调。
- JSON 谱面根节点为 `Frames` 数组，每帧复用 UDP 姿态字段：`CaptureTimeMs` 和含 12 个关节的 `Joints`。时间戳必须严格递增，坐标和置信度必须位于 0～1；旧字段 `timestamp_ms/points` 也可读取。
- 当前 JSON 字段是临时实现约定，A 提供真实谱面后仍需共同确认格式、坐标原点和镜像方向。

### 播放控制与资源状态

- `PauseSong()` 可暂停倒计时、首帧等待或游玩；`ResumeSong()` 恢复暂停前状态。暂停期间不推进倒计时和评分，游玩暂停时视频同时暂停。
- `RestartSong()` 重开当前歌曲并清空本次成绩；`NextSong()` 按目录顺序切换并在末尾回到第一首。两者都会重置倒计时并复用当前姿态源。
- `ExitToSongSelection()` 停止视频与 Python 后端，释放 UDP 和姿态预览；保留歌曲目录、历史结算与排行榜。UI 可订阅 `SongPaused`、`SongResumed`、`ExitedToSongSelection`。

### 正式 UI 核心模式

- 打开 `Assets/NeonDemo/CoachCueDemo.unity` 可运行正式 UI 核心模式。`JustDanceGameFlow.useCoreGameplay` 默认开启，正式歌曲来自 `StreamingAssets/Songs/catalog.json`。
- UI 与核心共享 `FullscreenVideo` 上的同一个 `VideoPlayer`：核心控制播放、暂停和时钟，UI 负责全屏显示。真实谱面转换为领舞提示，核心判定驱动评语与分数，结算和排行榜读取核心数据。
- 修改场景结构后，可执行菜单 `Dance/Configure UI Core Integration` 补齐组件。关闭 `useCoreGameplay` 可恢复 C 的三首内置演示。

### 运行健康与错误提示

- `PoseSourceHealthMonitor` 监测首帧超时、姿态停滞、持续无效 UDP 包、采集时间回退和后端退出。玩家离开画面只提示；首帧超时仅记录状态，不弹窗也不暂停；其他需要干预的异常会暂停歌曲，恢复有效输入后自动继续。
- 正式 UI 的 `CoreStatusOverlay` 显示启动、播放和健康异常原因。暂停异常可点击“继续”，启动或播放失败会返回大厅并保留错误说明。
- 评分器分别读取玩家与参考画面的宽高比。玩家默认 1280×720，参考画面读取谱面 `VideoWidth/VideoHeight`，避免不同画面比例造成方向误差。

- 实机运行时保持 Unity/Game 窗口在前台。后台未聚焦的 Editor 可能让 `VideoPlayer` 保持暂停；需要自动化验证时，使用有界面的 Editor 运行 PlayMode 测试。

## 测试与验收

- TODO: B17 记录 EditMode、PlayMode 和真实视频集成测试命令。
- TODO: B15 记录正确动作、错误动作和顶置摄像头验收步骤。
- TODO: B18 记录帧率、内存、30 分钟运行和旁观者测试方法。
- TODO: B22 记录反复启动退出后的摄像头及端口释放检查。

## 构建与发布

- 开发机先运行 `PoseBackend/setup.bat`，再执行 `.venv\Scripts\python.exe -m pip install -r PoseBackend/requirements-build.txt` 安装构建工具。运行 `PoseBackend/build.bat` 后，离线后端生成在 `PoseBackend/dist/DanceVisionPose/`。
- Unity 菜单 `Dance/Build Windows Release` 使用 `Assets/NeonDemo/CoachCueDemo.unity` 构建 Windows64 Release，设置 1080×1920，并将冻结后端、模型和 `StartDance.bat` 复制到输出目录。命令行可调用 `Dance.Editor.DanceReleaseBuilder.BuildWindows64`，通过 `-buildOutput` 指定 EXE 路径。
- 发布目录中的 `Dance.exe` 与 `PoseBackend/DanceVisionPose.exe` 同级。直接双击 `Dance.exe` 即可启动游戏和后端；`StartDance.bat` 仅提供文件检查及竖屏启动参数。目标电脑无需安装 Python、PyInstaller 或联网。
- `PoseBackend/models/pose_landmarker_lite.task` 必须随包保留。视频和谱面由 Unity 复制到 `Dance_Data/StreamingAssets/Songs/`；本地视频 `dance_01.mp4` 不进入 Git，构建前必须放到 `Assets/StreamingAssets/Songs/dance_01/`。
- 开发场景仍可直接使用 `PoseBackend/.venv`。`VisionBackendProcess` 优先启动同目录的 `DanceVisionPose.exe`，没有冻结后端时回退到 `.venv/Scripts/python.exe`。
- TODO: B25 记录 GitHub Release、备份演示视频和最终交付清单。
