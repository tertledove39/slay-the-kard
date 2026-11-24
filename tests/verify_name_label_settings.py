#!/usr/bin/env python3
"""卡名/描述不再做「自动缩放字号」，但场景里配好的外观必须保留。

历史：`cardBase_.AdjustFontSizeToFit` / `AdjustRichTextFontSizeToFit` 会按容器尺寸
二分搜索字号，并在刷新时改写 name / description 的字号（BUGS #67 里还因此抹掉过
卡名的黑色描边）。现在这两套自适应字号逻辑已被移除：卡名用场景里
`LabelSettings_dte16` 配好的字号 + 外观，描述用 RichTextLabel 的主题默认字号。

本脚本守两件事：

1. 字号自适应函数（及二分搜索辅助函数、刷新缓存）已经删干净，
   `RefreshState()` 里不再动名字/描述的字号；
2. 卡名外观（白字 + 黑描边）与「每张卡独立的 LabelSettings」没有被顺手删掉。
"""
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]


def check(condition, message):
    print(f"[{'PASS' if condition else 'FAIL'}] {message}")
    return condition


def main():
    code = (ROOT / "bin" / "cardBase_.cs").read_text(encoding="utf-8")
    scene = (ROOT / "bin" / "cardbase.tscn").read_text(encoding="utf-8")

    refresh = code.split("public void RefreshState()", 1)[1].split(
        "private void BuildAttributePanel()", 1)[0]
    ready = code.split("public override void _Ready()", 1)[1].split(
        "public void SetHqImage(", 1)[0]

    removed_names = (
        "AdjustFontSizeToFit",
        "FindBestFontSizeForLabel",
        "AdjustRichTextFontSizeToFit",
        "FindBestFontSizeForRichText",
        "lastNameText",
        "lastNameLabelSize",
        "fontSizeInitialized",
    )
    results = []

    # --- 1. 字号自适应已删除 ---
    left = [name for name in removed_names if name in code]
    results.append(check(not left,
                         f"名字/描述的字号自适应函数与缓存已全部删除（残留: {left}）"))
    results.append(check('AddThemeFontSizeOverride("normal_font_size"' not in code,
                         "描述不再被强行覆盖 normal_font_size"))
    results.append(check("nameLabel.Text = name;" in refresh,
                         "RefreshState 仍然刷新卡名文字（只是不改字号）"))
    results.append(check(
        'GetNode<RichTextLabel>("description").Text = BuildTraitPrefix() + description;' in refresh,
        "RefreshState 仍然刷新描述文字（只是不改字号）"))

    # --- 2. 场景里的卡名外观仍然在 ---
    name_block = scene[scene.index('id="LabelSettings_dte16"'):
                       scene.index('id="LabelSettings_spis8"')]
    results.append(check("font_size = 23" in name_block,
                         "场景里卡名仍配着固定字号 font_size = 23"))
    results.append(check("outline_size = 2" in name_block
                         and "outline_color = Color(0, 0, 0, 1)" in name_block,
                         "场景里卡名仍配着 outline_size=2 + 黑色描边"))

    # --- 3. 每张卡仍然持有独立的 LabelSettings（别串到别的卡上） ---
    results.append(check("label.LabelSettings = (LabelSettings)label.LabelSettings.Duplicate();" in ready,
                         "_Ready 仍为每张卡复制独立 LabelSettings"))
    results.append(check('"name"' in ready,
                         "name 仍在需要独立 LabelSettings 的标签列表里"))

    failed = results.count(False)
    print(f"\nResult: {len(results) - failed} passed, {failed} failed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
