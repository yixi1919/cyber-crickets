# 一键 Excel → ScriptableObject

## 使用

1. 在 Excel 中修改并保存 Assets 根目录的平衡表。
2. 在 Unity 点击 **Cyber Crickets → Excel → 一键导入 Excel → SO**。根菜单的 **1 Import Excel balance table** 使用同一流程。
3. 正常 Play 或构建。修改运行中对局不会回写配置，导入前须退出 Play。

需要看变更时，打开 **Cyber Crickets → Excel → 导入预览与同步状态**。窗口提供选择/打开 Excel、校验预览、一键导入和同步检查。源文件路径保存在 ProjectSettings/CyberCricketsExcelImport.asset，使用工程相对路径，可随工程共享。只支持工程内的 .xlsx。

## 数据约定

读取「兵种参数」和「技能参数」两张表，前50行查找表头，不要求表头固定在第五行；按列名读取，允许调换列序和空白行。

兵种参数必填列：

ID、名称、层、甲类、HP、护甲、基础伤害、周期 秒、边缘射程、速度、半径、攻击资格、暴击率、暴击倍率、轻甲加伤、重甲加伤、穿甲、AOE半径、估算命中数、HPS、功能分。

同时接受 units.csv 中对应的英文列名。技能表必填 ID、字段、数值，也接受 unitId、field、value。技能默认项 ALL/projectileSpeed 和 ALL/windup 必须存在；专属项覆盖对应默认值。

输入列只接受实际值。公式输入、Excel错误、空必填单元格、重复ID、未知技能字段/引用、非法枚举和非有限或越界数值均拒绝。错误指出工作表与单元格，跨表规则补充兵种ID。原表右侧的战力/DPS等分析公式不导入，工具不负责公式重算，也不修改原工作簿。

### 技能类型与攻击方式

原表没有这两列。当前二十兵种的行为配置从已有SO保留，因此可直接使用原表的一键数值导入。

需要由Excel管理行为、或从空目录生成新兵种时，在「兵种参数」表头添加以下两列，建议放在现有分析列后，避免移动原公式：

| 中文列名 | 英文列名 | 可用值 |
|---|---|---|
| 技能类型 | skill | None、SelfDestruct、Flame、Mortar、Chain、Slow、Heal、Rally、Corrosion、Bombing、Pierce、Reflect、Execute |
| 攻击方式 | delivery | Melee、Projectile、Special |

提供了列就以Excel为准，存在该列但某行空白会报错，不静默回退。新ID缺少这两列会报错。已有数值不从CSV回退；只有旧表缺失的这两个行为字段沿用现有SO。

## 输出与引用

- Assets/GameData/Battle/Units/Uxx.asset：自动创建或按ID原位更新UnitDefinition。
- Assets/GameData/Battle/UnitCatalog.asset：按Excel行序维护目录。
- units.csv、skills.csv：自动生成的兼容文件，供现有实验和测试读取，不应人工改数值。
- ExcelImportState.json：来源路径、源文件SHA256、导入配置SHA256、工具版本、导入时间和ID顺序。

原位更新保留SO的GUID、已绑定Sprite和外部引用。新SO没有Sprite时，尝试按ID在现有兵种美术目录中寻找唯一匹配；没有唯一匹配会给出警告，需要在SO中指定。

未变化的SO不重写。提交前重新读取校验，源文件在预览后变化会拒绝过期提交。数值、引用与文件写入异常会恢复原SO、Catalog和生成文件，删除本次新建的SO。

表中移除的额外ID会移出Catalog，原SO保留，不自动删除资产。当前游戏依赖U01–U20，因此生产目录不允许缺失这二十个ID；额外ID可生成SO，但自动扩充游戏选兵界面不属于此导入工具的功能。

## 构建与自动化

构建前强制检查：Excel存在且合法、导入记录版本有效、源文件哈希相同、Catalog集合与顺序相同、SO数值哈希一致、生成CSV一致。任一项过期会阻止构建，并提示重新导入。整个工作簿的改动都改变源文件哈希，即便只修改了实验记录，也需要重新执行一次导入。

Unity命令行可调用：

    Unity.exe -batchmode -quit -projectPath <工程绝对路径> -executeMethod CyberCrickets.ExcelTools.ExcelUnitImport.ImportBatch -logFile <日志绝对路径>

成功退出码0，失败退出码1。CI应先导入，再构建；提交Excel、SO、Catalog、CSV及导入记录。旧CSV菜单保留在 Excel/Legacy，使用后仍须恢复Excel导入才允许生产构建。

## 依赖与验证

ExcelDataReader 3.8.0，官方NuGet包中的netstandard2.0程序集，MIT许可。来源：https://github.com/ExcelDataReader/ExcelDataReader ，许可证位于Plugins目录。DLL SHA256：

    02ADF4FCB215168308B838A9D0A0858B007BEA2C44495CD4A60DD43851F9AA85

读取库和工具均限Editor，不进入Player。无需安装Excel、Python、NuGet插件或在运行时解析xlsx。测试覆盖原工作簿、单元格诊断、重复/未知ID、输入公式拒绝、列重排、新行为列、SO新增、原位更新、GUID/图片保留、过期预览、重复导入及提交失败回滚。实际验证结果在 Reports/ExcelImport。
