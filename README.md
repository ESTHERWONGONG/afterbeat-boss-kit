# AFTERBEAT Boss Kit

把 AFTERBEAT 课堂首领战挂到另一个 Unity 或团结工程的 Boss 上。包含节拍连招、主动格挡、受击换位、锁向冲锋、空中三圈飞刃、半血转场，以及砸地的红圈、地裂碎石、声音与镜头反馈。

[下载完整移植 ZIP（含实机参考视频）](https://github.com/ESTHERWONGONG/afterbeat-boss-kit/releases/download/v1.0.0/Afterbeat-BossKit-v1.0.0.zip) · [按引擎下载](https://github.com/ESTHERWONGONG/afterbeat-boss-kit/releases/tag/v1.0.0)

## 在新 Boss 上试一次砸地

1. 在使用 URP 的项目里导入对应版本的 `.unitypackage`。提供 Unity 6 和团结 1.10.1 两个版本。
2. 在 Hierarchy 选中 Boss 根节点，执行 **Tools → AFTERBEAT → Bind selected Boss**。确认玩家、战斗相机、地面层和墙层。自带的砸地动作可用于有效的 Humanoid Avatar。
3. 勾选 **Open With Slam**，把玩家放在 Boss 正前方约 1.5 米，按 Play。观察红圈、落地冲击与镜头回正。
4. 将 **On Player Damaged (int)** 连到玩家的扣血方法。需要接入已有的格挡、闪避和反击系统时，参考下方的玩家接线示例。

[快速绑定](docs/快速绑定.txt) · [战斗与镜头接口](docs/战斗与镜头接口.txt) · [玩家接线示例](docs/玩家接线示例.cs.txt)

## 代码入口

| 内容 | 文件 |
| --- | --- |
| 绑定、受击、格挡与反击 | [AfterbeatBoss.cs](Assets/AfterbeatBossKit/Runtime/AfterbeatBoss.cs) |
| 连段和大招选择 | [AfterbeatBoss.Choreography.cs](Assets/AfterbeatBossKit/Runtime/AfterbeatBoss.Choreography.cs) |
| 冲锋、空中位移、飞刃和砸地 | [AfterbeatBoss.Techniques.cs](Assets/AfterbeatBossKit/Runtime/AfterbeatBoss.Techniques.cs) |
| 砸地接触时刻、冲击与震屏 | [BossSlamTimeline.cs](Assets/AfterbeatBossKit/Runtime/BossSlamTimeline.cs) · [BossGroundImpactPresentation.cs](Assets/AfterbeatBossKit/Runtime/BossGroundImpactPresentation.cs) |
| 蓄力、空中落点和转场取景 | [AfterbeatBossCamera.cs](Assets/AfterbeatBossKit/Runtime/AfterbeatBossCamera.cs) |
| 课堂工程原始实现 | [Reference](Reference) |

仓库中的 Assets 来自 Unity 6 发行包。团结 1.10.1 的动画和素材导入设置由团结编辑器单独导出。两个发行包均已在各自的空工程验证导入和绑定，并用另一副人形骨架验证了砸地动作。
