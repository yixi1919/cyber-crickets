# 赛博斗蛐蛐

一个用 Unity 开发的对战游戏原型。项目包含战斗模拟、单位技能和数值表导入工具，可以在编辑器中调整单位配置并验证战斗逻辑。

## 本地运行

1. 在 Unity Hub 中安装项目使用的编辑器版本 `2022.3.51f1c1`。
2. 将本仓库根目录添加到 Unity Hub，打开工程并等待资源导入完成。
3. 打开 [Bootstrap 场景](Assets/Scenes/Bootstrap.unity)，点击 Play，从主菜单进入游戏。

## 开发入口

| 路径 | 内容 |
| --- | --- |
| [Assets/Scenes](Assets/Scenes) | 启动、主菜单和游戏场景 |
| [Assets/Script/Runtime](Assets/Script/Runtime) | 运行时逻辑，包括界面、场景切换、存档和本地化 |
| [Assets/Editor/Battle](Assets/Editor/Battle) | 战斗场景构建、单位数据导入与验证工具 |
| [Assets/Tests/EditMode](Assets/Tests/EditMode) | 战斗模拟、技能、数据导入和场景集成测试 |
| [Docs/Architecture](Docs/Architecture) | 架构文档 |

在 Unity 中打开 **Window → General → Test Runner**，切换到 **EditMode**，点击 **Run All** 运行测试。
