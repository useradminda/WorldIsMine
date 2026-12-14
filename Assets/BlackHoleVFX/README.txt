黑洞粒子特效  |  Unity 2022.3.22f1 · 内置渲染管线

BlackHole.prefab 自动播放一次，全长 8 秒。约第 6.4 秒开始聚拢，约第 7.4 秒汇成一道横向白光，随后淡出。粒子播放结束后物体保留，可再次播放。
BlackHole_Loop.prefab 保留原版无限循环效果，不带收尾。
选中根物体，在场景视图的粒子面板中即可预览。重播时请让根粒子与所有子粒子同步从头开始。
根物体保持 Default 层。默认按 MainGame 相机视角制作，黑色核心直径约 12 个世界单位，外围粒子直径约 48 个单位。
如需整体缩小，将根物体 Scale 三轴设为相同数值。特效保留深度测试，如果地形挡住下半部分，请抬高根物体。

根粒子负责黑色核心、光环与流动的吸积盘。保留 Renderer 中的 UV 和 AgePercent 顶点流，后者控制吸积盘流动相位。
01 Orbiting Dust 控制螺旋星尘，02 Infall Streaks 控制向内卷入的光丝，03 Star Glints 控制星芒。
三个子系统可分别修改 Emission 下的 Rate over Time 来控制密度，或关闭单层以减少粒子数量。
单次版根粒子的 Size over Lifetime 控制黑洞收缩。04 Final Infall 控制最后汇入中心的光丝，05 Core Flash 控制中心闪光，06 White Light 控制横向光线。
在 Materials/WhiteFlash.mat 中调整 Brightness 可改变白光亮度。06 White Light 的 Start Size X 控制光线长度，Y 控制粗细。
在 Materials/EventHorizon.mat 中调整 Outer Plasma、Inner Plasma 和 Hot Rim 可改变配色。Emission 控制亮度，Shadow 控制外围压暗强度。

特效不需要脚本、灯光、HDR 或后处理。仅提供视觉表现，不会改变场景中的物体或施加引力。
