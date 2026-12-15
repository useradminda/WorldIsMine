# 战斗毛笔字扩展版

## 新建一行字

在 Unity 的 Project 面板里搜索 Brush_Gold 或 Brush_Ivory。将其中一个 Prefab 拖到 Hierarchy 中的 Canvas 下，在 Inspector 的 TextMeshPro - Text (UI) 组件中直接修改 Text Input。金色示例可用于入场播报，白色示例可用于玩家昵称。两个示例都可独立使用。

## 将现有文本换成毛笔字

1. 选择已有的 TextMeshProUGUI，保留原有的文字和脚本引用。
2. 将 Battle Brush Plus SDF.asset 拖到 Font Asset。另两套字体已在回退列表中，无需手动选择。
3. 在 Material Preset 选 Battle Brush Plus SDF - Gold 或 Ivory。组件颜色保持纯白。金色示例另开了 Color Gradient，使用原版 InkGoldTMP 目录的 Amber Fade，Character Spacing 为 -4。
4. 运行时使用已有的 .text 赋值逻辑。若脚本控制了文本，运行时会覆盖 Inspector 里填写的测试文字。

## 字库说明

字符指可以输入的单个字、字母或符号。TMP 自动根据输入排版。无需拆字，也无需访问 Sprites 中的固定标题图片。字号由组件上的 Font Size 调整。

预置 10,546 个不同字符，包含 9,731 个汉字。主字体 Ma Shan Zheng 预置 7,015 个字符，霞鹜文楷补充 3,151 个字符，Noto Sans Symbols 2 补充 380 个符号。回退字和主字体的笔形有区别。预置以外的字符会尝试动态加入，需要源字体提供字形。不承诺覆盖所有表情、组合符号及生僻字。

扩展版三张初始 Alpha8 图集为 4096 × 4096、4096 × 2048、1024 × 1024，合计约 25 MiB 像素数据，实际内存还受 CPU 副本、字体文件和动态增页影响。原版预置较少、采样精度较高，超大标题可与原版比较。原版固定标题图与字体均保留。

保留上级 InkGoldTMP 文件夹内的两套字体源文件、GoldLeaf.png、Amber Fade.asset 和对应 .meta。新增符号字体来自 [Noto Sans Symbols 2](https://github.com/google/fonts/tree/main/ofl/notosanssymbols2)。发布包含字体的游戏需保留相应的署名与许可，参见 Symbols/OFL.txt、InkGoldTMP/OFL.txt 与 InkGoldTMP/Fallback/OFL.txt。
