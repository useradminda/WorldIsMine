赤焰武将 · CrimsonGeneral
适用 Unity 2022.3.22f1 内置渲染管线

将 CrimsonGeneral.prefab 拖到场景，运行后自动播放 wait。模型脚底位于原点，正面朝局部 +Z，根节点默认等比缩放。含冠翎高约 4.76 个 Unity 单位。请按实际镜头调整根节点的整体缩放。

模型与贴图
Model/CrimsonGeneral.fbx 含 1500 个三角面、21 根蒙皮骨骼。使用一个 SkinnedMeshRenderer、一个材质槽。法线在 Unity 导入时计算。
Model/General_Atlas.png 是根据 1001_stand_ink.png 补绘的正面、侧面和背面设计图，同时用于模型的分区投影 UV。请保留图像宽高比及内容位置。材质使用 Materials/InkArmor.shader 双面绘制服饰。
本版本是徒步、空手角色。披风、冠翎和前裳通过骨骼摆动，适合战场距离观看。近看接缝或大幅动作时可能有拉伸、穿插。

动作
预制体根节点使用 Legacy Animation。各动作以独立 .anim 文件存放在 Animations 内，FBX 为绑定姿势。使用 Animation.Play 或 CrossFade 播放。
wait     待机    2.40 秒，循环
run      跑步    0.72 秒，原地循环
attack   普攻    0.84 秒
skill    施法    1.44 秒
show     展示    2.40 秒
die      倒地    1.24 秒，停在末帧
使用项目已有的动作名称，采用独立骨架和新制的基础动作，不含位移逻辑、伤害事件、装备、坐骑或技能特效。尚未烘焙 GPU 动画贴图，也未注册到战斗配置。
