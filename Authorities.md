# 目录权限与协作约定

## 1. 基本原则

- 三名成员均可读取整个仓库。
- 本文中的“写入权限”指代码和目录的维护责任；实际修改通过 Git 分支和 Pull Request 完成。
- 修改其他成员负责的目录前，先由对应负责人 review。
- 发现跨模块问题时，在 PR 或 Issue 中说明，不直接覆盖他人的工作。

## 2. 成员目录权限

| 成员 | 可直接维护的目录 | 需要共同确认的修改 |
| --- | --- | --- |
| A：Python 视觉与谱面 | `PoseBackend/`；`Assets/StreamingAssets/Songs/` 中的谱面、参考视频和音频 | `Contracts/` 中的数据协议；影响 Unity 读取方式的谱面格式 |
| B：Unity 核心逻辑 | `Assets/Scripts/Contracts/`、`Network/`、`Scoring/`、`Gameplay/`；`Assets/Tests/`；`Assets/Scenes/Development/B_CoreDemo.unity`；`Tools/` | `Contracts/` 的协议变更需 A 确认；正式场景集成需通知 C |
| C：Unity UI 与特效 | `Assets/Scripts/UI/`、`VFX/`；`Assets/Prefabs/`、`Art/`、`Audio/`；`Assets/Scenes/Development/C_UIDemo.unity`；曲库封面 | 需要修改核心数据结构或游戏状态时，由 B review |

## 3. 共享目录与配置

| 路径 | 维护方式 |
| --- | --- |
| `Contracts/` | B 维护，A 必须参与协议变更 review，C 保持知情 |
| `Assets/Scenes/Main/` | B 负责集成；其他成员通过独立场景和 Prefab 提供内容 |
| `Packages/`、`ProjectSettings/` | B 统一协调；新增包或修改关键设置时在 PR 中明确说明 |
| `Assets/StreamingAssets/Songs/` | A 提供谱面、视频和音频，C 提供封面，B 负责运行时读取 |
| `Docs/` | 三人可补充各自文档，修改他人文档需先沟通 |
| `Authorities.md` | 三人共同维护，权限变化需全员确认 |

## 4. GitHub 权限与分支

- 仓库所有者保留 `Admin` 权限。
- A、B、C 使用 `Write` 权限，通过各自功能分支开发。
- `main` 只合并可打开、可运行的版本，建议启用 Pull Request 和至少一人 review。
- 禁止向 `main` 强制推送，禁止在未确认时改写公共提交历史。
- 功能分支命名为 `vision/功能名`、`core/功能名`、`ui/功能名`。

## 5. Unity 协作约束

- 资源对应的 `.meta` 文件必须与资源一起提交和移动。
- 多人不同时编辑同一个 `.unity` 场景。
- C 的正式 UI 和特效优先封装为 Prefab，由 B 集成到正式场景。
- `Library/`、`Temp/`、`Logs/`、`UserSettings/` 等本地生成目录不得提交。
- 打包产物不提交源码仓库，正式发布使用 GitHub Releases。
