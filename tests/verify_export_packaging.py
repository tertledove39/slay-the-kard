#!/usr/bin/env python3
"""导出打包检查：ini 必须是「散装、玩家可改」，不能被 pck 盖住。

背景：ini 由 C# 的 IniFile 通过 Godot FileAccess 读取；`res://` 在导出版里
先查 pck、查不到再回退到 exe 目录。ini 一旦进了 pck，玩家改 exe 旁边的文件
不会生效，所以导出预设的 include_filter 里不能出现 *.ini，并且发布必须用
tools/package_release.ps1 把 8 个 ini 一起带上。
"""
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]

INI_FILES = [
    "bin/AreaPool.ini",
    "bin/deck.ini",
    "bin/event.ini",
    "bin/setting.ini",
    "bin/timesList.ini",
    "cards/card.ini",
    "cards/enemyTurn.ini",
    "configs/music.ini",
]


def check(condition, message):
    print(f"[{'PASS' if condition else 'FAIL'}] {message}")
    return condition


def main():
    presets = (ROOT / "export_presets.cfg").read_text(encoding="utf-8")
    script_path = ROOT / "tools" / "package_release.ps1"
    script = script_path.read_text(encoding="utf-8") if script_path.exists() else ""
    export_doc = (ROOT / "docs" / "EXPORT.md").read_text(encoding="utf-8")
    smoke_cs = (ROOT / "tests" / "ExportDataSmokeTest.cs").read_text(encoding="utf-8")
    smoke_tscn = (ROOT / "tests" / "export_data_smoke_test.tscn")

    results = [
        check('include_filter="*.ini"' in presets,
              "导出预设把 ini 默认值打进 pck（缺散装文件时也能跑）"),
        check((ROOT / "bin" / "GameData.cs").exists()
              and "OS.GetExecutablePath().GetBaseDir().PathJoin" in (ROOT / "bin" / "GameData.cs").read_text(encoding="utf-8"),
              "GameData.Resolve 优先读 exe 旁边的玩家文件，缺失才回退 pck"),
        check(script_path.exists(), "打包脚本 tools/package_release.ps1 存在"),
        check('data_road_to_berlin_windows_x86_64' in script
              and '柏林之路.exe' in script and '柏林之路.pck' in script,
              "打包脚本会带上 exe / pck / .NET 运行时目录"),
        check(all(path in script for path in INI_FILES),
              "打包脚本按 bin/cards/configs 结构带上 8 个 ini"),
        check('数据修改说明' in script, "打包脚本给玩家写《数据修改说明.txt》"),
        check(all(path in export_doc for path in ("package_release.ps1", "玩家", "散装")),
              "EXPORT.md 写明了「玩家可改 / 散装 ini / 用打包脚本」"),
        check(smoke_tscn.exists() and "FileAccess.FileExists" in smoke_cs
              and all(path in smoke_cs for path in INI_FILES),
              "导出冒烟测试覆盖全部 8 个 ini"),
    ]


    # ---- 所有数据 ini 都走 GameData.Resolve（玩家可改） ----
    for name in ("SettingsManager.cs", "MusicManager.cs", "WorldMap.cs", "battlefield_.cs"):
        code = (ROOT / "bin" / name).read_text(encoding="utf-8") if (ROOT / "bin" / name).exists() else (ROOT / "core_logic" / name).read_text(encoding="utf-8")
        results.append(check("GameData.Resolve" in code, f"{name} 用 GameData.Resolve 读 ini（玩家可改 / pck 兜底）"))

    # ---- 导入资源不能用 FileAccess.FileExists 判断（4.8 导出后只有 .ctex/.scn） ----
    resource_manager = (ROOT / "bin" / "ResourceManager.cs").read_text(encoding="utf-8")
    card_code = (ROOT / "bin" / "cardBase_.cs").read_text(encoding="utf-8")
    event_code = (ROOT / "bin" / "EventScene.cs").read_text(encoding="utf-8")
    results.append(check("FileAccess.FileExists(path)" not in resource_manager
                         and "ResourceLoader.Exists(path)" in resource_manager,
                         "ResourceManager 用 ResourceLoader.Exists 判断贴图/场景/字体"))
    results.append(check("FileAccess.FileExists(IconPath)" not in card_code
                         and "ResourceLoader.Exists(IconPath)" in card_code,
                         "卡图用 ResourceLoader.Exists 判断（导出版 FileAccess 看不到 .png）"))
    results.append(check("FileAccess.FileExists(_event.Image)" not in event_code
                         and "ResourceLoader.Exists(_event.Image)" in event_code,
                         "事件图用 ResourceLoader.Exists 判断"))

    # ---- 不再写 user://temp_deck.ini（导出版可能 UnauthorizedAccess） ----
    all_cs = "\n".join(f.read_text(encoding="utf-8") for f in ROOT.rglob("*.cs"))
    results.append(check("File.CreateText" not in all_cs and "temp_deck" not in all_cs.replace("不再写 user://temp_deck.ini", ""),
                         "不再用 System.IO 写 user://temp_deck.ini（改内存解析）"))

    failed = results.count(False)
    print(f"\nResult: {len(results) - failed} passed, {failed} failed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
