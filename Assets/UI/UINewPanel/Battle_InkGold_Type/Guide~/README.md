# 战斗界面 · 毛笔字资源

[浏览 173 张独立字图](Gallery.html)　｜　[文案和配置 ID 对照表](Index.csv)　｜　[Unity 实际排版预览](Unity_TMP.png)

对应 UI_Battle_Panel、UI_StarGame_Panel、UI_BattleMovie_Panel、UI_BattleResult_Panel 的文字，以及 SoliderCfg、SkillCfg、GlobalEvent、GiftCfg、RankShow 表中的相关显示字段。资源独立交付，保持现有 Prefab 和脚本引用。900 × 1600 为界面设计基准，字图以保留透明边距的原始宽高比输出。

## 动态文字

1. 在 TextMeshProUGUI 的 Font Asset 选择 **Battle Brush SDF**。它的默认字色为米白。Text 的 Color 保持白色，避免和材质颜色相乘后偏色。
2. 金色播报选择材质预设 **Battle Brush SDF - Gold**。若要复现预览图，开启 Color Gradient，选择 **Amber Fade**，Character Spacing 设为 -4。示例图里大字字号 138，欢迎语 94，混排 56，实际按容器缩放。
3. 昵称用 **Battle Brush SDF - Ivory**，关闭渐变，Character Spacing 从 0 开始。昵称建议设置单行、省略过长部分并关闭 Rich Text。昵称与动作短语分开布局时，给动作短语预留固定宽度。排行榜原模板“欢迎榜%s大佬入场”仍可整句使用动态金色文字。
4. 主字体及回退字体均为 Dynamic，启用 Multi Atlas。预置 398 个主字体字符及 4 个回退字符，清单见 [Preloaded.txt](Preloaded.txt)。主字体 2048 × 2048，回退 1024 × 1024，采样字号 76，Padding 9。保留两个 TTF 及相应的 .meta。主字体缺少的“惇、郃、·、↑”会走回退。回退字的笔形略有区别。没有为彩色 Emoji 建图集，字体外字符仍会缺字。直播间昵称多时关注图集增页和内存。两份原始 TTF 共约 30.3 MiB，发布包体请以实际构建为准。
5. 两个材质使用项目自带的 TextMeshPro/Distance Field 着色器。保留 TMP Settings 中的 Match Material Presets，让回退字跟随金色。金色字面使用 GoldLeaf.png。若用自建 Canvas，请确认提供 TexCoord1 的额外顶点通道。

## 固定文字

- Sprites 中每张 PNG 是单独的透明 Sprite，使用 Image 的 Source Image，勾选 Preserve Aspect。文件夹和编号与对照表对应，复用的 ID 以竖线分隔。按钮和短语等非配置项使用组内编号。不同组保留独立文件，方便单独替换。173 是文件数，含跨场景复用文字、参考稿及备选文案。
- Heroes 按纯名字制作，1001 与 2001 共用 1001 的吕布，带括号职业的原文另存于 FullName。曹操用 Heroes/2002，张郃用 Heroes/2010。召将现有脚本拼接“征召”和武将名，若使用字图，建议白字上行放昵称和动作，金字下行只放武将名。
- 电影用 MovieTroop、MovieSkill、MovieEvent。英雄和士兵的技能名用 Skill 组，事件名用 Event 组。阵营用 Flags，结算用 Result。短语、按钮、数量等按 Hud、Buttons、Accents 分开。预览样例包含“威震逍遥津”等参考稿文案。
- Rank 提供 11 个可选方案，对应榜一至榜十以及第 11–100 名。上方用动态玩家名，下方使用固定金字。保留原文案时，用 TMP 动态替换玩家名。原配置表及触发逻辑未改。
- 目录在 Assets/UI 下，不在 Resources 内。已有 TMP 文本挂字体即可。要让某个 TMP 文本自动改用 PNG，需要开发者另接 Image 引用及切换逻辑。按需引用，不要一次性加载全部字图。
- Unity 2022.3.22f1、TMP 3.0.6 独立工程重启后核对字体、回退、动态补字、网格与材质。173 张 PNG 已逐个验证透明通道和边缘，在 Unity 中均按 Single Sprite 导入。预览图由该独立工程直接渲染，尚未在正式战斗场景或目标设备上测试。

## 字体来源

主字体 [Ma Shan Zheng](https://github.com/google/fonts/tree/main/ofl/mashanzheng) 和回退字体 [霞鹜文楷 Medium](https://github.com/lxgw/LxgwWenKai) 的原始字体文件均未改动。两份许可见 [主字体 OFL](../InkGoldTMP/OFL.txt) 及 [回退字体 OFL](../InkGoldTMP/Fallback/OFL.txt)。发布包含字体的游戏时，请将两份署名和许可随游戏分发，例如放进第三方许可页。项目 Assets 下的文本不会自动保证出现在最终发行包中。
