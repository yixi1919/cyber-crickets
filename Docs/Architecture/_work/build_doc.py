from docx import Document
from docx.shared import Pt, Cm, RGBColor
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from pathlib import Path
import csv

OUT=Path(__file__).resolve().parents[1]
d=Document(); sec=d.sections[0]
sec.page_height=Cm(29.7); sec.page_width=Cm(21)
sec.top_margin=Cm(1.9); sec.bottom_margin=Cm(1.8); sec.left_margin=Cm(2); sec.right_margin=Cm(2)
for name in ['Normal','Title','Subtitle','Heading 1','Heading 2','Heading 3']:
 s=d.styles[name]; s.font.name='Microsoft YaHei'; s.font.color.rgb=RGBColor(0,0,0)
 s.element.rPr.rFonts.set(qn('w:eastAsia'),'微软雅黑')
s=d.styles['Normal']; s.font.size=Pt(10); s.paragraph_format.line_spacing=1.12; s.paragraph_format.space_after=Pt(6)
for name,size in [('Title',26),('Heading 1',18),('Heading 2',12.5)]:
 s=d.styles[name]; s.font.size=Pt(size); s.paragraph_format.space_before=Pt(10); s.paragraph_format.space_after=Pt(9)
footer=sec.footer.paragraphs[0]; footer.alignment=2
r=footer.add_run(); field=OxmlElement('w:fldSimple'); field.set(qn('w:instr'),'PAGE'); r._r.addnext(field)
def p(t): d.add_paragraph(t)
def h(t): d.add_heading(t,2)
def page(t): d.add_heading(t,1).paragraph_format.page_break_before=True
def table(head,rows,widths=None):
 t=d.add_table(rows=1, cols=len(head)); t.autofit=False
 for i,v in enumerate(head): t.rows[0].cells[i].text=v
 for vals in rows:
  for c,v in zip(t.add_row().cells, vals): c.text=str(v)
 for ri,row in enumerate(t.rows):
  trpr=row._tr.get_or_add_trPr()
  if ri==0: trpr.append(OxmlElement('w:tblHeader'))
  trpr.append(OxmlElement('w:cantSplit'))
  for ci,c in enumerate(row.cells):
   if widths: c.width=Cm(widths[ci])
   pr=c._tc.get_or_add_tcPr(); borders=OxmlElement('w:tcBorders')
   for edge in ['top','left','bottom','right']:
    x=OxmlElement('w:'+edge); x.set(qn('w:val'),'single'); x.set(qn('w:sz'),'4'); x.set(qn('w:color'),'D9D9D9'); borders.append(x)
   pr.append(borders); shade=OxmlElement('w:shd'); shade.set(qn('w:fill'),'E8EEF3' if ri==0 else ('F7F8FA' if ri%2==0 else 'FFFFFF')); pr.append(shade)
   margins=OxmlElement('w:tcMar')
   for edge in ['top','left','bottom','right']:
    x=OxmlElement('w:'+edge); x.set(qn('w:w'),'65'); x.set(qn('w:type'),'dxa'); margins.append(x)
   pr.append(margins)
   for para in c.paragraphs:
    para.paragraph_format.space_after=Pt(2); para.paragraph_format.line_spacing=1.08
    for r in para.runs: r.font.size=Pt(9); r.bold=ri==0
 d.add_paragraph().paragraph_format.space_after=Pt(0)
def code(t):
 for line in t.splitlines():
  para=d.add_paragraph(); para.paragraph_format.space_after=Pt(1)
  r=para.add_run(line); r.font.name='Consolas'; r.font.size=Pt(8.5)

d.add_paragraph('赛博斗蛐蛐',style='Title')
d.add_paragraph('程序架构与扩展维护手册',style='Subtitle')
p('面向项目接手者、玩法程序、数值策划和日常维护者')
p('代码阅读基准日期  2026年11月6日')
h('先建立四个核心概念')
p('整个项目可以按四个问题理解：GameBootstrap 负责游戏运行所需的全局服务；BattleSession 负责这一局处于什么阶段、双方选择了什么阵容；BattleSim 负责每一个逻辑时刻发生什么；BattleArenaController 负责玩家看到什么、点击什么，以及何时推进模拟。')
p('项目是 Unity 2022.3.51f1c1 的自动交战游戏原型。正式运行链路为 Bootstrap → MainMenu → GamePlay。战斗规则集中在纯 C# 模拟中，界面与特效通过快照和事件读取结果。数值从 Excel 经编辑器导入为 ScriptableObject，Player 无需读取工作簿。')
h('阅读路线')
table(['章节','阅读目标'],[
('1 至 3','认识目录、依赖、全局服务与三场景启动过程'),
('4 至 7','理解数值导入、对局状态、逐 tick 规则与界面表现'),
('8 至 10','掌握新增兵种、技能、界面、存档和关卡的方法'),
('11 至 13','建立验证、排障、发布与持续演进流程'),
('14','通过代码路径索引定位实现和历史验证材料')],[2.6,14.4])
h('使用这份手册')
p('先读运行闭环，再沿具体类名进入源码。正文将现有实现和建议改造分别标注；“建议”不表示代码已经完成。文中的工程路径均相对于项目根目录。历史报告用于追溯当时结果，不能替代当前版本的回归验收。')

page('1 项目目录与编译边界')
p('不要从根目录多个历史名称的 .sln 推断业务架构。Unity 的有效入口是 Assets、Packages 和 ProjectSettings；解决方案文件主要服务于 IDE，Library 和 Temp 属于可再生成内容。')
table(['位置','职责','维护原则'],[
('Assets/Script/Runtime','应用入口、公共服务、战斗和 UI','主要运行时代码入口'),
('Runtime/Battle/Data','参数、SO 定义、Catalog、CSV 读取','配置与运行状态分开'),
('Runtime/Battle/Simulation','会话、部署、纯 C# 模拟','规则变化首先定位这里'),
('Runtime/Battle/Presentation','Arena、Sandbox、视图、预览、性能入口','处理输入与显示'),
('Assets/Editor/Battle','Excel 导入、场景构建、验证工具','仅编辑器使用'),
('Assets/GameData/Battle','20 个兵种 SO、Catalog、生成 CSV 和导入记录','与 Excel 同批提交'),
('Assets/Tests/EditMode','数据、模拟、技能、导入和场景测试','回归验证入口'),
('Assets/Scenes','Bootstrap、MainMenu、GamePlay','构建顺序以设置为准'),
('Runtime/Levels 与 Deprecated','通用关卡能力与旧实现','不要误认为都属于主战斗闭环'),
('Reports 与 Captures','阶段报告、构建和截图记录','保留时间与版本上下文')],[4.4,6.3,6.3])
h('程序集边界与依赖')
p('Game.Runtime.asmdef 位于 Assets/Script，因此其边界不等于 Runtime 文件夹本身；没有下级 asmdef 隔离的 Script 子目录也受它管理。Game.Tests 为 Editor 测试程序集，引用 Game.Runtime 与 Excel 编辑器程序集。CyberCrickets.Excel.Editor 负责导入工具隔离。')
p('BattleSim 在源码上不依赖 UnityEngine，但仍编译进 Game.Runtime，并不是已经独立发行的模拟库。以后若需要服务器或外部批量实验，应先拆出明确的纯 C# 程序集边界，再处理 Unity 包装层。')
p('Packages/manifest.json 声明 Input System 1.11.2、URP 14.0.11、Test Framework 1.1.33 等依赖。安装了某个包不等于核心玩法正在使用它；战斗移动与碰撞由模拟器计算，不能按 NavMesh 或 Unity Physics 的行为理解。')

page('2 架构分层与数据流')
h('从配置到画面的单向关系')
code('Excel 工作簿\n  → ExcelBalanceReader 校验\n  → ExcelUnitImport 原位更新 SO 与 Catalog\n  → UnitDefinition.CreateRuntimeParameters 复制参数\n  → BattleSession 选择阵容和控制阶段\n  → FormationService 生成 UnitSpawn\n  → BattleSim.Step 计算逻辑\n  → UnitSnapshot 与 BattleEvent\n  → BattleArenaController 插值 显示 UI 播放效果')
p('玩家点击选兵按钮时，控制器调用 Session 的 Add、Remove 等方法；它并不直接往模拟器里放 GameObject。点击开战时，会话把有序 ID 列表转换为部署参数，再构造一个全新的 BattleSim。')
h('为什么要分开')
p('配置资产是可共享的设计数据。UnitParameters.Copy 深复制技能参数数组，会话和模拟器均复制数据，因此受伤、减速、死亡不会写回 SO。UnitSnapshot 是只读值快照，表现层通过 GetUnit 读取，不能直接修改实体生命值。')
p('BattleEvent 是模拟生成的 tick、事件种类、来源、目标、数量和坐标记录。它用于特效和日志；全局 GameEventBus 则用于应用模块之间的类型化消息。二者职责不同，不能用 UI 音效的回调反向决定战斗是否命中。')
h('现有依赖的实际形态')
p('公共服务通过 GameBootstrap.Instance 访问，属于集中服务入口。BattleSession 和 BattleSim 使用参数与普通 C# 对象，隔离程度更好；BattleArenaController 同时承担输入、界面构建、模拟调度、资源创建和表现，是当前最集中的维护热点。')
p('新增功能应先判断归属：决定输赢或单位状态的规则放模拟层；决定是否能开战和如何重试的规则放会话层；血条、镜头、卡牌和音效放表现层；跨场景设置、存档和加载放服务层。避免把一个功能的规则散落在按钮回调和动画结束事件中。')

page('3 启动与全局服务生命周期')
h('从点击 Play 到进入准备页')
p('① Unity 首场景加载前执行 GameBootstrap.Create。它创建 [GameBootstrap]，Awake 设置唯一 Instance 并调用 DontDestroyOnLoad；同时在子节点创建全局 EventSystem。无需在每个场景手工放一个 Bootstrap。')
p('② Awake 按顺序创建 Settings、Saves、Pools、Pause、Events、Scenes、Assets、Levels、Log、Audio、UI、Input、Localization。AddComponent 会触发组件初始化，依赖服务的创建顺序具有实际意义；例如 Localization 使用已创建的 Settings 与 Assets。')
p('③ BootstrapEntry.Start 等待一帧，再通过 SceneService 加载 MainMenu；命令行带 -benchmark 或 -sandbox 时进入 GamePlay。MainMenuController 的开局按钮关闭 UI 并切换到游戏场景。')
p('④ GamePlay 的 BattleModeSelector 在 Awake 中选择 Arena 或调试 Sandbox。Arena.Start 读取 Catalog、建立参数副本、创建会话和运行时 UI，并通常立即调用 Begin 进入 Preparing。')
table(['服务','职责与调用约束'],[
('Settings 与 Saves','全局设置 JSON 与三个槽位 JSON；不等同于完整战斗存档'),
('Scenes 与 Events','统一异步切场景入口；发布进度并防止并发加载'),
('Pause 与 UI','按 owner 合并暂停；管理面板、作用域和弹窗互斥'),
('Audio 与 Pools','全局音频配置和通用对象复用能力'),
('Input','运行时 InputAction 和兼容 KeyCode 接口'),
('Assets 与 Localization','Resources 适配、翻译配置与语言切换'),
('Levels 与 Log','可选关卡选择能力以及诊断输出')],[4.5,12.5])
h('新增服务的原则')
p('由 GameBootstrap 创建并暴露服务，写清依赖顺序和销毁处理，不再引入第二个持久化根。GameManager、AudioManager、UserInterfaceManager 等旧组件中保留有场景适配职责，迁移时先核对 Inspector 引用再删除。')
p('直接从 GamePlay Play 仍会创建全局根，但 BootstrapEntry 不会执行；因此游戏场景必须自带所需引用与持久 UI 副本。按正式链路和直接启动两条路径分别验证。')

page('4 数值数据与 Excel 导入流程')
h('权威来源与生成产物')
p('Assets 根目录的 .xlsx 是平衡数值来源。ExcelBalanceReader 读取“兵种参数”和“技能参数”，在前 50 行查找表头并按列名映射。Unity 菜单 Cyber Crickets/Excel/一键导入 Excel → SO 执行导入；保存 Excel 本身不会自动更新游戏配置。')
p('输出为 Assets/GameData/Battle/Units/Uxx.asset、UnitCatalog.asset、units.csv、skills.csv 与 ExcelImportState.json。源路径配置在 ProjectSettings/CyberCricketsExcelImport.asset。SO 原位更新以保留 GUID、Sprite 和外部引用；不要通过删除并重建 SO 更新数值。')
h('导入器承担哪些检查')
p('拒绝必填输入中的公式、Excel 错误、重复 ID、未知字段和引用、非法枚举、非有限或越界值。技能默认 ALL/projectileSpeed 和 ALL/windup 必须存在。右侧战力与 DPS 分析公式不作为输入，导入器也不会替 Excel 重算公式。')
p('已有二十兵种的技能和攻击方式，可在缺少行为列时沿用已有 SO。新 ID 必须提供技能类型 skill 与攻击方式 delivery；若列已经存在却留空，也会报错。可选项需要与 SkillId 和 AttackDelivery 枚举匹配。')
h('一次安全的数值修改')
p('退出 Play → 修改并保存工作簿 → 在导入预览窗口查看差异与诊断 → 执行导入 → 检查 Catalog 顺序和 Sprite → 跑导入及模拟回归 → 启动固定种子对局 → 一起提交工作簿与生成产物。不要手工改生成 CSV，再期待下次导入保留它。')
p('导入前再次校验源文件，避免提交过期预览；失败时恢复原 SO、Catalog 与生成文件，清理本次新增 SO。表中删除的额外 ID 会移出 Catalog，但原资产保留。生产导入要求 U01 至 U20 完整存在。')
h('构建为什么会被阻止')
p('构建预处理检查源文件哈希、工具版本、Catalog 集合与顺序、SO 参数哈希及 CSV 内容一致性。工作簿任意内容变动都会改变源哈希，即使只改实验记录，也需要重新导入。应修复同步状态，不应为通过构建而跳过检查。')
p('UnitParameters.Validate 检查 HP、周期、半径、暴击和技能字段；EstimatedPower 是估算函数，不等同于模拟胜率。参数改变后仍需用实际交战验证克制与平衡。')

page('5 对局状态机与阵容部署')
table(['阶段','允许操作','进入下一阶段'],[
('Title','标题阶段可调用 Begin','生成敌阵后进入 Preparing'),
('Preparing','添加、减兵、撤销、清空与敌阵预览','StartBattle 且玩家非空'),
('Running','逐 tick 推进；选兵操作被忽略','模拟产生非 Running 结局'),
('Result','查看统计、日志、重试或下一敌阵','Retry 或 Next 回到 Preparing')],[2.8,7.8,6.4])
p('正式三场景流程通常跳过会话内部标题页，直接进入准备状态。Session.Add 仅接受 AllIds 中的 ID；Remove 删除该兵种最后一次选择，Undo 删除整个序列最后一项。因此 Selected 是有顺序的阵容，不应重构成仅有计数的字典而丢失部署顺序。')
h('敌阵与随机种子')
p('RosterSeed 用于阵容生成；CombatSeed 由 unchecked(RosterSeed * 397 ^ 0x63A71) 派生，用于战斗随机。敌阵不依赖玩家所选阵容，四类模板等概率选择，每队 24 至 60 个，约 60% 至 80% 来自模板核心，其余从共同池抽取。')
p('治疗和振奋支援不超过总数四分之一，必须至少包含能对地造成伤害的单位，最多重试二十次，再使用固定回退阵容。SetExperimentEnemy 是实验输入口，仅 Preparing 可用，不属于正常随机生成。')
h('六路部署不等于六路战斗限制')
p('FormationService.Build 按选择序列 i % 6 分路，路间距 1.2；左侧从 x=-6、右侧从 x=6 起步。同一路按 Ground/Air 分别排队，后一个单位按双方半径之和加 0.12 间隙向后布置。先选的单位因此站在同一路更前面。')
p('进入模拟后使用真实二维 X、Y 自由追击。初始 Lane 是部署信息，不能把当前逻辑理解为始终沿一条水平线前进。地面和空中身体碰撞分层，但索敌仍取决于攻击资格与距离。')
h('重试与下一场的差别')
p('Retry 保留所选顺序、敌阵和种子，只清掉模拟，返回准备阶段；可以重新编辑后开战。Next 对 RosterSeed 加一并重新生成敌阵，同时清空玩家选择。扩展连战或战役时，应明确哪些状态跨局保留，不能只改按钮名称。')

page('6 每个逻辑 tick 如何执行')
p('BattleSim.Hz=30，StepSeconds=1/30 秒。固定逻辑步长使画面帧率和战斗倍率不会直接改变每步计算规则。模拟使用内部随机状态，不读取 Unity Time、GameObject、物理引擎或 Unity 随机数。')
h('Step 的主要顺序')
p('① 清空伤害请求，重建空间桶；BeginSkillStep 清空治疗与待生效状态，处理状态过期，重算振奋光环。② 检查单位存活、目标合法性与索敌时机；失去合法目标时取消普通前摇，必要时规划追击或后退。')
p('③ ResolveMovement 对同层身体做二维圆形相对运动扫掠，限制穿透；应用 X、Y 位移并累计受阻 tick。④ 重建移动后的查询桶，补查刚进入射程的目标，再处理到达 tick 的在途弹体。')
p('⑤ 按稳定实体顺序处理自爆引信、前摇、冷却、治疗、弹体发射和技能命中，生成伤害与治疗请求。⑥ 统一应用待生效状态与生命结算，处理自毁和死亡，累计有效统计；Tick 加一，再判断结局。')
h('距离与攻击资格')
p('Eligible 先判断敌我、存活和 Ground/Air/Both 攻击资格。EdgeDistance 使用二维中心距离减去双方半径，并截为不小于零；LegalTarget 再检查最大边缘射程与 minRange。攻击索敌优先近距离，再按生命比例和实体 ID 打破平局；追击优先前方目标，前方没有则允许回头。')
h('伤害与同 tick 结算')
code('单次伤害 = max(1,\n  (基础伤害 + 对应甲类加伤) × 技能系数 × 暴击系数\n  - max(0, 目标护甲 - 已有减甲 - 穿甲))')
p('RequestHit 累计请求，不立即修改目标 HP。这允许同一 tick 双方互相击杀，也允许治疗与致死伤害共同结算。治疗总量限制于该 tick 结算前缺血，最终生命限制在 0 与最大生命之间。不能为了实现吸血等新效果，在遍历中直接减 HP 而破坏顺序约定。')
p('EffectiveDamage 依据结算后的净生命损失累计，不等同于 Hit 事件原始伤害之和；受到治疗和溢出伤害会使二者不同。自爆额外自毁不算敌方有效伤害。分析日志时必须先确定统计口径。')

page('7 技能和终局规则')
table(['机制','现有处理与维护要点'],[
('普通弹体','按发射时距离和弹速计算到达 tick；射手死后保留，目标已死则失效'),
('迫击炮','发射时固定落点，按 flightTime 延迟；minRange 使贴近时后退'),
('自爆与 AOE','引信启动后不取消；提前死亡不爆炸；范围伤害仅作用敌方地面单位'),
('电链与贯穿','电链避免重复目标并衰减；贯穿按规则取前三个地面目标'),
('减速与减甲','取最强效果与最长剩余期限；命中状态影响后续 tick'),
('治疗与振奋','治疗最低生命比例的范围内友军且排除自己；光环每 tick 重算，不叠加，不加快治疗'),
('反伤与处决','普通近战触发固定真实反伤且不递归；处决读取生命阈值与倍率参数'),
('轰炸','弹体到达时以存活目标当前位置为中心进行地面 AOE')],[3.1,13.9])
h('终局的判断顺序')
p('任意一方全灭后进入 drain 状态，停止新攻击，先等待所有在途弹体和已经启动且仍存活的自爆结算，再决定 LeftWin、RightWin 或 MutualDestruction。因此不能在界面看到一方为零时立刻弹胜利。')
p('双方仍存活，但全体都没有合格攻击对象且没有待处理效果时，判 NoTargets。该检查不考虑当前射程或初始横线，只看攻击资格；治疗不算敌方攻击。只要任意一方仍有合格敌人，就不能触发这一平局。')
p('随后检查 120 秒 Timeout，再检查约 10 秒既无移动也无有效生命变化的 Stalemate；停滞判断仍会等待弹体和前摇。这些分支有先后关系，修改时必须同时覆盖边界案例。')
h('复现边界')
p('同阵容顺序、相同参数、种子和同一模拟版本是复现基础。当前 BuildVersion 为 pursuit-v4；ParametersHash 对本次出场兵种的规范化参数计算 SHA256，不是整个工程资源哈希。固定步长和内部随机数有助于复现，但不能据此承诺跨运行时、跨平台浮点逐位一致。')
p('日志是排错证据，不是现成的“导入后自动播放”功能。若做正式回放，应持久化完整输入、参数版本和代码版本，并补充读取器与回放校验。')

page('8 表现层和 UI 的运行方式')
h('画面帧如何推进逻辑')
p('BattleArenaController.Update 先检查本地 paused 与 PauseService.IsPaused。允许运行时，将 Time.unscaledDeltaTime × speed 加入 accumulator；每帧最多推进八个固定步，每次记录前一位置，调用 session.Step，再消费新增事件。余量保留，追不上时显示“模拟速度受限”。')
p('视图使用上一逻辑位置与当前快照位置插值。1、2、4 倍速改变现实时间内推进的步数，不修改 Step 内规则。由于使用 unscaledDeltaTime，单独设置 Time.timeScale=0 不足以控制战斗，必须使用 PauseService 或现有暂停入口。')
h('对象复用与表现资源')
p('控制器拥有独立的 viewPool 和 effectPool，复用单位视图与特效；它们并不是所有操作都委托给全局 PoolService。新增对象归还时要重置目标、文字、颜色、透明度、缩放和计时，避免上一局状态污染下一局。')
p('UI 主要由 BuildUI 在运行时构建，卡牌描述、技能说明和结果文字有硬编码。角色标签数组 roles 与 AllIds 按下标对应。中文字体通过操作系统动态创建；做跨平台发布时应配置项目内具有中文覆盖的字体资源。')
h('通用 UI 生命周期')
p('UiPanel 分 Persistent、MainMenu、Gameplay。UIService 管理注册、开关、栈、作用域及互斥组。OpenExclusive 只在同一生命周期组内互斥；跨生命周期的系统弹窗使用 SystemModal 等 Exclusive Group。')
p('持久 Canvas 由根对象保存；场景中的重复面板按已有规则去重。场景专属面板销毁时注销，订阅全局事件的组件应在禁用或销毁时 Dispose。不能仅隐藏面板而永久保留所有回调。')
h('新增一个面板')
p('确定生命周期 → 添加 UiPanel 和唯一 ID → 由对应控制器扫描注册，包括 inactive 子物体 → 指定是否暂停、切场景是否关闭和互斥组 → 通过 UIService.Open 或 Close 操作 → 验证连续切场景、Esc、重复进入和叠加暂停。需要参与全局生命周期的 Arena 新面板，也应明确接入该服务，而非只创建一个孤立 Canvas。')

page('9 如何新增兵种和技能')
h('使用已有行为新增 U21')
p('① 在 Excel 增加唯一 ID、全部必填参数，并明确 skill 与 delivery；在技能参数表增加合法字段。② 导入生成 U21.asset，绑定 Sprite，确认进入 Catalog。仅完成这两步，还不会自动进入当前游戏选兵池。')
p('③ 更新 BattleSession.AllIds，使 Add、构造校验、共同敌阵池能识别它；如只希望玩家使用而不希望敌方随机出现，需要拆开两个池，不能继续共用 AllIds。④ 扩充 BattleArenaController 的 roles、卡牌说明和统计逻辑，检查滚动区域。')
p('⑤ 检查 BattleCardPortraits、预览和按 ID 的美术规则，给新兵种合理回退。⑥ 搜索 U20、AllIds、20、19 等假设并逐项判断，特别是性能实验跳过自爆兵种的固定索引和要求恰好二十条记录的测试；不要直接全局替换数字。')
p('⑦ 跑导入回归、会话选兵测试、空地攻击资格测试与实际界面验证。确认减兵、撤销、重试、下一敌阵和日志中都能正确处理新 ID。若某些产品约束仍要求固定二十兵种，先决定是否改变约束，再修改对应导入验证。')
h('新增一种真正的新技能')
p('先写清触发时点、目标资格、距离度量、叠加规则、死亡后行为和终局等待需求。然后在 SkillId 末尾追加枚举值，避免插入导致既有 SO 中整数序列化含义改变。扩展 Excel 字段白名单、跨表检查与运行参数校验。')
p('在 BattleSim 或 BattleSim.Skills 中增加规则与状态；通过请求缓冲参与统一生命结算，状态持续时间使用 tick。若新增延迟效果，必须纳入 HasPendingEffects 和终局 drain，否则会提前结算。再增加事件、表现消费与技能说明。')
p('测试至少覆盖正常触发、无目标、目标中途死亡、施法者死亡、同 tick 相互作用、重复施加、终局边界与同输入复现。先验证模拟，再接动画和音效，避免画面正确掩盖规则错误。')
h('建议的数据驱动改造')
p('把开放列表、敌方池、角色说明、解锁状态和卡牌元数据从固定数组迁移为配置，保留稳定 unitId 作为引用。这样后续新增内容主要修改数据，减少必须同步改多个位置的风险；这属于后续改造建议。')

page('10 扩展场景 存档 输入与语言')
h('新增战斗模式或关卡')
p('增加独立控制器并继续复用 BattleSession/BattleSim，使用 BattleModeSelector 选择启用对象，防止两个模式同时操作同一镜头和输入。若需要新场景，将其加入 Build Settings，通过 SceneService.Load 进入；同时明确持久 UI、场景专属 UI 和销毁清理。')
p('Levels 目录提供章与小关卡框架，通过 Resources/LevelCatalog 读取目录，Enter 发布选择事件并加载章节场景。但当前 Arena 闭环不依赖该系统；缺失 LevelCatalog 的警告不代表自动战斗无法启动。正式接入战役时，还需连接胜负结果、关卡完成、解锁与存档。')
h('存档不是现成的对局快照')
p('SaveService 提供三个槽位，API 索引为 0、1、2，对应 saves/slot-1.json 至 slot-3.json。当前 PlayerSaveData 仅含 version、level、health、position、hasDebugFlag，无法恢复正在运行的 BattleSim，也没有自动保存所选阵容。')
p('新增阵容保存可先保存有序 unitId 列表、RosterSeed 和版本；读档后重新验证 ID 并返回准备页。中途续战则需要保存随机状态、单位内部状态、冷却、状态期限、弹体、tick 等完整信息，或通过确定性输入重算；这是额外功能，不能只保存 HP 与坐标。')
p('当前 SaveService 与设置写入使用临时文件，再删除旧文件并移动新文件。它降低半写文件风险，但不是严格无间隙原子替换：删除与移动之间中断仍可能丢失旧文件。正式产品建议加入备份、可靠替换和版本迁移；目前 TryLoad 只接受已支持版本，并非已有完整迁移管线。')
h('输入扩展')
p('InputService 已构建四个移动 InputAction，并保留 KeyCode 兼容接口，工程使用 Both 模式。新增行为应通过服务统一定义和绑定，检查改键保存、UI 焦点及取消订阅；不要在各个控制器里散落新的直接按键检测。切换到仅 Input System 前要迁移旧调用者。')
h('语言扩展')
p('LocalizationService 从 Resources/LocalizationTable 读取翻译，缺失内容有英文或 key 回退；LanguageCatalog 定义支持语言与规范化。新增语言需同步目录、翻译、选择界面和字体覆盖。Arena 中硬编码中文文本不会因已有语言服务而自动翻译，需要逐步替换为本地化 key。')

page('11 测试与验收流程')
h('按变更选择验证层')
table(['变更','应验证的内容'],[
('数值与 Excel','ExcelImportTests、UnitImportTests；哈希、GUID、Sprite、过期预览和回滚'),
('会话与部署','BattlePrototypeTests、BattleSimulationTests；选择顺序、阶段锁定与六路部署'),
('攻击与技能','BattleSkillTests、BattleSimulationTests；空地资格、同 tick、弹体和终局'),
('场景与主菜单','SceneIntegrationTests、LanguageSelectionTests；入口、场景引用与语言'),
('全局基础数据','CoreDataTests；设置与存档默认结构'),
('表现与性能','实际 Play 与 Player；暂停、倍率、点选、日志、字体和内存')],[3.3,13.7])
p('以上是按现有测试文件归类的入口，具体覆盖以测试方法为准。Unity Test Runner 选择 EditMode 执行。历史 Reports/ExcelImport/tests.json 记录 83/83 通过，Reports/NoTargetsDraw/tests.json 记录 71/71；它们属于不同阶段，不能当作本次重新执行的测试结果。')
h('命令行回归范式')
code('Unity.exe -batchmode -projectPath "工程绝对路径"\n  -runTests -testPlatform EditMode\n  -testResults "绝对路径/results.xml"\n  -logFile "绝对路径/tests.log"')
p('这是一条命令的分行展示，实际执行时合并为一行，并替换 Unity.exe 为项目对应编辑器绝对路径。避免与已经打开的同一工程争用；保留 XML 与日志，根据失败内容判断，不只看进程是否启动。')
h('最小人工验收清单')
p('从 Bootstrap 开局与直接 GamePlay 启动；选兵、减兵、撤销、清空；空阵容禁用开战；开战后禁止修改阵容；暂停与设置叠加不误恢复；1× 和 4× 固定输入逐事件一致；同种子重试保留选择；下一场种子变化并清空；返回主菜单后再次进入；日志文件可找到。')
p('战斗边界还应覆盖：空军对地面、无合格攻击对象、同时全灭、发射者先死、目标先死、迫击炮贴身、自爆引信期间死亡、治疗同 tick 救命与过量上限。UI 测试不能替代这些纯逻辑验证。')
h('性能实验的解释')
p('BattleValidationRunner 菜单可运行平衡与逻辑实验，Player 支持 -benchmark -units 500 -seconds 20 等压力参数。旧 Phase5-7 数字来自移动更新前，不能作为当前自由追击逻辑的性能证明。逻辑计时、全帧耗时和最近一次 Step 的 P95 是不同指标；事件日志、数字和 UI 仍可能分配内存。')

page('12 日常维护与故障定位')
table(['现象','先检查','处理方向'],[
('数值改了没有生效','工作簿保存、ImportState 和 SO','退出 Play 并重新导入；检查源文件路径'),
('构建提示数据过期','源哈希、Catalog 顺序、CSV','重新导入并提交整套产物'),
('新兵种存在却不可选','AllIds、roles 和 UI 循环','同步开放池与界面，不只添加 SO'),
('单位靠近却不攻击','targets、层、边缘射程、minRange','先检查模拟快照和事件，再看动画'),
('暂停后仍有逻辑推进','unscaledDeltaTime 与暂停 owner','统一经 PauseService 请求和释放'),
('关闭设置后仍暂停','是否还有别的 owner','只释放自己的暂停，不滥用 ClearAll'),
('切场景后重复 UI 或回调','UiPanel ID、注册和订阅生命周期','核对持久根、去重与 Dispose'),
('一方死光未立即结算','在途弹体、自爆和 drain','等待规则完成；排查遗漏的延迟效果'),
('存档读不出','槽位索引、JSON、version','检查日志与备份，区分缺失和版本问题'),
('打包后中文缺字','动态字体与目标系统字体','提供覆盖完整的随包字体')],[4.0,6.3,6.7])
h('一次可以复现的缺陷记录')
p('记录编辑器或 Player、代码版本、阵容种子、战斗种子、双方完整选择顺序、参数哈希、结局和出现问题的 tick，并附战斗 CSV。先用相同输入复现模拟，再判断是否只属于镜头、插值或特效问题。')
p('Arena 导出日志位于 Application.persistentDataPath/battle-logs。设置与存档也位于 persistentDataPath 下；不要把 Assets 下的静态验证 CSV 当成玩家当前会话的日志。')
h('提交时保持引用稳定')
p('Unity 资源移动和重命名尽量在编辑器内完成，保留 .meta；不要手工删除 Catalog 仍引用的资产。代码变更提交脚本与相关 .meta，数据变更提交 Excel、SO、Catalog、CSV 与导入记录，场景变更检查序列化引用。')
p('SceneIntegrationBuilder、BattleArenaBuilder 等会修改场景或生成对象，属于工程构建工具，不是每次启动都应执行的运行入口。重新运行之前先核对版本差异并保存可回退状态，防止覆盖手工制作的场景内容。')

page('13 发布与渐进式维护计划')
h('一次完整的发布步骤')
p('① 确认 Unity 版本、包锁定和目标平台；避免无关升级与功能改动混在一起。② 退出 Play，导入最新工作簿并确认同步检查通过。③ 执行 EditMode 回归，保留结果文件；有规则变化时补充固定输入回归。')
p('④ 检查 EditorBuildSettings：Bootstrap 第一，随后 MainMenu、GamePlay，三个都启用。⑤ 使用工程当前构建流程产出 Windows 64 位 Player，在独立进程完成开局、战斗、暂停、返回与日志验证。⑥ 交付整个构建目录，包括 Data、MonoBleedingEdge、UnityPlayer 等依赖，不只复制 exe。')
p('⑦ 记录构建版本、代码提交、参数哈希、测试结果、目标机器和已知限制。保留上一版完整构建以及对应工作簿和资产；需要回退时整体回退，避免只换可执行程序却混用旧数据目录。')
h('建议优先处理的维护工作')
table(['优先级','建议','收益与边界'],[
('高','把 AllIds、roles 和敌方池改为明确配置','解除新增兵种必须同步改固定数组的限制'),
('高','拆分 BattleArenaController 的 UI、调度和特效职责','减少界面调整影响模拟推进的风险'),
('高','建立存档版本迁移与备份策略','在加入成长、解锁和战役前稳定数据契约'),
('中','把 Arena 文案接入本地化并固定字体资源','让语言选择覆盖核心玩法'),
('中','抽离纯模拟程序集和可重放输入格式','便于批量回归、外部工具与长期追踪'),
('按需求','替换 AssetService 的 Resources 适配','仅在内容下载或资源预算提出实际需求时实施')],[2,7,8])
h('避免一次性重写')
p('先为现有行为保留固定输入和事件基线，再一次只迁移一个职责。例如先把卡牌元数据移出控制器并验证选兵，再把特效消费独立，最后调整调度。每一步都保持三场景闭环可运行，减少“架构变干净但游戏暂时不能玩”的阶段。')
p('维护的核心不是持续增加 Manager，而是让配置、会话、模拟、表现和应用服务各自拥有清楚的状态边界。评审一个改动时，先问它改变哪类状态、由谁创建与清理、如何复现，再讨论类名和文件组织。')

page('14 源码阅读索引与现有兵种')
p('下列路径可在工程内直接查找。建议按 Application → Battle/Data → BattleSession → BattleSim → Presentation 的顺序阅读，再按维护任务查看服务与工具。')
table(['入口位置','重点阅读'],[
('Assets/Script/Runtime/Application','GameBootstrap.cs、BootstrapEntry.cs'),
('Assets/Script/Runtime/Battle/Data','UnitParameters.cs、UnitDefinition.cs、UnitCatalog.cs、UnitCsvReader.cs'),
('Assets/Script/Runtime/Battle/Simulation','BattleSession.cs、FormationService.cs、BattleSim.cs、BattleSim.Skills.cs'),
('Assets/Script/Runtime/Battle/Presentation','BattleArenaController.cs、BattleModeSelector.cs、BattleSandboxController.cs、BattleBenchmarkRunner.cs'),
('Assets/Script/Runtime/UI','UIService.cs、UiPanel.cs、UserInterfaceManager.cs、UI_LIFECYCLE.md'),
('Assets/Editor/Battle/ExcelTools','ExcelBalanceReader.cs、ExcelUnitImport.cs、ExcelImportWindow.cs、README.md'),
('Assets/Script/Runtime','ARCHITECTURE.md、SAVE_SLOTS.md、INPUT_SETUP.md'),
('Reports','ExcelImport、SceneIntegration、MovementUpdate、NoTargetsDraw、Phase5-7')],[7.1,9.9])
page('附录 兵种行为速查')
rows=list(csv.DictReader(Path('Assets/GameData/Battle/units.csv').open(encoding='utf-8-sig')))
table(['ID','兵种','层与攻击资格','技能'],[(r['unitId'],r['name'],r['layer']+' / '+r['targets'],r['skill']) for r in rows],[1.4,3.4,5,7.2])
p('详细数值以当前 Excel 与导入后的 SO 为准；本表仅帮助定位行为。修改枚举、技能字段或兵种目录时，同步更新这份手册与对应测试。')

d.core_properties.title='赛博斗蛐蛐程序架构与扩展维护手册'
d.core_properties.subject='Unity 项目启动流程 战斗模拟 数据导入 扩展与维护'
d.core_properties.author='项目技术文档'
for el in list(d.styles.element.iter(qn('w:pBdr'))):
 el.getparent().remove(el)
for el in list(d.element.iter(qn('w:pBdr'))):
 el.getparent().remove(el)
d.save(OUT/'赛博斗蛐蛐程序架构与扩展维护手册.docx')
print(OUT/'赛博斗蛐蛐程序架构与扩展维护手册.docx')



