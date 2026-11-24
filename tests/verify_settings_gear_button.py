#!/usr/bin/env python3
"""设置按钮 = 齿轮图标 + 悬停 1.05x / 按下 0.95x 且快速转一圈。

老板给了 `assest/设置.png`（128x128 齿轮），要求把战斗界面和世界地图左上角的
「设置」文字按钮换成这个图标，并加上：

    悬停 → 1.05x
    按下 → 0.95x + 快速转一整圈
    松开/移出 → 回到 1x

实现分两块：

* 场景：`SettingsButton` 从 `Button` 换成 `TextureButton`（48x48、贴齿轮、等比居中）；
* 代码：`bin/UiButtonFx.cs` 给按钮挂一个子节点承载 Tween（绕中心缩放/旋转）。

本测试守「接线」和「参数」；真跑的行为在 `tests/settings_gear_fx_test.tscn`
（会打印 `Result: all passed`）。
"""
from pathlib import Path
import re
import sys

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parents[1]
GEAR_UID = "uid://bld20lb7agkfc"


def check(condition, message):
    print(f"[{'PASS' if condition else 'FAIL'}] {message}")
    return condition


def main():
    battle_scene = (ROOT / "bin" / "battleField.tscn").read_text(encoding="utf-8")
    world_scene = (ROOT / "bin" / "worldMap.tscn").read_text(encoding="utf-8")
    battle_cs = (ROOT / "bin" / "battlefield_.cs").read_text(encoding="utf-8")
    world_cs = (ROOT / "bin" / "WorldMap.cs").read_text(encoding="utf-8")
    fx = (ROOT / "bin" / "UiButtonFx.cs").read_text(encoding="utf-8")

    gear = ROOT / "assest" / "设置.png"
    gear_import = Path(str(gear) + ".import")
    results = []
    results.append(check(gear.exists(), "asset `assest/设置.png` 存在"))
    results.append(check(gear_import.exists() and GEAR_UID in gear_import.read_text(encoding="utf-8"),
                         "齿轮素材已导入且 uid 正确"))

    # --- 两个场景：节点类型 / 贴图 / 尺寸 / 没残留文字 ---
    for scene, label in ((battle_scene, "battleField"), (world_scene, "worldMap")):
        results.append(check('[node name="SettingsButton" type="TextureButton"' in scene,
                             f"{label}：SettingsButton 是 TextureButton"))
        start = scene.index('[node name="SettingsButton"')
        block = scene[start:start + 520]
        results.append(check('texture_normal = ExtResource("16_gear")' in block,
                             f"{label}：按钮贴的是齿轮"))
        results.append(check("ignore_texture_size = true" in block and "stretch_mode = 5" in block,
                             f"{label}：纹理等比居中、不被原始 128px 撑大"))

        def offset(key):
            m = re.search(rf"^{key} = ([-\d.]+)$", block, re.M)
            return float(m.group(1)) if m else None

        left, top, right, bottom = (offset("offset_left"), offset("offset_top"),
                                    offset("offset_right"), offset("offset_bottom"))
        square = (None not in (left, top, right, bottom)
                  and abs((right - left) - (bottom - top)) < 0.01 and (right - left) > 0)
        results.append(check(square,
                             f"{label}：按钮 rect 是正方形（实际 {left},{top} → {right},{bottom}）"))
        pivot = re.search(r"^pivot_offset = Vector2\(([-\d.]+), ([-\d.]+)\)$", block, re.M)
        centered = ("pivot_offset_ratio = Vector2(0.5, 0.5)" in block
                    or (pivot is not None and None not in (left, top, right, bottom)
                        and abs(float(pivot.group(1)) - (right - left) / 2) < 0.01
                        and abs(float(pivot.group(2)) - (bottom - top) / 2) < 0.01))
        results.append(check(centered, f"{label}：缩放/旋转绕中心"))
        results.append(check('type="Texture2D" uid="' + GEAR_UID + '" path="res://assest/设置.png"' in scene,
                             f"{label}：场景 ext_resource 引用齿轮素材"))

    # --- 代码接线 ---
    for cs, label in ((battle_cs, "battlefield_.cs"), (world_cs, "WorldMap.cs")):
        results.append(check('GetNodeOrNull<TextureButton>("SettingsButton")' in cs,
                             f"{label}：按 TextureButton 取设置按钮"))
        results.append(check("UiButtonFx.Attach(" in cs, f"{label}：挂上悬停/按下反馈"))

    # --- 反馈参数 ---
    results.append(check("public const float HoverScale = 1.05f;" in fx, "悬停 1.05x"))
    results.append(check("public const float DownScale = 0.95f;" in fx, "按下 0.95x"))
    results.append(check("_baseScale = _button.Scale;" in fx and "_baseScale * target" in fx,
                         "反馈乘在场景里的基础缩放上（老板可能把按钮调到 1.2 之类）"))
    results.append(check("PivotOffset = _button.Size / 2f" in fx, "绕按钮中心缩放/旋转"))
    results.append(check('TweenProperty(_button, "rotation", from + Mathf.Tau' in fx,
                         "按下时转一整圈（+360°）"))
    results.append(check("_button.Rotation = 0f;" in fx, "转完把角度归零（下次还能再转）"))
    results.append(check("MouseEntered +=" in fx and "ButtonDown +=" in fx and "ButtonUp +=" in fx,
                         "悬停/按下/松开三种信号都接了"))
    results.append(check("if (button.GetNodeOrNull<UiButtonFx>(FxNodeName) != null) return;" in fx,
                         "重复 Attach 不会叠两个 Tween"))

    # --- 行为回归在场 ---
    results.append(check((ROOT / "tests" / "SettingsGearFxTest.cs").exists()
                         and (ROOT / "tests" / "settings_gear_fx_test.tscn").exists(),
                         "真跑的行为回归（tests/settings_gear_fx_test.tscn）在场"))

    failed = results.count(False)
    print(f"\nResult: {len(results) - failed} passed, {failed} failed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
