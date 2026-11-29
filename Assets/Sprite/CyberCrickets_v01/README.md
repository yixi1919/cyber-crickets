# 赛博斗蛐蛐 v01 美术素材

根据 Assets 根目录策划案 v0.1 与数值平衡表制作。共23张透明 PNG，在 Unity 中导入为56个可独立引用的 Sprite：20种单位、16个UI组件、16个功能/状态图标、4个阵营底环。

## 项目框架与接入位置

项目使用 Unity 2022.3.51f1c1、URP 14、2D Sprite、uGUI、TMP、Input System 与 DOTween。`GameBootstrap` 是持久服务根，统一管理 UI、输入、暂停、对象池、音频、场景、资源、存档、语言和事件。`MainMenu` 与 `GamePlay` 通过 `SceneService` 切换；`Canvas_Persistent` 承载设置、控制与暂停相关面板。`UiPanel` / `UIService` 按 Persistent、MainMenu、Gameplay 管理生命周期与互斥。

后续开发已接入 UnitDefinition、六通道 BattleSim、BattleSession 和 BattleArenaController。`Assets/Scenes/BattleArena.unity` 使用本批卡牌、按钮、面板、六种单位与阵营底环，提供准备、交战和结算闭环；原 MainMenu 的开始入口已指向该场景。完整使用说明见 `Assets/Script/Runtime/Battle/README.md`。其余十四种特殊技能留待后续实现。

后续准备、战斗结果等面板使用 `UiPanel(Gameplay)`；单位视图可通过 `GameBootstrap.Instance.Pools` 管理。单位定义与 UI prefab 用 Inspector 引用本目录 Sprite。当前 `AssetService` 仅支持 Resources；本目录不在 Resources 下，不能直接用该服务按路径加载，需要定义资产的序列化引用，或后续扩展资源供应器。通用关卡/存档模块是框架能力，不意味着策划要新增关卡经济或养成。

## 单位

`Units` 内每张图片对应表中相同 U01–U20 ID，均为朝右静态姿态，主体中性灰，角色由武器器官与外轮廓区分。敌方可用 SpriteRenderer.flipX 镜像。地面图片枢轴对齐可见脚底，飞行图片枢轴居中；原始画布约1254×1254，Unity 导入上限256，保留原图用于后续调整。导入后的画布宽为1世界单位，实际显示大小由视图缩放控制。

| ID | 名称 | 主要识别器官 |
| --- | --- | --- |
| U01 | 刀爪虫 | 细腰与弯刀爪 |
| U02 | 重壳卫 | 方甲与宽肩 |
| U03 | 针枪怪 | 大圆眼与单针管 |
| U04 | 破甲钻 | 螺旋钻头 |
| U05 | 猎轻镰 | 窄三角头与双长镰 |
| U06 | 爆囊虫 | 大圆囊与放射裂纹 |
| U07 | 喷焰兽 | 喇叭口与短火舌 |
| U08 | 迫击眼 | 大眼与上扬管口 |
| U09 | 狙击蛛 | 细长枪与十字眼 |
| U10 | 电链鳗 | 闪电触须 |
| U11 | 霜胶怪 | 滴胶口与雪花腹纹 |
| U12 | 医胶虫 | 大加号软囊 |
| U13 | 振奋鼓 | 双鼓盘与音波 |
| U14 | 蚀甲蛾 | 翼片与裂甲纹 |
| U15 | 飞刃蚊 | 双刃与小翼 |
| U16 | 轰炸鸦 | 粗翼与腹下弹体 |
| U17 | 防空蝎 | 上扬双叉尾 |
| U18 | 贯穿矛 | 长矛与三个点 |
| U19 | 反伤龟 | 宽甲壳与外刺 |
| U20 | 处决钩 | 问号钩与缺口牙 |

优先首发六种：U01、U02、U03、U04、U06、U08。显示建议32–48像素，卡牌可使用同一张Sprite的大图。生成稿包含少量渐变与高光，未完全达到策划“最多3种纯填色”的严格色板标准；这批适合作为原型素材，严格色板与32像素辨识仍需后续美术验收。没有制作逐帧动画；呼吸、移动摆动、攻击闪动和死亡缩放按策划由视图动画实现。

## UI与阵营切片

在 Unity Project 窗口展开图集即可拖出独立命名的Sprite。卡牌、面板、按钮已设置九宫格 Border，使用 uGUI `Image.Type = Sliced`；字、数量、战力与状态说明用 TMP 覆盖，不写死在图片里。

| 图集 | 切片 | 用途 |
| --- | --- | --- |
| UI/UI_Components.png | Card_Normal / Selected / Hover / Disabled | 兵种卡四态 |
| 同上 | Button_Primary / Secondary / Pressed / Disabled | 开战、重试、下一敌阵及通用按钮底图 |
| 同上 | Panel_Preparing / Preview / Result / Dialog | 准备、敌阵预览、结果与弹窗底图 |
| 同上 | Health_Track / Health_Fill、Toggle_Off / On | 血条与开关 |
| UI/UI_Icons.png | Target_Ground / Air / Both / None | 攻击资格；与单位自身运动层区分 |
| 同上 | Armor_Light / Heavy | 轻重甲标签 |
| 同上 | Status_Slow / ArmorBreak / Heal / Rally | 雪花、裂甲、加号、音波 |
| 同上 | Combat_Critical / AOE | 暴击与范围伤害 |
| 同上 | Action_Add / Remove / Undo / Clear | 增减单位、撤销与清空 |
| Markers/Team_Markers.png | Ring_Ally_Solid / Ring_Enemy_Notched | 青蓝实线己方与橙红缺口敌方 |
| 同上 | Shadow_Ally_Air / Shadow_Enemy_Air | 飞行层虚线投影 |

底环是独立 Sprite，不染色单位主体。飞行视觉偏移0.35仅施加于单位画面子节点，虚线投影留在逻辑坐标处；不得改变寻敌距离或碰撞层。逻辑半径以平衡表0.18–0.32为准，不使用 PNG 画布或自动物理形状推导。导入禁用了自动物理形状，无压缩、无mipmap、Bilinear、Clamp。

血条 Fill 可用 `Image.Type = Filled`、Horizontal，也可缩放画面子节点；仅在选中或受伤时显示。BattleArena 已实现三列滚动的二十张兵种卡，参考分辨率1600×900，可等比适配1920×1080；图片不包含经济价格、人口或预算。当前旧 MainMenu 的 CanvasScaler 为800×600。

## 清单与验证

`Preview.html` 显示全体单位及32/48像素缩略图、三张图集。`AssetCatalog.json` 记录项目内路径、源图尺寸、GUID、切片矩形、九宫格边界与单位枢轴。`SourceManifest.json` 保存生成来源；运行时不依赖其外部路径。`Tools/configure_assets.py` 可从项目根目录运行，重建本批素材的meta与预览，保留GUID；只对本目录资产生效，修改素材后须同步切片区域再运行。

已检查23张 PNG 均为 RGBA，具有实际透明Alpha。Unity重新导入后实际识别56个Sprite；卡牌、按钮、面板存在九宫格边界。后续开发已完成55项逻辑测试、二十兵种闭环与340场平衡试验，记录见 Battle/README 和根目录 Reports/Phase5-7。状态图标、飞行投影、独立阵营环已接入。策划中的5名观察者辨识验收仍需真人观察者完成。

