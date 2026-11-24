#!/usr/bin/env python3
"""卡组 / 军需处按钮 = 图标素材 + 与设置齿轮同一套**缩放**反馈（但不旋转）。

老板的要求：
* `assest/卡组.png`、`assest/军需处.png` 两个图标分别替换世界地图的「卡组」「军需处」按钮；
* 战斗界面的「卡组」按钮**替代**原来的「打开牌堆」文字按钮（不再额外 new 一个）；
* 三个按钮样式一致：48x48、等比居中、绕中心，悬停 1.05x、按下 0.95x；
* **只有设置齿轮按下时转一圈**，卡组 / 军需处不转。

实现：`bin/UiButtonFx.cs` 的 `Attach(button, spinOnPress)` —— 设置默认 `true`，
卡组 / 军需处传 `false`。真跑行为在 `tests/settings_gear_fx_test.tscn`。
"""
from pathlib import Path
import re
import sys

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parents[1]
DECK_UID = "uid://quye3ue40t20"
STORE_UID = "uid://cnx6ihoxr7o2u"


def check(condition, message):
    print(f"[{'PASS' if condition else 'FAIL'}] {message}")
    return condition


def offset_of(block, key):
    m = re.search(rf"^{key} = ([-\d.]+)$", block, re.M)
    return float(m.group(1)) if m else None


def is_square(block):
    left, top = offset_of(block, "offset_left"), offset_of(block, "offset_top")
    right, bottom = offset_of(block, "offset_right"), offset_of(block, "offset_bottom")
    return (None not in (left, top, right, bottom)
            and abs((right - left) - (bottom - top)) < 0.01 and (right - left) > 0)


def centered_pivot(block):
    """编辑器会写 pivot_offset_ratio=(0.5,0.5)（4.8 新写法）或具体的 pivot_offset。"""
    if "pivot_offset_ratio = Vector2(0.5, 0.5)" in block:
        return True
    left, top = offset_of(block, "offset_left"), offset_of(block, "offset_top")
    right, bottom = offset_of(block, "offset_right"), offset_of(block, "offset_bottom")
    m = re.search(r"^pivot_offset = Vector2\(([-\d.]+), ([-\d.]+)\)$", block, re.M)
    if not m or None in (left, top, right, bottom):
        return False
    return (abs(float(m.group(1)) - (right - left) / 2) < 0.01
            and abs(float(m.group(2)) - (bottom - top) / 2) < 0.01)


def main():
    world_scene = (ROOT / "bin" / "worldMap.tscn").read_text(encoding="utf-8")
    battle_scene = (ROOT / "bin" / "battleField.tscn").read_text(encoding="utf-8")
    world_cs = (ROOT / "bin" / "WorldMap.cs").read_text(encoding="utf-8")
    battle_cs = (ROOT / "bin" / "battlefield_.cs").read_text(encoding="utf-8")
    fx = (ROOT / "bin" / "UiButtonFx.cs").read_text(encoding="utf-8")

    results = []

    # --- 素材 ---
    for name, uid in (("卡组.png", DECK_UID), ("军需处.png", STORE_UID)):
        asset = ROOT / "assest" / name
        imp = Path(str(asset) + ".import")
        results.append(check(asset.exists(), f"asset `assest/{name}` 存在"))
        results.append(check(imp.exists() and uid in imp.read_text(encoding="utf-8"),
                             f"{name} 已导入且 uid 正确"))

    # --- 世界地图：deck / store 两个节点 ---
    for node, ext, label in (("deck", "17_deck", "卡组"), ("store", "18_store", "军需处")):
        results.append(check(f'[node name="{node}" type="TextureButton" parent="."' in world_scene,
                             f"worldMap：{node} 节点是 TextureButton"))
        start = world_scene.index(f'[node name="{node}"')
        block = world_scene[start:start + 420]
        results.append(check(f'texture_normal = ExtResource("{ext}")' in block,
                             f"worldMap：{node} 贴{label}图标"))
        results.append(check("ignore_texture_size = true" in block and "stretch_mode = 5" in block,
                             f"worldMap：{node} 等比居中"))
        results.append(check(is_square(block), f"worldMap：{node} rect 是正方形"))
        results.append(check(centered_pivot(block), f"worldMap：{node} 绕中心缩放"))
    results.append(check(f'uid="{STORE_UID}" path="res://assest/军需处.png"' in world_scene,
                         "worldMap：ext_resource 引用军需处素材"))

    # --- 世界地图：接线（不旋转）---
    results.append(check('GetNodeOrNull<TextureButton>("deck")' in world_cs
                         and 'GetNodeOrNull<TextureButton>("store")' in world_cs,
                         "WorldMap.cs 按 TextureButton 取 deck / store"))
    results.append(check("UiButtonFx.Attach(deckBtn, spinOnPress: false);" in world_cs,
                         "deck 挂反馈且不旋转"))
    results.append(check("UiButtonFx.Attach(storeBtn, spinOnPress: false);" in world_cs,
                         "store 挂反馈且不旋转"))
    results.append(check('ConnectHover("store");' not in world_cs,
                         "旧的裸缩放不再挂在 store 上（否则会和 UiButtonFx 抢 Scale）"))

    # --- 战斗界面：用场景里的 DeckButton 替代「打开牌堆」 ---
    results.append(check("private void CreateDeckViewButton()" not in battle_cs,
                         "战斗：不再代码 new 一个卡组按钮"))
    results.append(check("CreateDeckViewButton();" not in battle_cs,
                         "战斗：旧的创建调用已删除"))
    results.append(check('[node name="DeckButton" type="TextureButton" parent="."' in battle_scene,
                         "battleField：DeckButton 是 TextureButton（替代原「打开牌堆」）"))
    start = battle_scene.index('[node name="DeckButton"')
    block = battle_scene[start:start + 420]
    results.append(check('texture_normal = ExtResource("17_deck")' in block,
                         "battleField：DeckButton 贴卡组图标"))
    results.append(check("ignore_texture_size = true" in block and "stretch_mode = 5" in block,
                         "battleField：等比居中"))
    results.append(check(is_square(block), "battleField：DeckButton rect 是正方形"))
    results.append(check(centered_pivot(block), "battleField：绕中心缩放"))
    results.append(check('[connection signal="pressed" from="DeckButton" to="." method="OnDeckButtonPressed"]'
                         in battle_scene, "battleField：按下连到 OnDeckButtonPressed"))
    results.append(check('"打开牌堆"' not in battle_scene, "battleField：「打开牌堆」文字按钮已不在场景里"))

    results.append(check('GetNodeOrNull<TextureButton>("DeckButton")' in battle_cs,
                         "battlefield_.cs 取 DeckButton"))
    results.append(check("UiButtonFx.Attach(deckButton, spinOnPress: false);" in battle_cs,
                         "DeckButton 挂反馈且不旋转"))
    results.append(check("UiClickSound.Attach(deckButton);" in battle_cs, "DeckButton 有按键音"))
    results.append(check("public void OnDeckButtonPressed()" in battle_cs
                         and "BattleStateManager.ShowDeckViewer(this, displayDeck);" in battle_cs,
                         "OnDeckButtonPressed 走 ShowDeckViewer（关掉时清理 CanvasLayer）"))

    # --- UiButtonFx：旋转是可选参数，默认只给设置齿轮 ---
    results.append(check("public static void Attach(Control button, bool spinOnPress = true)" in fx,
                         "UiButtonFx.Attach 支持 spinOnPress（默认 true）"))
    results.append(check("if (SpinOnPress) SpinOnce();" in fx, "不旋转时不会调用 SpinOnce"))
    results.append(check("UiButtonFx.Attach(settingsButton);" in battle_cs,
                         "设置齿轮仍用默认（按下转一圈）"))

    # --- 行为回归在场 ---
    results.append(check((ROOT / "tests" / "SettingsGearFxTest.cs").exists()
                         and (ROOT / "tests" / "settings_gear_fx_test.tscn").exists(),
                         "UiButtonFx 的真跑回归在场（settings_gear_fx_test）"))

    failed = results.count(False)
    print(f"\nResult: {len(results) - failed} passed, {failed} failed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
