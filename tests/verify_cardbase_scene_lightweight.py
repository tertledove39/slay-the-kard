#!/usr/bin/env python3
"""cardbase.tscn 不能把字体/图片二进制塞进场景里（编辑器会警告「大型文本资源」）。

历史上卡牌场景里内嵌了两个 FontFile（Franklin Gothic Demi Cond，各 11.7KB 字体数据）
和它们的 15 张字形缓存贴图（256x256 ~ 1024x1024 的 LumAlpha8），场景因此涨到 **9.2 MB**，
Godot 会弹「基于文本的场景体积较大 (8.82 MiB)」的警告，保存/加载都变慢。

修法：把字体数据挪到外部字体资源（现在是 `res://bin/方正大黑_GBK.ttf`，老板指定的卡牌字体），
场景里两个 FontFile 和全部 Image 子资源删掉，只剩 4 个 LabelSettings + 1 条
description 的 `theme_override_fonts/normal_font` 引用。

> 历史：最初曾指向 `res://bin/FRADMCN.TTF`，但它的 `.import` 里 `antialiasing` 在
> 2026-11-14 13:18 被改成 0（旧内嵌字体是 1），会让卡牌文字变成无抗锯齿；后来按老板要求
> 统一换成方正大黑。字体数据全部走外部资源，场景保持 KB 级。

这个测试守三件事：
1. 场景里没有 `PackedByteArray` / FontFile / Image 子资源，体积在 KB 级；
2. 字体走外部资源文件（路径存在），不是内嵌副本；
3. 所有 SubResource / ExtResource 引用都能在文件里找到定义（防止删块时留下悬空引用）。
"""
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]


def check(condition, message):
    print(f"[{'PASS' if condition else 'FAIL'}] {message}")
    return condition


def main():
    scene_path = ROOT / "bin" / "cardbase.tscn"
    text = scene_path.read_text(encoding="utf-8")

    sub_ids = set(re.findall(r'^\[sub_resource type="[^"]+" id="([^"]+)"\]', text, re.M))
    sub_types = re.findall(r'^\[sub_resource type="([^"]+)"', text, re.M)
    ext_ids = set(re.findall(r'^\[ext_resource[^\]]*id="([^"]+)"\]', text, re.M))
    sub_refs = set(re.findall(r'SubResource\("([^"]+)"\)', text))
    ext_refs = set(re.findall(r'ExtResource\("([^"]+)"\)', text))

    results = []
    size = scene_path.stat().st_size
    results.append(check(size < 200_000, f"场景体积在 KB 级（当前 {size} bytes）"))
    results.append(check("PackedByteArray" not in text, "场景里没有嵌入的二进制数据"))
    results.append(check("FontFile" not in sub_types and "Image" not in sub_types,
                         f"没有 FontFile/Image 子资源（当前子资源类型: {sub_types}）"))
    font_ext = re.search(r'^\[ext_resource type="FontFile"[^\]]*path="([^"]+)"', text, re.M)
    results.append(check(font_ext is not None, "字体走外部资源，不是内嵌 FontFile"))
    if font_ext:
        rel = font_ext.group(1).replace("res://", "")
        results.append(check((ROOT / rel).exists(), f"字体资源文件存在（{rel}）"))
    results.append(check("font = ExtResource(" in text, "LabelSettings 的 font 指向外部字体资源"))

    results.append(check(not (sub_refs - sub_ids), f"SubResource 引用都有定义（悬空: {sorted(sub_refs - sub_ids)}）"))
    results.append(check(not (ext_refs - ext_ids), f"ExtResource 引用都有定义（悬空: {sorted(ext_refs - ext_ids)}）"))
    results.append(check(len(sub_types) == 4 and all(t == "LabelSettings" for t in sub_types),
                         "只剩 4 个 LabelSettings 子资源"))

    failed = results.count(False)
    print(f"\nResult: {len(results) - failed} passed, {failed} failed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
