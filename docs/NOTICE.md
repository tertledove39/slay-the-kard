# 修改注意事项

> ⚠️ **每次开始修改代码之前必须先阅读本文档！**

---

## 一、卡牌生命周期（最高优先级）

### 卡牌入场
- 必须调用 `battlefield_.AddToBattleField(card)` 将卡牌添加到战场
- 该方法执行：`AddChild(card)` + `cardInPlaces.Add(card)`
- 不要直接手动 `AddChild` 而不加入 `cardInPlaces`，否则排序/死亡检查会遗漏

### 卡牌出场/移除
- 必须调用 `battlefield_.RemoveCard(card)` 移除卡牌
- 该方法执行：检查敌方HQ死亡 → `cardInPlaces.Remove(card)` → `card.Dead()` → 刷新守护状态
- 【注意】`RemoveCard` **不会**主动调用 `place_.UnbondCard()`，但 `card.Dead()` 内部会解绑
- 临时选择卡（ShowCardChoice中的卡）**不要**调用 `RemoveCard`，应从父节点剥离并回收到对象池
- 弃牌走 `CardDiscardAndRemove(card)` 带弃牌动画

### 卡牌死亡
- `cardBase_.Dead()` 会解绑 place、设状态为destroyed、回收到 ResourceManager 对象池或 QueueFree
- 调用 `Dead()` 后不要再访问该卡牌对象

---

## 二、SetMyPlace 安全使用

- **绝对不能传 null**！`SetMyPlace(null)` 会在 `place.BondCard(this)` 处抛出 NullReferenceException
- 如需清空卡牌的位置绑定，请使用 `ClearMyPlace()`
- 在 `_Ready()` 中已注册好 `battleField` 引用

---

## 三、特性(Trait)修改规范

### 修改 traits 时必须检查 ConsoleCommands
- 如果新增/修改了特性名称，必须在 `battlefield_.cs` 的 `ConsoleCommands` 数组中同步更新相关指令名称
- 当前 ConsoleCommands 位置：`battlefield_.cs` line 923-936
- `AddTrait(name)` 和 `RemoveTrait(name)` 指令依赖 `GetUnitTraits()` 解析特性字符串
- 新增特性必须在以下位置同步：
  1. `cardBase_.cs` 的 `UnitTraits` 枚举（Flags，按位标记）
  2. `cardBase_.cs` 的 `AddTrait()` — 初始化运行时状态
  3. `cardBase_.cs` 的 `RemoveTrait()` — 清理运行时状态
  4. `cardBase_.cs` 的 `BuildTraitPrefix()` — 描述文本
  5. `cardBase_.cs` 的 `GetTraitDescription()` — 悬停提示
  6. `cardBase_.cs` 的 `IconCache.TraitIcons` — 图标映射
  7. `cardBase_.cs` 的 `GetTraitIconTint()` — 状态颜色
  8. `cardBase_.cs` 的 `GetAllAttributes()` — attribute列表

---

## 四、效果指令系统

### 新增效果指令必须修改的位置
1. `battlefield_.cs` `ParseAndExecuteEffect()` (~line 3372-4459) — 添加指令处理分支
2. `battlefield_.cs` `ConsoleCommands` 数组 — 添加用于Tab补全的指令名
3. 如需支持 &变量替换：`battlefield_.cs` `ReplaceVariables()` (~line 1397)

### 效果脚本语法规则
- 逗号 `,` 分割不同段（最高优先级分隔符）
- 竖线 `|` 分割不同指令
- `&` 结尾为跳转标签定义；`End&` 为 foreach 结束标记
- `[icon=xxx,description=yyy]` 为属性元数据（会被 StripBrackets 剥离）
- 引号内 `"..."` 和括号内 `()` 的分隔符会被忽略

---

## 五、数据配置原则

### 禁止魔鬼数字
- 所有数字/字符串应配入配置文件（cards/card.ini、bin/AreaPool.ini 等）
- 同一数据只能在一处配置，禁止多处硬编码

### 卡牌层级（`ZIndex`）约定

卡牌与特效的层级数字散在几个文件里，改之前先看这张表。**老板要的顺序（从高到低）：
弃牌相关动画卡牌 > 手牌 > 移动动画卡牌 > 场上的卡。**

| 层 | 数字 | 写在哪 |
|---|---|---|
| 场上的普通卡 | 10（`cardBase_.ZIndexField`） | `battlefield_.cs` 的 `RefreshAllCardDisplayOrder()` |
| **飞掠/空袭抬起的卡** | 12（`FlyingEffect.TopZIndex`） | `core_logic/FlyingEffect.cs` |
| **移动中的卡** | 15（`cardBase_.ZIndexMoving`） | `cardBase_.MoveToPosition()` 期间抬起，结束恢复原层级 |
| **手牌** | 20（`cardBase_.ZIndexHand`） | `RefreshAllCardDisplayOrder()` / `SetHover` / `ResetVisualsInstant` |
| **阵亡/弃置动画中的卡** | 21..29（`DiscardZBase`..`DiscardZMax`） | `battlefield_.cs`，经 `NextDiscardZIndex()` 取号 |
| 悬停的手牌 | 30 | `SetHover` |
| 选项 UI 里的卡 | 40 | `RefreshAllCardDisplayOrder()` |
| 正被拖拽的卡 | 100 | `cardNowChoose.ZIndex` |
| 控制台 / 顶层 UI | 1000 | 同上 |

**不变式**：手牌（20）必须压在所有**场上卡**（10）与**移动中的卡**（15）上面——
手牌是玩家随时要点的东西，被场上的卡盖住就没法操作了（`SetHover(false)` 曾把手牌写死成
`ZIndex = 10`，于是手牌和场上卡同层、再按子节点顺序排，手牌就沉到了下面）。
弃牌动画（21..29）按老板要求压在手牌上面，但必须低于悬停手牌（30）。

移动中的卡（`isMoving`）在 `MoveToPosition()` 期间抬到 15（手牌在换牌界面里移动时留在 20），
并让 `RefreshAllCardDisplayOrder()` 跳过它；移动结束**按当前状态**回到手牌 20 / 场上 10
——**不能恢复「移动前的层级」**：手牌出牌落地前是 20，恢复回去会让刚部署的单位一直停在
手牌层、压在手牌上面。`setState()` 也会同步层级（移动中与拖拽中除外）。
悬停状态结束（`SetHover`）与 `ResetVisualsInstant()` 同样按状态回层，不会把手牌打回 10；
`SetHover` 把层级设置放在「视觉状态没变化」的短路**之前**，保证鼠标指向的手牌始终在最上层。

踩过的坑：

- `_discardZCounter` 曾经是 `= 50` 且无限自增——弃牌动画整段压在**手牌上面**。
  后来改成 `[11, 19]`（手牌下面），与老板要求的顺序相反；现在改成 `[21, 29]`：
  弃牌动画 > 手牌，但仍低于悬停手牌 30。区间取号**封顶**（宁可几张同层），
  每批弃置前由 `ResetDiscardZCounter()` 重置。
- `SetHover(false)` 曾经写死 `ZIndex = 10`：手牌悬停移出后掉到和场上卡同层，
  再按子节点顺序排就沉到场上卡下面了。现在按 `state == inHand` 回到 20。
- 飞掠抬起的卡曾经在场景里写死 `TopZIndex = 200`。**场景值优先于 C# 默认值**，
  所以改 C# 默认值不会立刻生效——要连场景里那一行一起改（或删掉让它吃默认值）。
- **改过层级的特效，收尾时必须把 `_displayOrderDirty` 标脏**，光还原自己存的那个值是
  不够的。攻击是从**拖拽释放**发起的（`Attack(cardNowChoose, ...)`），那会儿卡被抬到
  **100**；`FlyingEffect` 存下的 `baseZIndex` 就是 100，播完还原回去等于把它永久留下——
  表现就是「落回桌面仍压着手牌」，而且**不会自己好**（层级只在
  `RefreshAllCardDisplayOrder()` 里被改回去，而那函数只在标脏时才跑）。
  正确做法是 `if (GetParent() is battlefield_ field) field._displayOrderDirty = true;`，
  **让权威去重算，而不是自己猜一个值**。同类：`CardDiscardAndRemove`、`RetreatUnit`。

由 `tests/verify_card_layering.py` 守着：抬起卡与弃置动画的层级都必须在 10 与 20 之间。

### export 的中文说明写在 C# 的 `/// <summary>` 上，不要指望 `.tscn`

`.tscn` 里确实可以写分号注释（**必须单独成行**，写在属性行尾会被当成值的一部分）：

```
; 摆动一个来回要几秒
SwaySecondsPerCycle = 4.0
```

**但它留不住**——已实测：在 Godot 编辑器里打开并保存一次场景，会

1. 把所有 `;` 注释**整段抹掉**；
2. **省略取值恰好等于 C# 默认值的属性**（`flying_effect.tscn` 原有 9 项导出值，保存后
   只剩 `SwayDegrees`、`SwaySecondsPerCycle` 两项——因为只有这两项和代码默认值不同）。

所以「每个 `[Export]` 都要在场景里显式写出值」这个要求本身**做不到**，不要再往上写。
中文说明的唯一可靠落点是 C# 的 `/// <summary>`，那也正是编辑器里悬停能看到的那份：

```csharp
/// <summary>摆动**一个来回**要几秒。</summary>
[Export] public float SwaySecondsPerCycle = 2f;
```

- 场景里写了 `;` 注释当然更好（编辑器打开时能直接看到），但**它随时会消失，别依赖**。
- 由 `tests/verify_attack_effects.py` 守着两件钉得住的事：①每个 `[Export]`（含继承来的）
  上方都有中文 `///` 说明；②场景里写的属性名必须真实存在——Godot 对拼错的属性名是
  **静默忽略**的（`SwayDegree = 5` 不报错、只是改了没反应），只能靠这条挡住。
- 场景注释只作提示打印，**不作失败**：拿一个编辑器保存一次就会消失的东西当断言，
  只会制造没人看的假红灯。

### 配置项位置
| 配置 | 文件 |
|------|------|
| 卡牌属性 | `cards/card.ini` |
| 敌方行动预设 + 关卡开局效果 `battleStart=` | `cards/enemyTurn.ini` |
| 区域池 | `bin/AreaPool.ini` |
| 玩家初始卡组 | `bin/deck.ini` |
| 事件 | `bin/event.ini` |
| 背景音乐槽位 `[music]` 与音效槽位 `[sfx]` | `configs/music.ini` |
| 设置项与音量滑块 | `bin/setting.ini` |
| **本局存档**（单存档位，运行时生成、不在仓库里） | `user://save.cfg` |

### 存档 / 读档约定

- **存档只有一份**（`user://save.cfg`），由一个 `SaveManager` 统一读写。**不要再开第二份序列化**。
- 存的是 `BattleStateManager` 的**本局进度** + 一个**战斗 id**（`SelectedEnemy`，如 `berlin`）。
  读档靠 `IsCampaignMode` 判断回哪：真 → `bin/battleField.tscn`，假 → `bin/worldMap.tscn`。
- **战斗内的棋盘不还原**（手牌、场上单位、指挥点）。读档是**重新打这一场**，
  不是从半途接着下——老板要的是「保存战斗的 id」，那就只存 id。
- **「当前抽到的那三个任务」不进存档**：它是 `WorldMap` 的瞬时交互状态
  （`_drawnArea` / `_drawnIds`，关面板或离开地图就作废）。真正的进度——烈度、解锁、
  血量、物资、卡组、商店——全都存。读档后那三个选项重新抽一次。
- **认输不要另写一套失败流程**：把玩家总部防御打到 0、再 `await CheckIfAnyUnitDiedAsync()`
  即可，扣血规则/结算面板/血尽重置都已经在 `RemoveCard(myHq)` 那条链路上。
  复制一套的话，以后改血量规则就会漏掉认输这条路。
- 烈度是在**战斗结束时**消耗的，所以认输之后这一场照样算数、不会被白打。

---

## 六、枚举类型位置

所有枚举定义在 `cardBase_.cs` 文件末尾（line 1695-1948）：
- `HQ`、`CardTypes`、`UnitTraits`、`Rarity`、`Stage`、`CardState`、`Times`、`IsFriend`、`ChangeType`、`TargetType`

---

## 七、异步函数规范

- 所有涉及动画/等待的函数必须使用 `async Task`，**禁止**使用 `async void`
- `async void` 异常无法被捕获，会导致静默崩溃
- fire-and-forget 调用格式：`_ = SomeAsyncMethod();`
- 关键流程（如死亡检查 `CheckIfAnyUnitDiedAsync()`）**必须 await**，禁止 fire-and-forget

---

## 八、已知陷阱

| 陷阱 | 说明 |
|------|------|
| `IncrementLifeTime()` 被调用两次 | `OnNextTurnButtonPressed()` 中重复调用，修改回合流程时注意 |
| `PlayCardWithoutCost` 双倍执行 | 有 targetType 参数时卡效果执行两次，修改时需考虑 |
| `AttackInf` 是空桩 | 步兵攻击动画未实现 |
| `GetCardMaganer` 拼写错误 | 多处使用此方法名（少了一个'a'），新增调用时保持一致性 |
| `MouceEntered`/`MouceExited` 拼写错误 | 方法名拼写错误但 Godot 信号连接可能依赖此名称，不要轻易改名 |
| **等一个可能永远不来的事件** | 凡是「按下进入、松开退出」这类成对的事件，收尾都不能指望后一半一定到达。截图工具抢鼠标、Alt-Tab 失焦都会让 mouse-up 送不进来，状态就此挂死（卡永久停在 `caught`）。正确做法是加外部兜底：`_Notification(NotificationApplicationFocusOut)` + 「收到鼠标移动但物理左键已不在按下状态」，且兜底必须放在控制锁判定**之前**。参考 `battlefield_.CancelCurrentDrag()`、回归见 `tests/verify_combat_action_timing.py` |
| **兜底不能误伤「不是拖拽的等待态」** | 紧接上一条的反面：那条鼠标移动兜底的判据必须是「**有没有在拖**」，不能只是「`cardNowChoose` 是不是空」。`waitingForChoosingTarget`（单位卡已部署完、正等玩家再点一次目标）里左键本来就是抬起的，玩家必须移动鼠标去点目标——兜底一开火就把待选状态清成 `nil`，效果永远不结算（BUGS #59，i42/i89/i173/i6/i175/i95 全中）。新增任何「等一下再确认」的输入状态时，都要在 `CancelCurrentDrag()` 的调用条件里排除掉。回归见 `tests/verify_unit_target_choice.py` |
| **单位卡选目标是两段式的** | 指令卡是「按住拖到目标身上松手」，一步到位；**单位卡是两步**——先拖到空的支援位上松手（这一步就部署了），`currentInputState` 转 `waitingForChoosingTarget`，玩家再点一次目标才由 `ResolveTargetedCommandAsync` 执行 `source.effect`。所以 `effect` 上的 `Deployed:` 前缀在这条路上只是个标记：`Move()` 里的 `TriggerUnitEffects("Deployed", card, new List<cardBase_>())` 传的是**空目标**，跑到 `setTarget|Retreat` 会是彻底的空转，**看到它没动静不代表效果坏了**，真正执行在第 2 步 |
| 按阵营刷新行动能力 | `RefreshCardsInField(IsFriend side)` 只在**各自回合开头**刷自己那一方（敌方在 `EnemyTurnAsync` 开头、友方在 `FriendlyTurnBegin` 时点之前）。它**不是**「一次性刷全部」——写成那样，敌方回合里被效果刷进场的单位（亡计召唤等）会整回合动不了。`_Ready()` 给的是 `attackAble = 0 / moveAble = 0`，只有闪击会自行补刷 |
| `DiscardRandomly` 的阵营陷阱 | 它弃的是**效果来源卡那一方**的手牌。写在 `enemyTurn.ini` 里的行动来源卡是敌方总部，用它只会去弃敌方自己的（空）手牌，**不报任何错**。要让敌人弃玩家的牌必须用 `DiscardPlayerRandomly(n)` |
| 卡牌自身特效期间不能刷新显示顺序 | 目前只有 `flying`：它把卡的 Position / Scale / ZIndex 全接管了，`cardBase_.isUnderCardEffect` 置位期间 `RefreshAllCardDisplayOrder` 必须跳过它，否则那套「场上卡一律 ZIndex = 10」下一帧就把层级打回去，漂浮就压不住别的卡。该标记和 `shouldBeRemoved`/`isDiscarding` 一样是生命周期状态，已在 `SetCardInformation` 里归零 |
| **新增素材必须在 Godot 里导入过** | 新加的 `.wav` / `.png` 要有配套的 `.import` 文件（在 Godot 里打开一次项目就会生成）。缺了的话 `ResourceLoader.Load` 直接报 `No loader found for resource`、返回 `null` ——**配置全对也没声/没图**，只跑 Python 测试看不出来。本轮就踩到一次：`战略重心.wav` 偏偏少了 `.import`，另外 7 个都有 |
| **写 `cards/card.ini` 别用 `utf-8-sig` 写回** | 该文件**没有 BOM**，而 `Path.write_text(..., encoding="utf-8-sig")` 会**加**一个。加了之后用 `encoding="utf-8"` 读的脚本（`configparser`）会把 BOM 当成第一行内容，直接 `MissingSectionHeaderError`——一次弄红两个本来绿的测试。要改这个文件就用普通 `utf-8`，并保持 CRLF |
| **阵亡的卡会在场上停留 1 秒**（`destroyed` 但节点还在） | 见 `ProcessDeadUnitAsync` / `PlayDeathPresentationAsync`。那一拍里它**还挂在 `cardInPlaces` 和它自己的格子上**，所以任何「枚举场上的卡」的代码都要问一句「这张是不是已经死了」。判据只有 `battlefield_.CanBeSelected(card)` 一个，已在四处引用：`IsValidTarget`（指令目标筛选 / 目标计数 / 落点校验的共同入口）、攻击落点分支（**它不走 `IsValidTarget`，必须单独挡**）、`CheckCardClick`（点不中就改不到 `cardNowChoose`）、`HighlightValidTargets`（要跟着变灰，否则周围全灰它保持原色，看起来像「这个能打」）、**守护判定 `HasGuardianNeighbour`**（只判 `leftCard != null` 的话，阵亡的守护单位会在那一拍里继续保护隔壁，而 `Attack` 撞上守护判定是直接 `return` —— 伤害被静默吞掉，见 `BUGS.md` #63）。**新增枚举场上卡的功能时一律对照这条**：问一句「这张是不是已经死了 / 已经被释放了」。回归：`tests/verify_dead_unit_targeting.py`、`tests/verify_guardian_corpse.py` |
| 牌堆里的卡不在场景树上 | `Player.deck` 里的卡是「已实例化但不在场景树」的对象：改它们的属性合法，但任何走 `GetTree()` 的纯视觉动画都会空引用（`AnimateCostRoll` 已加 `if (!IsInsideTree()) return;`）。给牌堆卡加效果时先对照这条 |
| **重建资源用 `Duplicate()`，不要 `new`** | 为了躲开「多张卡共享同一个 `LabelSettings` / `StyleBox` 改一处污染全部」而重建一份时，**必须 `Duplicate()` 原对象再改**，不能 `new` —— `new` 出来的其余属性全是引擎默认值，场景里配好的外观（`outline_size` / `outline_color` / `font_color` / `line_spacing`）会被整体抹掉。卡名的「白字 + 黑描边」就是这样没的，而且只在「名字或尺寸变过」的实例上消失，同一种卡有的正常有的不正常（BUGS #67）。回归 `tests/verify_name_label_settings.py` |
| **Dispose 之后再用**（autoload 的 `_ExitTree` 尤其危险） | autoload 的 `_ExitTree` 只在**关闭游戏 / 停止调试**时触发，那一刻完全可能还有异步流程在飞。典型形状：`_ExitTree` 里 `xxx.Dispose()`，而某个 `async` 方法的 `finally` 还会 `xxx.Release()` / `xxx.Wait()` —— 抛 `ObjectDisposedException`。更麻烦的是若那条 async 是 **fire-and-forget**（`_ = FooAsync()`），异常存进没人观察的 Task，退出时才炸，从栈上完全看不出跟它有关。**收尾前先置一个标记，Dispose 之后所有用到它的分支都要看这个标记**（参考 `core_logic/GameDialogue.cs` 的 `shutdownStarted`，回归 `tests/verify_dialogue_gate_lifetime.py`，出处 `BUGS.md` #62） |
| **排查 `ObjectDisposedException` 先跑扫描器** | `python tests/scan_await_interp.py` 会把「async 方法内、await 之后、日志里插值了非基本类型」的地方列全——这是这类崩溃最常见的形状。**注意 Godot 的托管字段读取（`card.id` / `getState()`）在对象已释放时照样正常**，只有走原生指针的（`$"{card}"`、`IsInsideTree()`、`GetTree()`）才抛，所以别用状态判据去拦 |
| **跨 `await` 持有的引用必须用 `IsInstanceValid` 重新确认** | Godot 对象在 await 期间可能被整个释放（玩家中途「保存并退出」/「认输」都会 `ChangeScene`，卡片是 `battlefield_` 的直接子节点，跟着一起没）。此后任何走**原生指针**的操作都抛 `ObjectDisposedException`：`$"{card}"` 插值、`IsInsideTree()`、`GetTree()`。**而纯托管字段读取照样正常**——`card != null`、`card.getState()`、`card.id` 在已释放的卡上都不报错，所以状态判据拦不住。唯一安全的判据是 `GodotObject.IsInstanceValid`（它自己对已释放对象也不抛）。**确认语句要放在最后一个 `await` 之后**：放在 await 之前等于没放，快照里的卡正是死在那个 await 期间的。判据集中在 `battlefield_.CanBeSelected`，回归见 `tests/verify_card_reference_lifetime.py`，出处 `BUGS.md` #60 |
| 输入事件漏校验 `ButtonIndex` | `_Input` 处理 `InputEventMouseButton` 时，「按下」与「抬起」是两个**兄弟分支**，任一分支的 `Pressed` 判断漏掉 `ButtonIndex == MouseButton.Left`，右键就会完整走进左键流程。战斗拖拽中后果尤其严重：`currentInputState` 被冲成 `nil` 后卡牌永久停在 `caught`，而 `RefreshMyHand()` 对拖拽中的卡 `continue` 跳过、不再归位，表现为**卡牌卡在场上**，且全部手牌悬停同时失效。正确写法参考 `Store.cs`、`MulliganScreen.cs`、`ChooseSomeCard.cs`；回归测试见 `tests/verify_drag_right_click.py` |
| **`using` 覆盖不了「挂死」——别自己写 `await ToSignal(GetTree(), …)`** | `using var guard = xxxScoped();` 只保证「正常返回」和「抛异常」两种结局会收尾。**方法卡在一个永不返回的 `await` 上时，`Dispose` 同样永远不执行**。最典型的形状就是 `await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame)`：节点被摘出场景树（`ResourceManager.ReleaseEmptyCard` 的第一步就是 `RemoveChild`，`Dead()`/`RemoveCard`/`ShowCardChoice` 都会走到）之后 `GetTree()` 返回 **null**，`ToSignal(null, …)` 的 awaiter **永不完成**（日志原样：`Parameter "data.tree" is null.` → `Parameter "p_source" is null.`）。死亡检查的闸门就是这样被永久关死的——`MoveToPosition` 挂在 `AddCardToPlace`/`Move`/`Attack` 中间，那三个方法各持一个 `DeathCheckGuard`（BUGS #69）。**等一帧一律走 `AsyncWait.WaitFrameAsync(node)`**，它先判 `IsInstanceValid` 再判 `IsInsideTree()`（顺序不能反——`IsInsideTree()` 走原生指针，对已释放对象会抛，必须让前者先短路），不在树上就立刻返回；卡自己的「能不能播视觉动画」判据是 `cardBase_.CanAnimate()`。全项目**不允许**再出现 `await ToSignal(GetTree(), …)` 的等帧写法，由 `tests/verify_death_gate_hang.py` 扫源码钉住；真跑的行为回归是 `tests/DeathGateHangTest.cs` |
| **守卫要真的拦住，只打日志的守卫等于没有** | `AddCardToHand` 曾经这样写：`if (card.isHq == HQ.hq) { GD.Print("总部不该进手牌..."); }` —— **只喊一声就往下走**，紧接着 `card.setState(CardState.inHand)`。于是总部成了「手牌卡」，`IsDeadPlacedUnit` 要求 `state == placed`，**从此永远不进死亡检查**：血掉到 -4 也不死，而它人还好端端杵在支援阵线上、别的单位死亡一切正常（BUGS #70）。**留痕和拦截是两件事，写了 `if` 就一定要想清楚里面是 `print` 还是 `return`**；项目里这类「XX 不该出现在 YY」的判断一共有四处（`RetreatUnit`、`DiscardRandomly`、`_Input` 拖拽、`ShuffleIntoDeck`），现在四处都是真拦截 |
| **总部的阵亡判定不看 `state`** | `IsDeadPlacedUnit` 对总部走单独一条：只要能进 `cardInPlaces`、血 ≤ 0，就必须死（只排除已在走死亡流程的 `destroyed`）。理由是项目自己的不变量「总部只待在支援阵线上」——它没有「进手牌/进牌堆」这种正常去向，所以 `state` 对总部没有判别力，反而成了单点故障：被哪条路径改坏一次，**总部就永远死不掉，而且没有任何日志**。**普通单位必须仍旧要求 `state == placed`**：手牌也在 `cardInPlaces` 里（`AddCardToHand` 会调 `AddToBattleField`），松掉这条会把牌堆/手牌里的卡凭空杀掉。回归 `tests/HqDeathTest.cs`（甲基线 / 乙状态被改坏仍须死 / 丙手牌不许误杀） |
| **症状类的修复要留兜底，不能只堵已知的那一个口** | 接上一条的反面。挂死点不止一处（BUGS #61 是同族），逐个封堵永远会漏，而漏一个，玩家看到的还是同一句话（「总部死不掉」）。凡是「某个内部状态卡住 → 玩家看到某个永久性异常」的形状，除了治好已知成因，**还要有一道带超时的看门狗把症状封顶**：`ReleaseDeathCheckGateIfStuck()` 在闸门连续关闭超过 `DeathCheckGateStuckSeconds` 秒时强制开闸，并把「是谁关的、关了多久」打进日志（`PauseDeathCheck` 的 `reason` 由 `PauseDeathCheckScoped()` 的 `[CallerMemberName]` 自动填，调用点不用改）。阈值必须是**命名常量**，且要有「边界以下不许触发」的测试（`tests/DeathGateHangTest.cs` 丙段：只关 1 秒不强行开闸）——只验「超时会开」的话，一个无条件开闸的实现也能过 |

---

## 九、Git 规范

- 每次需求完成后进行一次 git 提交推送
- 严禁修改 `.gitignore` 中的文件
- 提交前检查 `git status` 和 `git diff`
- 远端为 `origin`（`tertledove39/slay-the-kard`），当前工作分支为 `rebuild`
- `tests/__pycache__/*.pyc` 已被跟踪（11 个），新跑测试产生的 `.pyc` 会以未跟踪状态出现。不要为了把它们一并提交而修改 `.gitignore`
