# 引力节拍 · Gravity Beat

这是一个使用 Unity 和 C# 制作的四轨节奏游戏。玩家跟随音乐击打音符，同时应对重力带来的判定线变化。

## 在线试玩

[引力节拍 · Gravity Beat](https://liboyan5427.itch.io/gravity-beat)

## 核心体验

- **3D 重力模式**：普通、重、轻、稳定四种重量音符。重音符推动判定线下沉，轻音符推动其上浮，稳定音符帮助回正；判定线通过弹簧与阻尼产生反馈。
- **配平机制**：在有效窗口内以 Perfect / Good 命中相反重量音符，可触发配平，收敛偏移与速度，并获得额外分数、稳定度与能量。稳定音符也参与相关配平处理。
- **主动校准**：消耗能量使用 Space 校准判定线，并短暂锁定重力变化。
- **稳定度系统**：Bad、Miss 及过大的判定线偏移会扣除稳定度；稳定度耗尽时失败。
- **垂直 2D 模式**：固定判定线的四轨演奏，沿用同一套歌曲和谱面。
- **玩家工坊**：导入本地歌曲，试听并编辑谱面，也可以按叠谱、乱谱或切谱生成草稿，调整后保存。
- **自动定级**：根据谱面音符密度、双押和同轨连打计算等级。
- **选曲与难度**：SongConfig 组织歌曲、封面、试听片段以及 Easy / Normal / Hard 谱面；缺失谱面的难度会在界面提示。
- **完整演奏流程**：开场倒计时、重力教程、暂停与恢复倒计时、重试、结算、返回选曲。
- **设置与记录**：调整音量、音符流速、判定偏移、分辨率和帧率。最佳分数与连击保存在本地。

## 操作

| 按键 | 功能 |
|---|---|
| S / D / J / K | 从左到右四条轨道 |
| Space | 3D 模式主动校准，需足够能量 |
| Esc | 暂停 / 恢复 |
| 鼠标 | 菜单、选曲、难度与设置 |

## 环境与运行

- Unity Editor：**2021.3.45f2c1**，以 `ProjectSettings/ProjectVersion.txt` 为准。
- 主要 UI 依赖：TextMesh Pro **3.0.6**、UGUI **1.0.0**；完整依赖见 `Packages/manifest.json` 与锁文件。

1. 克隆仓库，通过 Unity Hub 的 Add / 添加选择仓库根目录。
2. 使用对应 Unity 版本打开，等待包解析与资源导入。
3. 打开 `Assets/Scenes/MainMenuScene.unity`，点击 Play。
4. 进入选曲，选择歌曲和难度，再进入 3D 或 2D 模式。

Build Settings 已包含主菜单、选曲、3D 演奏、2D 演奏、设置和玩家工坊场景。

## 谱面与扩展

`SongConfig` 是 ScriptableObject，可通过 **Create → Gravity Beat → Song Config** 创建，配置 AudioClip、封面、试听起点/时长以及三个难度的 JSON TextAsset。

谱面由 `ChartJsonData` / `NoteData` 描述，包含歌曲元信息、BPM、offset、提前生成时间与音符列表。音符使用秒级 `time`、0–3 的 `lane`、Tap 类型和 `weightType`；重量值支持 `Normal`、`Heavy`、`Light`、`Stabilize`。新增歌曲还需接入选曲场景实际使用的歌曲列表。

判定依据音乐时间与输入偏移计算。脚本默认时间窗为 Perfect 50 ms、Good 100 ms、Bad 150 ms；3D 中序列化参数可由场景或 Inspector 覆盖。延迟校准范围为 -200 至 +200 ms。

## 代码结构

| 路径 / 模块 | 职责 |
|---|---|
| `Assets/Scripts/GameManager.cs` | 3D 状态、音乐计时、暂停与结算流程 |
| `ChartData.cs`、`SongConfig.cs`、`SelectedSongData.cs` | 谱面解析、歌曲配置与跨场景选曲状态 |
| `NoteSpawner.cs`、`Note.cs`、`RhythmInput.cs` | 音符生成、移动与输入 |
| `JudgeSystem.cs`、`ScoreManager.cs` | 时间判定、计分、配平奖励与本地最佳记录 |
| `JudgeLineController.cs`、`StabilitySystem.cs` | 重力偏移、校准能量、配平与失败条件 |
| `Rhythm2DGameManager.cs`、`Stage2DVisuals.cs` | 2D 演奏流程与轨道显示 |
| `Stage3DVisuals.cs`、`StageHud.cs` | 3D 轨道、判定反馈与演奏 HUD |
| `ChartDifficulty.cs` | 谱面自动定级 |
| `WorkshopEditor.cs`、`WorkshopChartGenerator.cs` | 玩家制谱、音频分析与自动生成 |
| `SettingsSceneController.cs` | 分辨率、帧率和演奏偏好设置 |
| `GravityHUD.cs`、`GravityTutorialUI.cs`、`HitEffectSystem.cs` | 重力提示、教程与反馈 |
| `Assets/Audio`、`Assets/Charts`、`Assets/SongConfigs` | 音乐、谱面与歌曲配置 |
| `Assets/Scenes`、`Assets/Prefabs` | 场景与预制体 |

## 当前范围

这是持续开发中的单人游戏原型，功能和谱面仍会继续调整。

仓库保留 Unity `.meta`、Assets、Packages 和 ProjectSettings，排除 Library、Temp、Logs、UserSettings、构建产物和旧 ZIP。首次打开会重新生成缓存。第三方音乐、字体与素材按各自权利和许可使用；仓库未为这些资源授予额外的再分发许可。
