# 武将信息 · 900 × 1600

[查看效果图](../BattleInformationPanel_900x1600.png)

这是武将信息弹层的打开状态。战场位于最底层，隐藏原来的比分、技能横幅及加入指令。最上层只保留玩家资料、武将展示、属性和操作。VIP 详情另开，初始收起。

## 对应现有字段

| 父级与位置 | 字段或操作 | 设计说明 |
|---|---|---|
| BattleInformationPanel | Instance、Show、Close、closeButton | 右上角六边形关闭按钮。建议点击范围至少 72 × 72。 |
| PlayerInfoPanel 左上 | playerAvatar、avatarFrame、playerNameText | 头像与金框拆开，昵称单行显示，长昵称省略，避免挤占标题。 |
| PlayerInfoPanel 头像右侧 | vipLevelText、VipTipButton、vipTipPanel | VIP 字样常驻，等级独立刷新。问号为 VIP 详情入口，建议点击区延伸到整个徽章。 |
| HeroInfoPanel 中部 | HeroImgParent | 挂接动态立绘，图中以项目 HeroArt_V3/Half/1001.png 示意。红翎、披风可保留运动余量，让人物始终处于顶栏及属性板下层。 |
| HeroInfoPanel 右侧 | starText | 一枚星标加可变数字及固定“星”字。未指定上限时不绘制空星槽。三字武将名如“夏侯惇”共用竖幅，名字区可缩放。 |
| HeroInfoPanel 属性板 | hpText、attackText、attackRangeText、moveSpeedText、attackDistanceText | 血量独占一行。第二行攻击力和攻击范围，第三行移动速度和攻击距离。数值与标签分离，攻击范围取普通技能 searchRange，攻击距离取 atkRange。 |
| HeroInfoPanel 属性板底部 | fragmentText | 金色碎片图标后跟“英雄碎片”和持有量。暂不增加兑换比例和消耗量。 |
| HeroInfoPanel 底部 | upgradeButton、starUpButton | 左蓝右红，分别调用 Upgrade 和 StarUp，完成后刷新属性。 |

## 示例值与接入边界

- 选用 1001 吕布。按 SoliderCfg 和普通技能 10001，基础生命上限 500、无增益攻击力 10、移动速度 15、攻击范围 60、攻击距离 2.5。玩家名、头像、VIP 6、当前血量 420 和 3 星用于示意。现有逻辑默认 VIP 和星级为 0，英雄碎片暂显示 0。
- 当前脚本已定义面板、按钮和刷新函数。HeroImgParent 目前只负责显示容器，实际立绘挂载、竖排武将名与血量进度条需要在搭建界面时另接。参考图为静态设计稿，未增加自定义星级上限、消耗或数据来源。
- 动态名字可沿用 Battle Brush Plus SDF，白字用于玩家名称，金色用于武将大字。属性数字优先可读性。示意位置按 900 × 1600 设计，最终留出设备安全区。

## 画布参考位置

以左上角为 (0, 0)，单位为参考像素。下列为目测后取整的布局建议，动态立绘可在展示区内做遮罩。

| 区域 | 左上角 | 宽 × 高 |
|---|---|---|
| 顶栏 | 0, 0 | 900 × 120 |
| 玩家资料 | 20, 8 | 294 × 104 |
| 关闭按钮 | 798, 22 | 82 × 72 |
| 立绘与背景 | 0, 120 | 900 × 940 |
| 武将名与星级 | 694, 332 | 196 × 466 |
| 属性板 | 24, 1056 | 852 × 322 |
| 升级 | 58, 1422 | 370 × 104 |
| 升星 | 474, 1422 | 370 × 104 |
