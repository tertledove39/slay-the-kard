# 配置项文档

## 卡牌配置

### cards/card.ini
定义所有卡牌的数据。每个节是一个卡牌。

**卡牌字段说明：**
| 字段 | 说明 | 示例 |
|------|------|------|
| price | 费用 | 1 |
| attack | 攻击力 | 2 |
| defense | 防御力 | 2 |
| icon | 卡牌图片路径 | res://cards/德国步兵.png |
| name | 卡牌名称 | 德国步兵 |
| rarity | 稀有度：Common/Rare/Epic/Legendary/Unobtainable | Unobtainable |
| cardType | 类型：Infantry/Tank/Plane/Bomber/Artillery/Command | Infantry |
| description | 效果描述文字 | 德国国防军标准步兵 |
| effect | 效果脚本 | Deployed:... |
| isHq | 是否总部：0=普通卡,1=总部 | 1 |
| targetType | 目标类型 | NOTarget |
| traits | 特性（逗号分隔） | HeavyArmor,Guardian |
| playEffect | 打出时播放的视觉效果短名称，可省略 | deploy_flash |
| attackEffect | 攻击时播放的视觉效果短名称，可省略 | bullet |

**卡图规范**：设计尺寸 `178×108`（卡牌 180×240，美术区在 `cardbase.tscn` 的 `icon` 节点里，`(1,39)-(179,147)`，`stretch_mode = 0` 拉伸填满）。可以放更高分辨率（如 356×216 / 712×432），只要保持 **178:108** 比例；**四周不要留透明边**——PNG 的透明边会透出卡底，看起来像一道边框。2026-11-14 已裁掉 8 张卡图的透明边，原图备份在工程外的 `easikard_debug_cardart_backup_20261114/`。

`playEffect`和`attackEffect`由`EffectRegistry`解析。字段缺失、值为空或名称未注册时不播放视觉效果（未注册的名字会打一行日志，否则「拼错了」会表现成「打了没特效」，很难查）。

**这两个字段都可以写多个特效**，用英文逗号分隔（与`traits`的多值写法一致），例如`attackEffect = bullet,smoke`。多个特效**各自独立开跑、互不等待**，总时长等于最长的那个而不是相加。

> 需要「一个特效演到一半再插另一个」的编排（比如飞掠途中投弹）**拼不出来**——拼接写法只能做到一个演完接一个。那种节奏得由一个特效自己掌握，即下面的 `airstrike`。

已注册的特效：

| 名称 | 场景 | 说明 |
|------|------|------|
| `bullet` | `effects/bullet_effect.tscn` | 从攻击者向目标打出一串子弹，固定 10 发（`ProjectileFlightSeconds = 0.3`） |
| `bombing` | `effects/bombing_effect.tscn` | 航弹，**弹数 = 攻击力**（场景里 `ProjectileCount = 0` 表示用调用方给的数量）；`ProjectileFlightSeconds = 1.5`，比子弹慢得多才有投弹感；**不发声**（名字不带参数 → 命中音那条路根本不会建，不是靠配置关掉的） |
| — | `bin/bomb.tscn` | 航弹弹体。`Sprite2D` 的 `scale` 定大小（净尺寸 = 根 `scale` × 它，当前 `3 × 1.2 = 3.6`）；`FlightEase = 0` 定飞行曲线 |
| `TankAttack` | `effects/tank_attack_effect.tscn` | **坦克与火炮**打的那一发炮弹：固定 1 发、`ProjectileFlightSeconds = 0.25`（**比子弹的 0.3 还快**），**炮口与落点各冒一个小烟**（`MuzzleEffect` / `ImpactEffect` = `smoke_small`），**飞抵目标时响一声命中音**。命中音的槽位写在**参数**里：`TankAttack(artillery_large_impact)` |
| — | `bin/tank_shell.tscn` | 坦克炮弹弹体，用 `assest/tank_projetile.png`。`Sprite2D` 的 `scale` 定大小（原图只有 3×9，所以倍数比航弹大得多）；根节点的 `modulate` **与 `bin/bullet.tscn` 逐字相同**——战场开着 glow，把它抬到远大于 1 就能让贴图进入 HDR 起 bloom，也就是「像子弹一样发光」 |
| `smoke` | `effects/smoke_effect.tscn` | 在指定位置冒一下烟（阵亡用） |
| `smoke_small` | `effects/smoke_small_effect.tscn` | **同一个 `SmokeEffect` 脚本、同一张贴图**，只把 `SizeScale` 调小 —— 坦克炮的炮口烟与落点烟用它。所以这**不是第二套实现，是一个 Export 值**（与 `bullet`/`bombing`/`TankAttack` 同一套路） |
| `flying` | `effects/flying_effect.tscn` | 让**触发它的那张卡**升起（`RiseDuration`，只移动位置 + 轻微放大）-> 原地悬停 `SwaySecondsPerCycle × SwayCycles` 秒 -> 落回（`LandDuration`，连角度一起还原），期间抬高层级压住其他卡；音效取 `[sfx] flyby`。**全程不转角度**（`SwayDegrees` 默认 0 = 完全静止悬停；调大才在卡自己的原始角度上左右摆） |
| `airstrike` | `effects/air_strike_effect.tscn` | **空袭 = 飞掠 + 投弹**：**刚开始起飞就把航弹扔出去** -> 悬停（`SwaySecondsPerCycle = 0.5`，比 `flying` 那个短一半）-> 降落。投的是 `bombing` 子特效，所以弹数仍是攻击力；`StrikeEffectName` 留空则退化成纯飞掠。**轰炸机的兵种默认** |
| `strafe` | `effects/strafe_effect.tscn` | **扫射 = 飞掠 + 打枪**：与 `airstrike` **是同一个脚本、同一套节奏**，只把 `StrikeEffectName` 换成 `bullet`（起飞即打出 10 发子弹）。**战斗机的兵种默认** |
| `sfx` | `effects/sound_effect.tscn` | **只放一段音效**，不画任何东西。放什么由**特效名的参数**指定：`playEffect = sfx(严冬)`。所以全项目共用这一个场景，卡牌语音不必一音效一场景 |

`bullet`、`bombing`、`TankAttack`**三个场景共用 `BulletEffect` 脚本**，差别只在场景 Export 出去的「弹体场景 / 弹数 / 飞行时长」，以及**名字带不带参数**——生成、随机错开、回池那套逻辑不写第二遍。

**弹体的飞行曲线**在 `bin/Bullet.cs` 的 `FlightEase`（`Tween.EaseType`）：

| 场景 | `FlightEase` | 观感 |
|------|--------------|------|
| `bin/bullet.tscn` | 不写（吃默认 `InOut`） | 起步慢、中间快、**收尾减速**——机枪原来的样子，没动 |
| `bin/bomb.tscn` | `0`（`In`） | **一直加速、不减速**；`In` 的最快点正好是 tween 结束那一刻，而隐藏就挂在那一刻，所以表现是「到最快时直接消失」 |

`airstrike`与`strafe`是**同一个脚本、两个场景**：`AirStrikeEffect : FlyingEffect`，只覆写 `DuringRiseAsync`（= 起飞时打什么），升起/悬停/降落/还原/音效全部沿用父类。两者**唯一的差别**是 Export 出去的 `StrikeEffectName`（`bombing` / `bullet`）——所以再加「飞起来干别的」（火箭弹等）也只是再加一个场景，**不必写第二个类**。

**特效的对应关系**：

| 想要的节奏 | 写法 |
|---|---|
| 只有飞掠 | `attackEffect = flying` |
| 飞掠与投弹同时开跑（两段各自跑一遍，不夹在中间） | `attackEffect = flying,bombing` |
| 起飞即投弹 -> 悬停 -> 降落 | `attackEffect = airstrike` |
| 起飞即打枪 -> 悬停 -> 降落 | `attackEffect = strafe` |

单位当前攻击力为0时，主动攻击、普通反击和伏击均不会播放`attackEffect`。攻击力大于0但伤害被重甲或免疫修正为0时仍会播放。

#### 没写 `attackEffect` 时的**兵种默认**

「哪个兵种默认打什么」只写在 `battlefield_.DefaultAttackEffect` 一处。**13 张飞机卡与
28 张坦克/火炮卡一个 `attackEffect` 都不用写**，新加的同类卡也自动有：

| 兵种 | 默认 | 表现 | 常量 |
|------|------|------|------|
| 战斗机 `Plane` | `strafe` | 起飞即**扫射**（10 发子弹）→ 悬停 → 降落 | `PlaneStrikeEffect` |
| 轰炸机 `Bomber` | `airstrike` | 起飞即**投弹**（弹数 = 攻击力）→ 悬停 → 降落 | `BomberStrikeEffect` |
| 坦克 `Tank` / 火炮 `Artillery` | `TankAttack(命中音槽位)` | 打一发炮弹（炮口/落点各一小股烟） | `TankAttackName` |
| 步兵 / 指令 / 总部 | **无**（`null`，不播特效） | — | — |

> 卡上写了就以卡为准。目前**只有喀秋莎**写了（`bullet,sfx(katyusha_fire)`，火箭炮组合）。

**这两条默认与开火声是绑在一起调的**——`strafe` **不在** `NoFiringSoundNames` 里
（它打的就是子弹，那声机枪正是要的），`airstrike` **在**名单里（炸弹配机枪是串味）。
改默认动画时**记得连 `EffectRegistry.NoFiringSoundNames` 一起看**，
`tests/verify_attack_effects.py` 的第 ④b 节把这两条联动钉住了。

#### 特效名可以带参数：`名字(参数)`

单个特效名后面可以跟一对括号写参数，例如`playEffect = sfx(严冬)`。参数经`Effect.Configure(argument)`交给特效；不需要参数的特效忽略即可。名字不带括号时参数是`null`。

- 拆分用`SplitEffectString`（**括号与引号感知**），所以参数里出现逗号也不会被拆坏——朴素的`Split(',')`做不到。
- 解析在`EffectRegistry.ParseName`，它和`Create`放在一起是因为**特效名的格式本来就是注册表定的**。
- 调用顺序是`AddChild` → `Configure` → `PrepareForUse`：先让节点进树（`_Ready` 跑完、子节点就绪），参数里才可能安全地`GetNode`。

用得上它的目前有两个：

| 特效 | 参数是什么 | 例子 |
|------|-----------|------|
| `sfx` | 要放哪个 `[sfx]` 槽位 | `playEffect = sfx(严冬)` |
| `TankAttack` | **命中音**的 `[sfx]` 槽位 | `attackEffect = TankAttack(artillery_large_impact)` |

> `TankAttack` 的槽位为什么走参数而不是场景 Export：**口径取决于攻击者**（火炮按身材分三档、
> 坦克不分档），而特效自己不知道是谁打的。由 `battlefield_` 算好了传进去，场景就不必为每个口径各做一份。
> 名字不带括号时（`attackEffect = TankAttack`）只是**没有命中音**，炮弹照打。

#### 卡牌语音

打出一张卡时喊一声，走的就是上面那套：`cards/card.ini`写`playEffect = sfx(槽位名)`，音频文件配在`configs/music.ini`的`[sfx]`段。

| 卡 | 槽位 | 音频 |
|----|------|------|
| 喀秋莎 | `katyusha_into_pos`（`playEffect`，进场+移动） / `katyusha_fire`（`attackEffect`，攻击） | `assest/AU_Rocket_Art_Katyusha_IntoPos_01.wav` / `..._fire_02.wav` |
| 冬季攻势 | `严冬` | `assest/严冬.wav` |
| 战略重心 | `战略重心` | `assest/战略重心.wav` |
| 五年计划 | `红色旗帜` | `assest/红色旗帜.wav` |
| 塔曼斯卡亚 | `嘿` | `assest/嘿.wav` |
| 方面军 | `阿嘿` | `assest/阿嘿.wav` |
| 朱可夫 | `朱可夫` | `assest/朱可夫.wav` |
| 拖拉机厂 | `拉伸` | `assest/拉伸.wav` |
| 预备役 | `预备役` | `assest/预备役.wav` |
| 美国军事研发 / 苏联军事研发 / 皇家研发 | `research_1` | `assest/MACHINE_Air_Compressor_100L_5_5HP_Stop_stereo.wav` |
| 扩展美国研发 / 扩展军事研发 / 扩展皇家研发 | `research_2` | `assest/TOOL_Wrench_Long_RR1_stereo.wav` |
| 高级美国研发 / 高级苏联研发 / 高级皇家研发 | `research_3` | `assest/TOOL_Wrench_Long_RR2_stereo.wav` |
| 斯大林管风琴（含衍生卡 `makeKatyusha`） | `stalins_organ` | `assest/AU_StalinsOrgan_03.wav` |
| 曼哈顿计划（含衍生卡 `makeManhattan`） | `manhattan` | `assest/AU_Order_ManhattanProj_02.wav` |

**研发卡三档怎么对上的**：素材是按**档位**给的（空压机 / 棘轮 R1 / 棘轮 R2），不是按国家，
所以**三家共用同一条槽位**。而「初级 / 2 级 / 3 级」在卡名里看不出来（三家叫法还不一样），
唯一统一的判据是**卡面 `price`**：

| 档 | `price` | 卡名前缀 | 槽位 |
|----|---------|---------|------|
| 初级 | 3 | （无） | `research_1` |
| 2 级 | 6 | 扩展 | `research_2` |
| 3 级 | 9 | 高级 | `research_3` |

`tests/verify_card_voice.py` 按这张表**反查**每一张卡：填错档会直接红
（卡名看不出档位，这是唯一能机器校验的判据）。

> `makeKatyusha` / `makeManhattan` 是 cost 0 的衍生卡（由 `Choose(...)` 或
> `AddToHand(...)` 生成），显示名与本体**完全相同**，所以给它们配同一个槽位——
> 否则同一张卡从两条路进手牌，打出来会响两声不一样的。

#### 没写 `playEffect` 时的兜底

**所有「卡进场」的路径都汇聚到 `battlefield_.PlayCardEffect`**，兜底就只写在那里一处：

| 卡的兵种 | 没写 `playEffect` 时 | 常量 |
|----------|---------------------|------|
| 指令卡 `Command` | 一声「咚」（`[sfx]` 的 `咚` = `assest/咚.wav`） | `DefaultCommandPlayEffect` |
| 步兵 `Infantry` | 按身材选一档 `infantry_{档}` | `InfantryVoicePrefix` |
| 坦克 `Tank` / 火炮 `Artillery` | 按身材选一档 `tank_{档}` | `TankVoicePrefix` |
| 飞机 `Plane` / 轰炸机 `Bomber` | 不分档；**部署与移动各一条**：`plane_deploy` / `plane_flyby` | `PlaneFallbackEffect` |
| 总部（`isHq = 1`） | **什么都不播** | — |

**卡上写了 `playEffect` 就一律以卡为准**，兜底不生效（那 8 张带语音的指令卡就是这样）。

**三档进场音**（`attack + defence`）：

| 档 | `attack + defence` | 步兵槽位 | 坦克/火炮槽位 | 素材 |
|----|--------------------|----------|---------------|------|
| 小 | ≤ 4（`DeploySoundSmallMax`） | `infantry_small` | `tank_small` | `AU_infantry_small_move_03` / `Tank_Light_Move_Fx` |
| 中 | 5 ~ 8（`DeploySoundMediumMax`） | `infantry_medium` | `tank_medium` | `AU_Infantry_medium_Move_04` / `Tank_Medium_Move_Fx` |
| 大 | ≥ 9 | `infantry_large` | `tank_large` | `AU_Infantry_Large_Move_02` / `Tank_Heavy_Move_Fx` |

槽位名是 `{前缀}_{档位}` **拼出来的**，所以加一个兵种只要加一个前缀常量 + `[sfx]` 三条，
判定逻辑一行都不用改。（坦克素材自己叫 Light/Medium/Heavy，槽位统一叫 small/medium/large。）

#### 单位「移动」时的音

入场走上面的兜底，**在场上挪位置**（支援阵线 → 前线）另在 `Move()` 的移动分支里调
`PlayMoveEffect(card)`。一次移动**只响一声**：

1. **卡上写了 `playEffect` 就用它**——喀秋莎的「进入阵地」就是这么配的
   （`playEffect = sfx(katyusha_into_pos)`），**进场与移动共用同一行配置**；
2. 没写的话走 `PlaneFallbackEffect(card, forDeploy: false)`：飞机放 `plane_flyby`
   （与它部署时的 `plane_deploy` **不是同一条**）；
3. 其余不播。

**飞机的「部署 / 移动 → 槽位」只写在 `PlaneFallbackEffect` 一处**
（部署走 `DeployMoveEffect`、移动走 `PlayMoveEffect`，两个调用点共用同一张表）：

| | 部署（`forDeploy: true`） | 在场上挪位置（`false`） |
|---|---|---|
| 战斗机 `Plane` | `plane_deploy` | `plane_flyby` |
| 轰炸机 `Bomber` | `plane_deploy` | `plane_flyby` |
| 其它兵种 | 不播 | 不播 |

**两种飞机行为完全一样**，所以槽位按**时机**命名而不是按兵种——
槽位名与素材文件名一一对应（`AU_depl_Fighter_*` → `plane_deploy`、
`AU_Flyby_Fighter_small_v2_*` → `plane_flyby`）。每条写多个文件 = **每次随机抽一条**，
「同类型随机播放」靠 `[sfx]` 段本来的机制，代码里没有抽签逻辑。

两条路互斥：入场走 `Move()` 的部署分支 / `AddCardToPlace()`，移动走同函数的 else 分支，
不会连响两声。（指令卡的 `playEffect` 不会走到这里——指令卡不上场。）

- 取的是**进场那一刻的当前值**（= 卡面值）：`PlayCardEffect` 排在 `Deployed` / `BeingAddedToField` **之前**，「部署时 +1/+1」那类还没结算。
- **两条进场路径都覆盖，且不会重复播**：从手牌拖上场走 `Move()`（`isDeployedFromHand`，同时触发 `Deployed`）；效果刷进场走 `AddCardToPlace()`（同时触发 `BeingAddedToField`）。在场上挪位置的单位两条都不满足。
- **双方都播**（敌我进场都响）。
- 总部虽然 `cardType` 也是 `Infantry`，但按 `isHq` 排除掉了（否则开局摆总部也会响一声）。

**为什么做成兜底而不是逐卡写**：86 张指令卡、46 张步兵卡，逐卡写就是同一个值抄上百遍（规范 E），而且以后每加一张卡都要记得补——漏了就静默没声。音效文件本身仍只配在 `[sfx]` 段一处。

**加一句新语音只要两步**：`[sfx]` 段写一行、卡上写 `playEffect = sfx(名字)`。不用新建场景、不用改注册表。

#### 抽卡音（`draw`）

卡牌从牌堆被抽走时放 `[sfx]` 的 `draw` 槽位。该槽位写了 **5 条变体**（`Draw_One_A`~`E`），
逗号分隔——`[sfx]` 段本来就是「**逗号分隔、每次随机抽一条**」，所以变化感由现成机制提供，
代码里没有任何抽签逻辑。

**挂载点在 `battlefield_.PlayDrawSound()`**，由 `Player` 的四条抽牌实现各调一次：
`DrawCard()`、`DrawCardsWithName()`、`DrawCardsWithType()`、`DrawUnitCards()`。

> **以后新加抽牌方式时记得也调 `PlayDrawSound()`**，否则那一种抽法会静默没声。
> 那四条实现的下半截看着一样、其实有微妙差异（爆牌那条一个走 `CardDiscardAndRemove`、
> 三个走 `DiscardCard + RemoveCard`），所以**没有合并**——合并是行为改动，不在加一声音的范围内。
> `tests/verify_card_voice.py` 守着：每一处「从牌堆取牌」的后面都跟着抽卡音。

两个静默失败的坑（都不报错、只是没声），`tests/verify_card_voice.py` 都守着：

- **槽位名拼错**：交叉核对「卡里写的槽位」必须在 `[sfx]` 段里存在。
- **素材没被 Godot 导入**：新增的 `.wav` 必须有配套的 `.wav.import`（在 Godot 里打开一次项目就会生成）。缺了的话 `ResourceLoader` 直接取不到，配置全对也没声。

#### 通用开火声与`NoFiringSoundNames`

每次攻击都会放一声通用的开火声（`battleField.tscn` 的`battleSound`，资源就是`机枪_低.wav`）。**有一部分特效不放这一声**，名单在`EffectRegistry.NoFiringSoundNames`，通过`EffectRegistry.ReplacesFiringSound(attackEffect)`查询，调用点在`battlefield_.cs`的`Attack()`里、`PlayBattleSound(1)`那一行。

| 特效 | 放不放开火声 | 为什么 |
|------|--------------|--------|
| `flying` / `airstrike` | **不放** | 飞机掠过然后**扔炸弹**。炸弹配机枪「哒哒」是串味 |
| **`sfx`** | **不放** | **攻击特效里自己带了音效**（如喀秋莎 `bullet,sfx(katyusha_fire)`）。已经指定了放什么，就不该再叠一层通用开火声 |
| `strafe` | **放** | 飞机掠过然后**打枪**。打的就是子弹，那声机枪正是它要的 |

> 判定时**必须先把 `名字(参数)` 里的参数拆掉**再查名单——名单里存的是特效名（`sfx`），
> 而卡上写的是 `sfx(katyusha_fire)`。拿整串去查会永远匹配不上（曾经就是这么漏的，
> 见 `BUGS.md` #56）。

**判断依据是「打出来的东西和机枪声搭不搭」，不是「有没有自己的音效」**——所以这张表按**结果**命名（`NoFiringSoundNames`），而不是按原因命名。`strafe` 自带飞掠声，照样要那声机枪；曾经叫过`SelfVoicedNames`（自带音效的特效名），那个说法在`strafe`出现后就不成立了。

- 判定按**攻击者**的`attackEffect`走，不看防守方。
- 判定放在注册表而不是卡上或`CardTypes.Bomber`上：写到卡上、或按兵种判，都会让同一个特效配在不同卡上行为不一致。
- 判定读的是`ResolveAttackEffect(from)`**解析后**的串，不是卡上的原文——坦克/火炮卡上根本没写`attackEffect`（吃默认），读原文会拿到空串，于是又叠一层机枪声。

#### 坦克与火炮的炮声（**开火**一声 + **命中**一声）

坦克和火炮**没写 `attackEffect` 时默认用 `TankAttack`**（`TankAttackName`），打一发炮弹。
除了通用的开火声那一套，它们还各有一声**按口径分档**的炮声，而且**分两个时刻**：

| 时机 | 谁放 | 槽位 |
|------|------|------|
| 炮弹**出膛**那一刻（`Attack()` 里） | `battlefield_.TankCannonSoundEffect()` | 见下表 |
| 炮弹**飞抵目标**之后（`BulletEffect.PlayAndReleaseBullet` 里） | 特效自己，槽位来自**特效名的参数** | 见下表 |

**视觉上两端也各有一小股烟**，同样分两个时刻、同样默认关闭：

| 时机 | 谁放 | 怎么配 |
|------|------|--------|
| 生成弹体**之前**（与第一发同时出） | `BulletEffect.Play` 开头的 `PlayChildEffectAsync(MuzzleEffect, { positions[0] })` | `tank_attack_effect.tscn` 里 `MuzzleEffect = "smoke_small"` |
| **全部弹体飞抵之后**（`await Task.WhenAll(tasks);` 的下一行） | 同上的 `ImpactEffect`，位置取 `positions[^1]` | 同上 `ImpactEffect = "smoke_small"` |

- 两个都是**特效名**（可以带参数），**留空 = 不冒**——`bullet` / `bombing` 都没填，
  所以它们两端一直是干净的。这与命中音是同一套「**默认关闭、按需开**」的思路。
- `PlayChildEffectAsync` 是 `Effect` 基类上的**共用实现**（取 → 进树 → 传参 → 播 → 还），
  `AirStrikeEffect` 的子特效也走它——所以「播一个子特效」全项目只有一份代码。
- 落点烟只冒**一次**（不是每发各冒一个）：`bombing` 有攻击力那么多发，逐个冒会糊成一片。

| 兵种 | 开火音（`_fire`） | 命中音（`_impact`） |
|------|------------------|---------------------|
| **坦克** | 只有 **medium / large** 两套素材，**小的也归 `tank_cannon_medium`**（需求方指定） | 不分档：`tank_cannon_impact` |
| **火炮** | 三档齐全：`artillery_{小\|中\|大}_fire` | 三档齐全：`artillery_{小\|中\|大}_impact` |

档位判据是 `SizeTier(card)`（`attack + defence`，边界见上面的三档进场音表），
**进场音、开火音、命中音三处共用同一个判据**，边界只写一遍。

- 每档都是**多条素材、逗号分隔、每次随机抽一条**——与 `dead` / `draw` 同一套机制，代码里没有抽签逻辑。
- 喀秋莎写了自己的 `attackEffect = bullet,sfx(katyusha_fire)`，**既不走坦克炮也吃不到这两声**（它有专属的火箭炮音）。
- 火炮**不分档的例外一个都没有**；坦克的例外只有「小档并入中档」这一条。
- 改这张表之前先想清楚上面那条依据。`tests/verify_attack_effects.py`守着两件事：表里每个名字对应的场景**确实挂了`AudioStreamPlayer`**（防止表变成假话），以及**`strafe`必须不在表里**（"顺手统一一下"加进去会立刻红）。

### cards/enemyTurn.ini
定义敌方关卡预设的回合行动脚本。

每个section必须在标题下配置`name`，作为任务选择界面的战斗显示名称。`name`是元数据，不会进入敌人行动队列；缺失时运行时记录错误并回退显示section ID。

**行动格式：**
- `tN=行动` - 第N回合执行的行动
- `everyNt=行动` - 每N回合执行的行动
- `ADD:行动` - 成长型包装指令，将行动添加到永久队列（注册当回合及之后每回合执行）
- `default=行动` - 无特定行动时的默认行动
- `battleStart=效果` - **关卡开局效果**，战斗开始时结算一次。它**不进行动队列**，因此不会作为一条「敌方意图」显示在左侧面板上；效果来源卡固定为敌方总部，条件直接用通用的 `if(...)跳转` 写，可用的 `&hp` 是战役血量（世界地图心形图标后面那个数）。不写这个键的关卡就是没有开局效果，行为与从前一致

```
battleStart=myHq|heal(&hp*10)[icon=heal,description=开局:每有1条命,友方总部额外获得10点防御力]
```
详见 `docs/LOGIC.md` 的「关卡的『开局效果』`battleStart=`」。

**行动字符串末尾可附加属性元数据（与card.ini的effect相同格式）：**
```
t1=addToEnemySupportLine(de_tiger)[icon=boss,description=部署虎式重坦]
```
- `icon=` - 意图面板中显示的图标名（对应 `res://assest/{icon}.png`）
- 敌人意图当前支持`boss`、`normalUnit`、`bigUnit`、`heal`、`damage`、`upgrade`，名称区分大小写；缺失或未知名称回退为`boss`。
- `description=` - 意图面板中显示的人话描述
- 元数据由 `StripBracketsOutsideQuotes` 自动剥离，不影响执行
- 每个敌方预设必须配置且仅配置一个固定`tN=ADD:`成长行动；禁止与`everyNt`组合，避免重复注册和叠加失控

### bin/AreaPool.ini
定义区域任务池，按 `[area1]`～`[area7]` 分区。敌人值对应 `enemyTurn.ini` section，事件值使用 `event:事件ID`。每个区域按钮对应一个分区，段名必须与 `bin/worldMap.tscn` 中的区域按钮节点名一致。

`areaTimes` 是该区域的**战斗烈度**：进入区域时任务选择面板显示该值，每完成一场战斗或一个事件减 1，归零时解锁下一区域。缺失时使用默认值 3（`Area.DefaultAreaTimes`）；非正整数会被记录错误并回退默认值。该键是区域元数据，不会被当作可抽取任务。

`boss` 指定该区域的**终局战斗**，值为 `enemyTurn.ini` 的 section 名（如 `boss=Kalinin`），每区域至多一个：

- 烈度**不为 1** 时，boss 不参与抽取，玩家抽不到它；
- 烈度**为 1** 时，任务面板只提供这一场，玩家没有别的选择。

该键同样是区域元数据，不进入可抽取条目列表；boss 是否已写在 `enemyN` 里都可以，两种写法结果一致。规则的唯一实现在 `bin/MissionDrawer.cs`。

抽取组成固定为 **2 战斗 + 1 事件**（`MissionDrawer.BattleCount` / `EventCount`），可选项不足 3 个时用剩余战斗补位，因此事件永远不超过 1 个。**补位只用战斗**，所以只有事件、没有战斗的区域每次只出 1 个按钮。

### 区域内容分配

区域按地理位置命名、按历史时序推进，`entryN` 的事件按各自的历史时点归入对应区域：

| 区域 | 城市 | 时期 | 战斗 `enemyN` | boss | 事件数 |
|------|------|------|--------------|------|--------|
| area1 | 莫斯科 | 1941 秋 – 1942 初 | 3 | Bryansk | 14 |
| area2 | 斯大林格勒 | 1942 夏 – 1943 初 | 5 | RedOctober | 10 |
| area3 | 斯摩棱斯克 | 1943 秋 | **0（待补）** | — | 6 |
| area4 | 哈尔科夫 | 1943 春 | 7 | KharkovMarch | 6 |
| area5 | 库尔斯克 | 1943 夏 | 7 | KharkovAugust | 5 |
| area6 | 明斯克 | 1944 夏 | **0（待补）** | — | 6 |
| area7 | 柏林 | 1945 春 | 1 | — | 5 |

**boss 按约定不写进 `enemyN`**（`MissionDrawer` 在烈度为 1 时单独提供它），因此上表的「战斗」列不含 boss。
`tests/verify_campaign_content.py` 的「孤立内容」提示把 `enemyN` 与 `boss` 一并算作可达引用——早先只算 `enemyN`，
会把 `Bryansk` / `RedOctober` 这类 boss 误报成「游戏内不可达」。

**area3 与 area6 目前只有事件、没有战斗**（`enemyTurn.ini` 里已有对应的 `name` 骨架，行动脚本待补），
这两个区域进任务面板时只会出 1 个按钮（见上一节「补位只用战斗」）。

> **待处理**：`AreaPool.ini` 头注释把 area3 标为「斯摩棱斯克(1943 秋)」、area4 标为「哈尔科夫(1943 春)」，
> 但哈尔科夫战役在 1943 年 2–3 月、斯摩棱斯克进攻战役在 8–10 月，**时序是倒的**。要么对调 area3/area4，
> 要么订正年代标注。本表按现状（文件实际配置）如实记录，未擅自改动。

同一事件可出现在多个区域（`event.ini` 共 25 个事件均已分配，无遗漏、无重复引用）。全程性事件跨越多个区域：`strange_command`（1941–42 通信混乱）、`tank_crew_replacement`（1941–42 乘员补充）、`deep_battle_doctrine`（纵深作战条令）、`guards_title`（近卫称号）、`snowstorm`（冬季）。专属时点的事件只归一个区域，如 `citadel_intelligence`(1943 春 → 库尔斯克)、`maskirovka_bagration`(1944 夏 → 明斯克)、`reichstag_banner`(1945 → 柏林)、`order_227` 与 `operation_uranus`(1942 → 斯大林格勒)。

同一事件可出现在多个区域（`event.ini` 共 25 个事件均已分配，无遗漏、无重复引用）。全程性事件跨越多个区域：`strange_command`（1941–42 通信混乱）、`tank_crew_replacement`（1941–42 乘员补充）、`deep_battle_doctrine`（纵深作战条令）、`guards_title`（近卫称号）、`snowstorm`（冬季）。专属时点的事件只归一个区域，如 `citadel_intelligence`(1943 春 → 库尔斯克)、`maskirovka_bagration`(1944 夏 → 明斯克)、`reichstag_banner`(1945 → 柏林)、`order_227` 与 `operation_uranus`(1942 → 斯大林格勒)。

### bin/event.ini
定义50个历史背景事件。每个事件包含2至3个选项，效果支持 `none`、`materialPoints(n)`、`hp(n)`、`replaceCard(id)` 和 `replaceRandomCard(id)`，多个效果使用逗号连接。

**选项可否点击由资源点决定**：`materialPoints` 的负数部分累加即为该选项的花费，余额不足时按钮置灰并显示「（需要 N 资源点）」。执行侧另有一层下限 0 的兜底。

**悬浮预览**：选项若含 `replaceCard` / `replaceRandomCard`，鼠标悬浮时会在按钮上方显示将被加入的卡（`bin/event_card_preview.tscn`，**只画卡，无底板、无边框、无文字**）。同名卡去重后最多显示 2 张——实测一个选项最多只有 2 种不同的卡；`[snowstorm]` 的第 3 个选项有 20 张同名「埋伏」，去重后就只是一张。

`materialPoints(n)` 让玩家获得非负整数 `n` 点战役资源，结果即时同步到世界地图，资源总量最高为 `int.MaxValue`。负数、非整数和超出整数范围的参数不会生效，并记录包含时间和代码位置的错误日志。该效果与战斗内指挥点 `AddPoint(n)` 无关。

### bin/deck.ini
定义玩家的初始卡组。

### Dialogue Manager

`project.godot`启用`addons/dialogue_manager/plugin.cfg`，并注册`DialogueManager`和`GameDialogue`两个autoload。`dialogue_manager/runtime/balloon_path`指定项目气泡`res://core_ui/game_dialogue_balloon.tscn`。对白文件位于`dialogues/`，立绘位于`assest/{normal|happy|sad|angry}.png`。

### configs/music.ini

全局背景音乐槽位配置，供`MusicManager`读取。`[music]`段下**每个键都是一个槽位**，`LoadConfig()`遍历全部键，新增槽位无需改代码。

- `start_menu`：开始菜单BGM
- `world_map`：世界地图BGM
- `battle`：战斗场景通用BGM槽位（**不再自动回退**；只有显式 `PlaySlot("battle")` 才会用到）
- `battleBGM_<关卡id>`：某一关的专属BGM，关卡 id 即 `bin/AreaPool.ini` 的 `enemyN`/`boss`，也是 `cards/enemyTurn.ini` 的 section 名。**任意关卡都可以加这一行来标记本关音乐**（如 `battleBGM_berlin_final_battle=res://assest/music/歼灭进行曲.mp3`）；**没标记的关卡保持当前音乐，不切歌**

| 约定 | 说明 |
|------|------|
| 值格式 | `res://`音频资源路径；多首曲目用英文逗号分隔，播放时随机抽取一首 |
| 空值 | 留空表示该槽位当前不播放音乐 |
| 大小写 | 槽位名忽略大小写 |
| 注释 | 只能用分号`;`；`iniHandler`不把`#`当注释，含`=`的`#`行会成为垃圾键 |

#### `[sfx]` 段：音效槽位

与`[music]`**同格式**（逗号分隔、随机抽一条），区别只在语义：音效没有「播完再切」的调度，**每次播放各抽一条**。代码走`MusicManager.PickSfx(slot)`，返回`AudioStream`（带缓存，不重复读盘），调用方自己赋值给`AudioStreamPlayer.Stream`再播。

- `dead`：单位阵亡时的爆炸音效。素材范围是`assest/爆炸3.wav`～`爆炸21.wav`，**下划线开头的未采用版本不列入**（`_爆炸16`/`_爆炸17`/`_爆炸19`）
- `flyby`：`flying` 特效的飞掠音效（`assest/飞机飞过_单位.wav`）。调用方是特效自己（`effects/flying_effect.tscn` 的 `SfxSlot`），不经过 `battlefield_`。`airstrike` 继承`FlyingEffect`，所以起飞时也响这一声
- `plane_deploy` / `plane_flyby`：飞机（战斗机与轰炸机）的**部署**音与**移动**音，不分档。
  两组素材是按时机给的（`AU_depl_Fighter_small_*` / `AU_Flyby_Fighter_small_v2_*`），**不通用**；
  每条两个文件、随机抽一条。挂载点见 `battlefield_.PlaneFallbackEffect`
- `button`：**按键音**（`assest/General_button2.wav`）。挂载点见 `bin/UiClickSound.cs`，
  目前覆盖：**主菜单**、**任务选择面板**（三个选项 + 返回）、**世界地图**（9 个）、
  **商店**（刷新 / 返回 / 买血，以及点卡片购买）、**卡组查看器**的返回、
  战斗里的**「下一回合」与「卡组」**。
  加了新界面要记得也挂上——`tests/verify_button_animations.py` 里有一张
  「场景 与 挂载点」的对照表，漏挂会直接红
- `katyusha_fire` / `katyusha_into_pos`：喀秋莎的**攻击**音与**进入阵地**音，分别挂在 `attackEffect` 与 `playEffect` 上
- `draw`：抽卡音，5 条变体（`Draw_One_A`~`E`），随机抽一条
- `tank_cannon_medium` / `tank_cannon_large` / `tank_cannon_impact`：坦克的**开火音**（两档，小的并入 medium）与**命中音**（不分档）
- `artillery_{small|medium|large}_fire` / `artillery_{small|medium|large}_impact`：火炮的开火音与命中音，**三档齐全**

> 坦克/火炮这两组是本轮新增的。**每个槽位都写了多条素材**（`AU_Tank_cannon_medium_fire_01`~`04`、
> `AU_Artillery_large_impact_01a`~`b` 等），逗号分隔、每次随机抽一条。
> 新增素材时**只要往同一行末尾追加**，不用改代码。

调用方：`battlefield_.PlayDeadSound()`，槽位名常量是`DeadSfxSlot`。抽不到（槽位没配/加载失败）时保留场景里原有的那条，不会变成没声音。

完整说明见`docs/MUSIC.md`。

### bin/setting.ini
定义开始菜单中“设置”场景展示的设置项。每个 section 是一个设置项，支持布尔开关和数值滑块：

| 字段 | 说明 | 示例 |
|------|------|------|
| type | 设置类型：`bool` 或 `float` | float |
| name | 设置界面显示名 | 允许屏幕震动 |
| key | `SettingsManager` 读取使用的唯一键 | allow_screen_shake |
| value | 默认值 | 100 |
| min | `float` 滑块下限 | 0 |
| max | `float` 滑块上限 | 100 |
| step | `float` 滑块每次调整的步长 | 1 |

四项音量的默认值、上下限与步长均可在此文件对应 section 中配置。用户修改结果保存到`user://settings.cfg`，不会改写项目内的默认配置。

## 德军敌人卡牌清单

名称一列取自 `cards/card.ini` 的 `name` 字段；关卡行动描述里写单位名时必须与此一致（`tests/verify_campaign_content.py` 会校验）。

| ID | 名称 | 费用 | 攻/防 | 类型 | 特性 | 效果 |
|----|------|------|--------|------|------|------|
| de_infantry | 第1步兵团 | 1 | 2/2 | Infantry | - | - |
| de_mg42 | 火力小组 | 2 | 3/1 | Infantry | Ambush | 敌方回合开始时对随机敌方单位造成1点伤害 |
| de_panzer4 | 四号坦克 | 3 | 3/3 | Tank | Blitz | - |
| de_panther | 黑豹坦克 | 4 | 4/4 | Tank | Determination | - |
| de_tiger | 虎式重坦 | 6 | 6/6 | Tank | HeavyArmor | - |
| de_tigerKing | 虎王 | 12 | 10/10 | Tank | HeavyArmor | 敌方回合开始时使1个友方单位获得+2+2 |
| de_stuka | 斯图卡 | 2 | 2/1 | Plane | Shock | 攻击时对随机敌方单位造成1点伤害 |
| de_88mm | 88毫米炮 | 3 | 4/2 | Artillery | HeavyArmor,Guardian | - |
| de_sturmpionier | 突击工兵 | 2 | 3/2 | Infantry | Blitz,Shock | - |
| de_fallschirmjager | 伞兵 | 2 | 2/2 | Infantry | SmokeScreen | 敌方回合开始时获得+1+1 |
| de_ss_guard | 党卫军卫队 | 4 | 4/3 | Infantry | Guardian,Determination | - |
| de_bunker | 混凝土碉堡 | 5 | 2/6 | Artillery | HeavyArmor,Guardian | - |
| de_volksgrenadier | 国民掷弹兵 | 1 | 1/1 | Infantry | Mobilize | - |
| de_ufo | 火星飞碟 | 12 | 12/12 | Bomber | HeavyArmor | - |
| de_karl | 卡尔臼炮 | 6 | 5/5 | Artillery | Immunity | 敌方回合开始时失去1点防御力；亡语：对敌方总部造成等同于自身攻击力的伤害 |
| de_nebelwerfer | 涅贝尔维尔弗 | 3 | 2/2 | Artillery | - | 敌方回合开始时压制1个随机敌方单位 |
| de_befehlspanzer | 装甲指挥车 | 3 | 1/5 | Tank | Guardian | 敌方回合开始时所有友方单位获得+1攻击力 |
| de_brummbar | 灰熊突击炮 | 4 | 3/4 | Artillery | HeavyArmor | 受到伤害时获得+1攻击力 |

所有德军敌人卡牌均使用 `res://cards/德国步兵.png` 作为图标，rarity=Unobtainable（不可获得）。

描述写法的视角约定：`card.ini` 中德军卡的描述按**卡牌主人视角**写，因此玩家方在描述里是「敌方」。这与指令的绝对语义对应如下：

| 描述里写 | 实际指令 |
|---|---|
| 友方单位 / 友方总部 | `GetAllEnemyUnits`、`GetRandomEnemyUnit`、`enemyHq` |
| 敌方单位 / 敌方总部 | `GetAllFriendUnits`、`GetRandomFriendUnit`、`myHq` |

先例：`de_tigerKing` 写「使1个友方单位获得+2+2」，代码用 `GetRandomEnemyUnit`。

## 敌人预设主题

`cards/enemyTurn.ini` 的每个section是一关，由 `bin/AreaPool.ini` 分配到area1-7。每个section的`name`为任务界面显示的中文名，其余`tN=`、`everyNt=`、`default=`键为敌方行动脚本，语法详见 `LOGIC.md` 的「敌方行动脚本键」一节。
