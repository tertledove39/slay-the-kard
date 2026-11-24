#!/usr/bin/env python3
from pathlib import Path
import re
import sys


ROOT = Path(__file__).resolve().parents[1]


def check(condition, message):
    print(f"[{'PASS' if condition else 'FAIL'}] {message}")
    return condition


def main():
    project = (ROOT / "project.godot").read_text(encoding="utf-8")
    start_scene = (ROOT / "bin" / "start_menu.tscn").read_text(encoding="utf-8")
    start_menu = (ROOT / "bin" / "StartMenu.cs").read_text(encoding="utf-8")
    settings = (ROOT / "bin" / "SettingsManager.cs").read_text(encoding="utf-8")
    settings_menu = (ROOT / "bin" / "SettingsMenu.cs").read_text(encoding="utf-8")
    settings_scene = (ROOT / "bin" / "settings_menu.tscn").read_text(encoding="utf-8")
    config = (ROOT / "bin" / "setting.ini").read_text(encoding="utf-8")
    obsolete_shader = ROOT / "bin" / "ui_hover_bright.gdshader"

    # 场景里每个按钮块（到下一个 [node 为止），供逐块断言
    start_block = start_scene.split('[node name="Start"')[1].split('[node name=')[0]
    continue_style_blocks = {
        node: start_scene.split(f'[node name="{node}"')[1].split('[node name=')[0]
        for node in ("Continue", "Settings", "Credits")
    }
    hover_brightness = re.search(r"private const float HoverBrightness = ([\d.]+)f;", start_menu)

    results = [
        check('run/main_scene="res://bin/start_menu.tscn"' in project, "project starts from the start menu"),
        check('path="res://assest/红军攻占柏林.png"' in start_scene
              and 'anchors_preset = 15' in start_scene, "start menu contains a full-screen background texture"),
        check(all((f'name="{name}"' in start_scene) for name in ("Continue", "Start", "Settings", "Credits")), "start menu contains the four required buttons"),
        check('private const string WorldMapPath = "res://bin/worldMap.tscn";' in start_menu and 'private const string SettingsPath = "res://bin/settings_menu.tscn";' in start_menu, "start and settings buttons navigate to their respective scenes"),
        check('ConnectHover("Menu/Continue");' in start_menu and 'button.MouseEntered += () => AnimateButton(button, HoverScale);' in start_menu, "start menu buttons use valid node paths and animate on hover"),
        check(all((f'method="_on_{name}_pressed"' in start_scene) for name in ("continue", "start", "settings", "credits")), "button pressed signals use the scene callback methods"),
        check('_on_continue_pressed()' in start_menu and 'SceneLoader.ChangeSceneAsync(this, WorldMapPath)' in start_menu, "continue and start callbacks open the world map"),
        check('[allowScreenShake]' in config and 'type=bool' in config and 'name=' in config and 'key=' in config, "setting.ini uses section-driven boolean setting definitions"),
        check('public static bool GetBool(string key)' in settings and 'public static void SetBool(string key, bool value)' in settings, "settings are accessible through the static settings manager"),
        # ---- 出发.png 替换开始按钮：更大的图标按钮 ----
        check('path="res://assest/出发.png"' in start_scene,
              "start menu references 出发.png"),
        check('[node name="Start" type="TextureButton" parent="Menu"' in start_scene
              and 'texture_normal = ExtResource("4_chufa")' in start_scene,
              "开始按钮换成了 出发.png 的 TextureButton"),
        check('custom_minimum_size = Vector2(340, 128)' in start_block,
              "开始按钮做大了（340x128，远大于其它文字的 56 高）"),
        check('ignore_texture_size = true' in start_block and 'stretch_mode = 5' in start_block,
              "图标等比缩放，不被原始尺寸撑变形"),
        # ---- 其它按钮统一成「继续」的样式 ----
        check('GetNode<Control>(path)' in start_menu and 'AnimateButton(Control button' in start_menu,
              "悬停动画改为按 Control 取（Button / TextureButton 通用）"),
        # ---- 开始按钮悬停提亮（直接乘 modulate，系数老板可在编辑器里调） ----
        check(hover_brightness is not None,
              f"悬停亮度系数存在（当前 {hover_brightness.group(1) if hover_brightness else '?'}）"),
        check('ScaleRgb(baseColor, HoverBrightness)' in start_menu
              and 'start.Modulate = baseColor' in start_menu,
              "悬停时把 modulate 乘系数提亮，离开时还原原色"),
        check('ui_hover_bright' not in start_menu and not obsolete_shader.exists(),
              "没有额外 shader（简单做法就够）"),
        # ---- 主菜单设置界面 = 游戏内（暂停菜单）的样式 ----
        check('path="res://assest/设置_背景.png"' in settings_scene,
              "设置界面复用游戏内的 设置_背景.png 便签"),
        check('name="Panel" type="Control" parent="."' in settings_scene
              and 'offset_left = 300.0' in settings_scene and 'offset_top = 95.0' in settings_scene,
              "面板位置与暂停菜单一致（300, 95，1000x710）"),
        check(all((f'name="VolumeSlider{i}"' in settings_scene) for i in range(1, 5)),
              "四根音量滑条按暂停菜单的坐标摆在便签上"),
        check('WireToggles' not in settings_menu and 'new CheckButton' not in settings_menu
              and 'ShakeToggle' not in settings_scene and 'HoverToggle' not in settings_scene,
              "设置界面不再有「屏幕震动 / 悬浮动画」两个开关（老板要求删除）"),
        check('name="BackButton" type="TextureButton" parent="Panel"' in settings_scene
              and 'path="res://assest/返回.png"' in settings_scene,
              "返回用 返回.png 的 TextureButton（与暂停菜单同一张图）"),
        check('SettingRow.ApplySliderTheme(slider)' in settings_menu
              and 'SettingsManager.SetFloat(key' in settings_menu,
              "设置界面绑定滑条（与暂停菜单同一份导轨/游标外观）"),
        check('GetNodeOrNull<HSlider>' in settings_menu
              and 'new CheckButton' not in settings_menu,
              "设置界面只做滑条绑定，不再造控件（开关已删除）"),
        check('UiButtonFx.Attach(back, spinOnPress: false)' in settings_menu
              and 'SceneLoader.ChangeSceneAsync(this, StartMenuPath)' in settings_menu,
              "返回按钮走 UiButtonFx，按下回主菜单"),
        # ---- 鸣谢：滚动菜单 + 感谢名单 ----
        check('name="CreditsPanel" type="Control"' in start_scene,
              "鸣谢是整块面板"),
        check('name="RollClip" type="Control" parent="CreditsPanel"' in start_scene
              and 'clip_contents = true' in start_scene,
              "鸣谢文字在裁剪容器里滚动（不露到屏幕外）"),
        check('type="ScrollContainer"' not in start_scene,
              "鸣谢不再是可手动滚动的菜单"),
        check('鸣谢' in start_scene and '感谢以下参与游戏开发的同志:' in start_scene,
              "鸣谢里有开头一句"),
        check('前线基地,wag生态圈' in start_scene and '和音谷神社的群友们' in start_scene,
              "鸣谢里有群友一行"),
        check('CreditsRollSeconds' in start_menu
              and 'TweenProperty(text, "position:y", -height, CreditsRollSeconds)' in start_menu
              and '_creditsTween.Finished += CloseCredits' in start_menu
              and 'Key.Escape' in start_menu,
              "文字快速滚过屏幕后自动消失（ESC 可提前关）"),
    ]

    for name in ("@一般般好焰尾", "@帅气的齐哥", "@躺平等死"):
        results.append(check(name in start_scene, f"鸣谢里有「{name}」"))

    # 「继续」的样式是基准：字号读它的实际值（老板会在编辑器里微调），
    # 其它按钮必须与它一致（字体/字号/flat/透明底）。
    continue_block = continue_style_blocks["Continue"]
    m = re.search(r"theme_override_font_sizes/font_size = (\d+)", continue_block)
    continue_size = m.group(1) if m else None
    results.append(check(
        'theme_override_fonts/font = ExtResource("3_v1wa8")' in continue_block
        and 'flat = true' in continue_block
        and 'theme_override_styles/normal = SubResource("StyleBoxEmpty_jc5cg")' in continue_block,
        "「继续」是基准样式（中华薪火体、flat、透明底）"))
    for node in ("Settings", "Credits"):
        block = continue_style_blocks[node]
        results.append(check(
            continue_size is not None
            and 'theme_override_fonts/font = ExtResource("3_v1wa8")' in block
            and f'font_size = {continue_size}' in block
            and 'flat = true' in block
            and 'theme_override_styles/normal = SubResource("StyleBoxEmpty_jc5cg")' in block,
            f"{node} 与「继续」同款（字号 {continue_size}、flat、透明底）"))

    failed = results.count(False)
    print(f"\nResult: {len(results) - failed} passed, {failed} failed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
