#!/usr/bin/env python3
"""卡牌卡面图（icon）用 TextureRect，不再是 Sprite2D。

原来 cardbase.tscn 里的 icon 是 Sprite2D（position=(90,93)，按纹理原始大小居中画出），
现在统一成 TextureRect：位置/尺寸由 offset 决定，纹理铺满卡面的美术区
（178x108），避免 190/194 宽的卡图溢出 180 宽的卡框。

注意两个容易踩的点：

- TextureRect 是 Control，默认 `mouse_filter = Stop`，会吃掉拖拽/点击事件，
  所以必须显式 `mouse_filter = 2`（Ignore）；
- TextureRect 默认 `expand_mode` 会按纹理撑出最小尺寸；`stretch_mode` 则决定缩放方式：
  `0` / SCALE 直接拉满不留边（选它是因为 6 张卡图比例 1.53~1.58 ≠ 178:108，
  用 `5` / KEEP_ASPECT_CENTERED 会左右留 4~6px 的边框），
  `1` / TILE 完全不缩放（图大会被裁、图小平铺，不能选）。

已知遗留：`预备役`、`装甲列车_r` 等 PNG 本身四周还带 1~3px 透明像素，
这部分要靠素材归一化才能消掉，场景参数管不到。

> 2026-11-14：上面这 8 张卡图的透明边已裁掉（原图备份在
> `../easikard_debug_cardart_backup_20261114/`）。本测试顺带检查 INI 引用的
> 所有卡图都不再带整圈透明边，免得以后换图又带回来。
"""
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]


def check(condition, message):
    print(f"[{'PASS' if condition else 'FAIL'}] {message}")
    return condition


def referenced_icons():
    refs = set()
    for ini in ("cards/card.ini", "cards/enemyTurn.ini"):
        path = ROOT / ini
        if not path.exists():
            continue
        for line in path.read_text(encoding="utf-8", errors="ignore").splitlines():
            m = re.match(r"^\s*icon\s*=\s*(.+?)\s*$", line)
            if m:
                refs.add(m.group(1).replace("res://", "").strip())
    return refs


def icons_with_transparent_border():
    """返回 [(路径, 尺寸, alpha bbox)]；没装 Pillow 时返回 None。"""
    try:
        from PIL import Image
    except ImportError:
        return None
    bad = []
    for rel in sorted(referenced_icons()):
        path = ROOT / rel
        if not path.exists():
            continue
        im = Image.open(path).convert("RGBA")
        w, h = im.size
        bbox = im.getchannel("A").getbbox()
        if bbox is not None and bbox != (0, 0, w, h):
            bad.append((rel, (w, h), bbox))
    return bad


def main():
    scene = (ROOT / "bin" / "cardbase.tscn").read_text(encoding="utf-8")
    code = (ROOT / "bin" / "cardBase_.cs").read_text(encoding="utf-8")

    icon_start = scene.index('[node name="icon" type=')
    icon_block = scene[icon_start:scene.index('[node name="unitType"', icon_start)]
    refresh = code.split("public void RefreshState()", 1)[1].split(
        "private void BuildAttributePanel()", 1)[0]

    results = []
    results.append(check('[node name="icon" type="TextureRect" parent="."' in icon_block,
                         "icon 节点已换成 TextureRect"))
    results.append(check('texture = ExtResource("3_q3cvq")' in icon_block,
                         "icon 节点仍然带着默认卡面纹理"))
    results.append(check("mouse_filter = 2" in icon_block,
                         "icon 的 mouse_filter = Ignore（不抢拖拽/点击）"))
    # 编辑器保存时会省略等于默认值的属性（stretch_mode 的默认值就是 0 = SCALE），
    # 所以「没写」和「写 0」等价；这里只拒绝 1（平铺）/5（等比留边）这些错的值。
    stretch = re.search(r"^stretch_mode = (\d+)$", icon_block, re.M)
    results.append(check("expand_mode = 1" in icon_block
                         and (stretch is None or stretch.group(1) == "0"),
                         "icon 不撑尺寸、用 SCALE 铺满美术区（0 = 默认值，不留边/不裁切）"))
    results.append(check("offset_left = 1.0" in icon_block
                         and "offset_top = 39.0" in icon_block
                         and "offset_right = 179.0" in icon_block
                         and "offset_bottom = 147.0" in icon_block,
                         "icon 的 rect 覆盖原美术区 (1,39)-(179,147)"))

    results.append(check('GetNode<TextureRect>("icon")' in code,
                         "cardBase_.cs 按 TextureRect 取 icon 节点"))
    results.append(check('GetNode<Sprite2D>("icon")' not in code,
                         "没有残留的 Sprite2D icon 查找"))
    results.append(check("iconRect.Texture = ResourceManager.Instance?.GetTexture(IconPath)" in refresh,
                         "RefreshState 仍按 IconPath 加载卡面图"))
    results.append(check("iconRect.Visible = !isHeadquarters" in refresh,
                         "总部卡仍然隐藏 icon"))

    other = []
    for path in ROOT.rglob("*.cs"):
        if "addons" in path.parts:
            continue
        text = path.read_text(encoding="utf-8", errors="ignore")
        if 'GetNode<Sprite2D>("icon")' in text:
            other.append(path.relative_to(ROOT).as_posix())
    results.append(check(not other, f"没有其他脚本按 Sprite2D 取卡面图（{other}）"))

    borders = icons_with_transparent_border()
    if borders is None:
        print("[SKIP] 未安装 Pillow，跳过卡图透明边检查")
    else:
        results.append(check(not borders, f"INI 引用的卡图四周都没有透明边（{borders}）"))

    failed = results.count(False)
    print(f"\nResult: {len(results) - failed} passed, {failed} failed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
