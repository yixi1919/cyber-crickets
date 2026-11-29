# UI 生命周期约定

## A 类：Persistent

设置、全局提示等跨场景 UI 放在独立的 `Canvas_Persistent` 中。Canvas 根节点挂 `UserInterfaceManager`，并把其 `Persistent Canvas Root` 指向自身；每个面板根节点添加 `UiPanel`，将 `Lifetime` 设为 `Persistent`。

`UserInterfaceManager` 只会对 `Canvas_Persistent` 根节点调用 `DontDestroyOnLoad`，不会对任何子面板调用，因而不会产生非根对象 warning。通常勾选 `Close On Scene Change`：对象保留，但切场景时面板收起；若一个 UI 必须跨切场景继续显示（例如加载遮罩），取消勾选。

建议固定 ID：`Setting`、`Controls`、`GlobalDialog`、`Loading`。

## B 类：MainMenu

主菜单场景独占的面板根节点添加 `UiPanel`，`Lifetime = MainMenu`。例如 `Credit`、`Language`、`Guide`、`Start`。场景卸载时其 `OnDestroy` 会调用 `UIService.Unregister`，不会留下无效引用。

## C 类：Gameplay

游戏场景独占的面板根节点添加 `UiPanel`，`Lifetime = Gameplay`。例如 `Esc`（暂停菜单）、`Exit`（退出确认）、背包、地图。暂停菜单将 `Pauses Game` 勾选。

## 常用调用

```csharp
var ui = GameBootstrap.Instance.UI;
ui.Open("Setting", true);                 // 叠加打开 A 类设置，并暂停
ui.OpenExclusive("Credit");               // 仅关闭其他 B 类面板后打开 Credits
ui.Close("Setting");
ui.CloseTop();
ui.CloseScope(UiLifetime.Gameplay);        // 清理游戏场景 UI
ui.CloseAll();                             // 切场景前使用
```

`OpenExclusive` 只会关闭同一 A/B/C 组，绝不会误关另一组。场景变更时，服务会关闭所有勾选了 `Close On Scene Change` 的面板；B/C 物体随后卸载并自动注销。

## 系统弹窗互斥

`PauseMenu`、`Setting`、`Control`（以及旧名称 `Controls`）和 `ExitConfirmation` 默认同属 `SystemModal` 互斥组。它们跨 A/C 生命周期也不会同时显示：使用 `OpenInExclusiveGroup(...)` 打开时，会自动关闭该组另外的面板。其他自定义弹窗可在 `UiPanel > Exclusive Group` 填入同一个组名，获得同样规则。

## 场景按钮

- `MainMenuController.StartGame()`：关闭 UI 后异步进入 `Gameplay Scene Name`。
- `UserInterfaceManager.ResumeGame()`：关闭暂停菜单。
- `UserInterfaceManager.ReturnToMainMenu()`：关闭 UI 后异步进入 `Main Menu Scene Name`。

这两个场景名必须和 **File > Build Settings** 中的场景名称一致。

## 从任意场景直接 Play

每个可单独调试的场景都放置同一个 `PersistentUi` prefab（以及该场景自己的 B 或 C UI）。从主菜单进入游戏时，先到达的 PersistentUi 会保留，后来场景里的同 ID 副本会自行销毁；从游戏场景直接 Play 时，该场景自己的副本则成为唯一的持久 UI。`GameBootstrap` 会在首个场景之前自动创建，不需要手动摆放。

`Canvas_Persistent` 可同时容纳 A 类的 Setting 与 C 类的 PauseMenu、ExitConfirmation。后两者的 `Lifetime` 仍选 `Gameplay`：它们只是物理上随 Canvas 存活，逻辑上仍会在切场景时关闭。将真实游戏场景名填入 `UserInterfaceManager > Gameplay Scene Names`，并勾选 `Enable Gameplay Pause Input`；这样它在菜单场景不会响应暂停输入。

主菜单场景只放 `MainMenuController`。两个根控制器都会以 `GetComponentsInChildren<UiPanel>(true)` 查找包含 inactive 子物体在内的面板；注册完成后统一关闭。UI 面板不再依赖自身激活来注册。
