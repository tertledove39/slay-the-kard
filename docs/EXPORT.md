# 导出与分发说明

本文记录「导出 Windows 可执行版」时必须随 exe 一起放置的文件，以及背后的机制。
每次重新导出后，请按本文第 4 节核对一遍，否则导出的游戏会出现**卡牌全空、音乐不响、区域不生成**等静默故障。

---

## 1. res:// 的双源查找机制（核心）

Godot 的 `FileAccess` 打开 `res://` 路径时是**两级查找**，不是只查 PCK：

1. 先查 `.pck`（`PackedData::try_open_path`）；
2. **查不到就回退到真实文件系统**（`create_for_path` → `open_internal`），
   此时 `res://` 被替换为 `ProjectSettings.get_resource_path()`，
   在导出后的游戏里这个值就是 **exe 所在目录**。

> Godot 核心开发者 bruvzg：
> *"`res://` refers to both PCKs and resource folder in the real file system. PCKs (or ZIPs) are fully optional."*
> 出处：<https://github.com/godotengine/godot/issues/111164>

**推论**：只要把文件按 `res://` 的相对路径摆在 exe 旁边，即使它不在 `.pck` 里，游戏也能读到。
这是本项目分发 7 个 `.ini` 配置文件的依据（不是绕过机制，是 Godot 的正常行为）。

注意：`ResourceLoader.load()` 的资源加载**以 pck 优先**，所以散装的 `.tscn`、`.png` 不会顶掉 pck 里已打包的同名资源——它们既不会被读、也不需要放。

## 2. 为什么 ini 不能打进 pck（玩家要能改）

老板要求**玩家可以修改 ini**。这些 ini 由 C# 的 `IniFile` 通过 Godot 
`FileAccess` 读取；导出版里的 `res://` 是两级查找：

1. 先查 `.pck`；
2. 查不到再回退到 **exe 所在目录**。

所以一旦把 ini 打进 pck，pck 内的版本会**优先命中**——玩家改 exe 旁边的同名
文件不会生效。因此导出预设刻意保持：

```ini
export_filter="all_resources"
include_filter=""          # 不要写 *.ini
exclude_filter="data_*/*"
```

代价：**发布目录必须带这 8 个 ini**（第 3 节），否则游戏能启动，但卡牌/卡组/
事件/音乐全部读不到（2026-11-17 在导出环境实测：缺 ini 时 8 个文件全 FAIL；
把散装 ini 放回 exe 旁边后 8 个全 PASS）。

## 3. 必需文件清单

| 类别 | 内容 | 缺失后果 |
|------|------|---------|
| 可执行文件 | `柏林之路.exe` | — |
| 资源包 | `柏林之路.pck` | 无场景、无贴图、无脚本 |
| **.NET 运行时目录** | `data_road_to_berlin_windows_x86_64/`（约 200 个文件，约 90MB） | **游戏直接崩溃**：`.NET: Assemblies not found` + `signal 11` |
| **8 个散装 ini** | `bin/AreaPool.ini`、`bin/deck.ini`、`bin/event.ini`、`bin/setting.ini`、`bin/timesList.ini`、`cards/card.ini`、`cards/enemyTurn.ini`、`configs/music.ini` | 对应系统静默失效（卡牌全空 / 卡组空 / 敌人不出招 / 没音乐） |

`.pck`、`data_*`、`bin/`、`cards/`、`configs/` 必须和 exe 放在**同一目录**。

## 4. 打包发布（不要手工拷）

在项目根目录（Godot 已导出 `./柏林之路.exe` 之后）：

```powershell
.\tools\package_release.ps1 -OutDir release
```

脚本会：

1. 复制 `柏林之路.exe`、`柏林之路.pck`、`data_road_to_berlin_windows_x86_64/`；
2. 按 `bin/`、`cards/`、`configs/` 结构复制 8 个 ini；
3. 写一份 `数据修改说明.txt` 给玩家。

**以后发布都跑这个脚本**，不要只拷 exe/pck/data。

## 5. 验证方法

```bash
./release/柏林之路.exe --headless --quit-after 300
```

正常应输出 `MusicManager.cs: PlaySlot(start_menu) -> ...`（证明 `configs/music.ini`
从散装文件读到了）。

更彻底的检查：`tests/export_data_smoke_test.tscn` 会逐个检查 8 个 ini 的
`FileAccess.FileExists/Open`。把它临时设成 `run/main_scene`、导出到空目录再跑：
不带 ini 时 8 个 FAIL，补上散装 ini 后 8 个 PASS。

## 6. 改名注意事项（改项目名 / 程序集名时必读）

程序集名散落在**三个必须一起改**的地方，漏改任何一处，游戏启动时都找不到 C# 程序集：

| # | 位置 | 说明 |
|---|------|------|
| 1 | `road_to_berlin.csproj`（**文件名**） | Godot.NET.Sdk 在没有显式 `<AssemblyName>` 时，**用 csproj 的文件名作程序集名** |
| 2 | `road_to_berlin.sln` | 文件名 ＋ 内部 `Project(...) = "名字", "名字.csproj"` 这一行 |
| 3 | `project.godot` 的 `dotnet/project/assembly_name` | **Godot 靠它去找 `.dll`**。与 1 对不上就是 `Assemblies not found` → `signal 11` |

另有**一个可以单独改**、与程序集无关的：

- `project.godot` 的 `application/config/name` —— 窗口标题与编辑器里显示的项目名。
  本项目当前为 `柏林之路`（中文显示名），而文件与程序集用英文 `road_to_berlin`。

**改完必须做的三件事**：

1. `dotnet build road_to_berlin.csproj` —— 确认新程序集名生成正确（本项目实测 0 错误）；
2. **开一次 Godot 编辑器** —— `project/assembly_name` 变了，`.godot/mono/` 里的旧程序集
   缓存需要重建；旧的 `新建游戏项目.dll` 会残留在 `.godot/mono/temp/bin/` 下
   （该目录在 `.gitignore` 内，不影响版本库，但留着容易看花眼）；
3. **重新导出** —— 导出会生成 `data_road_to_berlin_windows_x86_64/`。
   **旧的 `data_新建游戏项目_windows_x86_64/` 在此之前仍被现有的 `testGame.exe` 使用，
   确认新导出能跑之前不要删它。**

> 本次改名的实际改动：`新建游戏项目.csproj` → `road_to_berlin.csproj`、
> `新建游戏项目.sln` → `road_to_berlin.sln`（＋内部引用）、
> `assembly_name` → `road_to_berlin`、`config/name` → `柏林之路`。
> **源码零改动**——`bin/*.cs` 里从未出现过项目名。

## 7. 注意事项

- **禁止修改 `.gitignore`**：`testGame.exe`、`testGame.pck`、`testGame.tmp` 已被排除在版本库外，这是既定约定。
- 导出产物目录（如 `easikard_out/`）位于项目仓库**之外**，不受 git 管理。
- 现在 `.ini` 已打进 pck（`include_filter`）。**不要再在 exe 旁边散装放同名 ini**：pck 内的版本优先命中，两份不同步时改哪份都可能不生效。

> **导入资源不能用 `FileAccess.FileExists` 判断。** 我自己的坑（BUGS #77）：
> 4.8 导出版里 `.png/.ttf/.tscn` 只以 `.ctex`/字体/`.scn` 存在，`FileAccess.FileExists`
> 对原路径返回 false，但 `ResourceLoader.Exists` 返回 true。贴图/场景/字体一律用后者。

