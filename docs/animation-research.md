# Lulu 2.5 · 动作、表情和服装

## 从其他项目学到什么

| 参考 | 采用方式 |
| --- | --- |
| [VPet GraphCore](https://github.com/LorisYounger/VPet/blob/main/VPet-Simulator.Core/Graph/GraphCore.cs) 和 [PNGAnimation](https://github.com/LorisYounger/VPet/blob/main/VPet-Simulator.Core/Graph/PNGAnimation.cs) | 将序列选择、单帧绘制和动作结束分开。新动作有进入、表现和退出，不用一帧夸张摆姿替代整段。 |
| [Godot AnimationTree](https://docs.godotengine.org/en/stable/tutorials/animation/animation_tree.html) | 退出动作与切换表情不是同一事件。动作按时间连续，表情可以从屏幕上正在显示的权重切入，下一个表情不会让身体重置。 |
| [Rive 状态机分层](https://rive.app/docs/editor/state-machine/state-machine#layers) 和 [Live2D 标准参数](https://docs.live2d.com/en/cubism-editor-manual/standard-parameter-list/) | 控制脸部时分开眼开合、嘴形和脸颊，不拿一块整体遮罩盖住脸。两套序列帧仅对校准过的原画位置做局部反馈；骨架服饰用脸部参数，闭眼取同角色已有闭眼线条。 |

只参考状态组织、层和时间曲线。公开源码快照不含第三方运行时、角色原画、截图或动作帧。

## 画面复核重点

- 不以“编译通过”或“每帧骨长没变”代替观感。观看伸懒腰从起手、抬起到落回的过程，分开看肩、肘、腕有没有明显轮廓断开。鞠躬看脚底和膝盖，不用侧身倒向一边冒充前屈。
- 闭眼放大看眼线、肤色和嘴形。困倦不是盖一片灰色；开心、困倦和羞涩应从眼口/脸颊区分，而不只靠头边符号。
- 在同一 Windows 原生叠层窗里，按同样时间截取三个穿搭的动作和表情。自动检查脚踝/膝距、关节步进、采样没有空画面、表情中断及恢复；另人工查看实绘图。自动阈值只发现回归，不是美术验收。
- 私下交付的 ZIP 解压后重跑，不覆盖旧版。它嵌入的旧角色素材没有在本仓库公开；本仓库的构建与原包验收是两件事。
