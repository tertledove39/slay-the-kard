# 把导出产物整理成「玩家可改 ini」的可分发包。
#
# 用法（在项目根目录）：
#   .\tools\package_release.ps1 -OutDir release
#
# 前置：先在 Godot 里导出到项目根目录（preset「柏林之路」→ ./柏林之路.exe），
# 脚本会把 exe、pck、data_road_to_berlin_windows_x86_64/ 以及 8 个散装 ini
# 按 res:// 的相对路径复制到 OutDir，并写一份给玩家看的说明。
#
# 为什么 ini 要散装：ini 由 C# 的 IniFile 通过 Godot FileAccess 读取，
# `res://` 在导出版里会先查 pck、查不到再回退到 **exe 所在目录**。
# 所以 ini 必须**不**打进 pck（export_presets.cfg 的 include_filter 里不要有 *.ini），
# 否则 pck 内的版本会优先命中，玩家改外面的文件不会生效。

param(
    [string]$OutDir = "release",
    [string]$ExportDir = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($ExportDir)) { $ExportDir = $root }

$exe = Join-Path $ExportDir "柏林之路.exe"
$pck = Join-Path $ExportDir "柏林之路.pck"
$data = Join-Path $ExportDir "data_road_to_berlin_windows_x86_64"

foreach ($p in @($exe, $pck, $data)) {
    if (-not (Test-Path $p)) { throw "缺少导出产物：$p（先在 Godot 里导出到 $ExportDir）" }
}

$out = Join-Path $root $OutDir
New-Item -ItemType Directory -Force -Path $out | Out-Null

Copy-Item $exe $out -Force
Copy-Item $pck $out -Force
$dataOut = Join-Path $out "data_road_to_berlin_windows_x86_64"
if (Test-Path $dataOut) { Remove-Item $dataOut -Recurse -Force }
Copy-Item $data $dataOut -Recurse -Force

# 玩家可改的 8 个 ini（顺序按 docs/EXPORT.md 的表）
$iniFiles = @(
    "bin/AreaPool.ini",
    "bin/deck.ini",
    "bin/event.ini",
    "bin/setting.ini",
    "bin/timesList.ini",
    "cards/card.ini",
    "cards/enemyTurn.ini",
    "configs/music.ini"
)

foreach ($rel in $iniFiles) {
    $src = Join-Path $root $rel
    if (-not (Test-Path $src)) { throw "缺少数据文件：$src" }
    $dst = Join-Path $out $rel
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dst) | Out-Null
    Copy-Item $src $dst -Force
}

$readme = @"
柏林之路 — 数据修改说明
========================

这些 .ini 是游戏的数据文件，用文本编辑器（推荐 UTF-8）打开即可修改，
改完保存、重新启动游戏即生效。请保持文件名和目录结构不变。

  bin/AreaPool.ini       区域关卡池
  bin/deck.ini           初始卡组
  bin/event.ini          事件
  bin/setting.ini        设置项定义
  bin/timesList.ini      时点名称对照（供参考，运行时不读取）
  cards/card.ini         全部卡牌数据
  cards/enemyTurn.ini    敌方行动脚本
  configs/music.ini      音乐槽位

注意：
- .exe / .pck / data_road_to_berlin_windows_x86_64/ 必须和这些目录放在同一层。
- 修改前建议先备份原文件；格式写坏会导致对应系统读不到数据。
- 如果没有这些 .ini，游戏能启动，但卡牌/卡组/事件/音乐会为空——请连同这些文件一起分发。
"@
Set-Content -Path (Join-Path $out "数据修改说明.txt") -Value $readme -Encoding UTF8

Write-Host "完成：$out"
Get-ChildItem $out | Select-Object Name, Length | Format-Table -AutoSize
