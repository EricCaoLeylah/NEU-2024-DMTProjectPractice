# Unity 核心运行与交付说明

## 环境

- TODO: B23 写明 Unity 6000.7.1f1、Python 3.11+、Rider 和 Windows 依赖。
- TODO: B23 记录仓库克隆、Python 环境安装和 Unity 打开项目的步骤。

## 开发运行

- 在 Unity 中打开 `Assets/Scenes/Development/B_CoreDemo.unity`，进入 Play Mode 即可运行假数据演示。场景组件缺失时，可执行菜单 `Dance/Create or Configure B Core Demo` 补齐。
- `FakeDanceDemo` 自动开始 3 秒倒计时，随后等待首个假姿态帧，再进行 4 秒逐拍评分。左侧显示状态、分数、Combo、判定、结算和排行榜；结束后点击“再玩一次”验证状态重置。
- 演示使用模拟歌曲时钟，不启动 Python 后端、不绑定 UDP 5055，也不读取 MP4。正式 UI 可读取 `CurrentFlow`、`LastResult`、`Leaderboard`，并订阅 `DemoStarted`、`Judged`、`DemoCompleted`。
- TODO: B13 记录摄像头镜像、坐标原点、站位和实机校准方法。
- TODO: B23 说明 UDP 5055、视觉后端启动和常见问题排查。

## 测试与验收

- TODO: B17 记录 EditMode、PlayMode 和真实视频集成测试命令。
- TODO: B15 记录正确动作、错误动作和顶置摄像头验收步骤。
- TODO: B18 记录帧率、内存、30 分钟运行和旁观者测试方法。
- TODO: B22 记录反复启动退出后的摄像头及端口释放检查。

## 构建与发布

- TODO: B20 说明 Python 后端和依赖如何随程序分发。
- TODO: B21 记录 Windows64、1080×1920 全屏构建和启动参数。
- TODO: B23 说明曲库、谱面、封面和歌曲配置的放置方式。
- TODO: B25 记录 GitHub Release、备份演示视频和最终交付清单。
