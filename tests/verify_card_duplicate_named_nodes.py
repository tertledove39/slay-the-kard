#!/usr/bin/env python3
"""卡牌运行时节点必须有**显式名字**，否则 Duplicate() 会刷一屏错误（BUGS #72）。

现象：世界地图点「卡组」时控制台大量输出

    E 0:00:17:261 NativeCalls.cs:3366 @ ... Node not found: "@Control@124" (relative to "Control")
    E 0:00:17:262 ... Child node disappeared while duplicating.

`DisplayCard.Display()` 用 `card.Duplicate()` 给每张卡做展示副本。卡牌在 `_Ready`
里会建 `AttrPanel` / `AttrTooltipPanel` 等运行时节点；新建时不写 `Name` 的话，Godot
给的是自动名 `@Control@123`，而 `Node.Duplicate()` 内部会**按名字回查子节点**——
`@` 开头的自动名回查必然失败，于是复制一张刷一组错误，副本里的面板也可能丢。

修法：
1. 运行时节点全部显式命名（AttrPanel / AttrTooltipPanel / AttrTooltipLabel /
   AttrBg{i} / AttrIcon{i} / AttrMore）；
2. 复制体 `_Ready` 会带着原卡的面板——先认领（`_attrPanel ??= GetNodeOrNull(...)`），
   清旧面板时先 `RemoveChild` 再 `QueueFree`，避免同名重建被自动改名，也避免叠两层。

真跑回归：`tests/card_duplicate_test.tscn`（打印 `Result: all passed`）。
"""
from pathlib import Path
import re
import sys

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parents[1]


def check(condition, message):
    print(f"[{'PASS' if condition else 'FAIL'}] {message}")
    return condition


def main():
    code = (ROOT / "bin" / "cardBase_.cs").read_text(encoding="utf-8")
    results = []

    # --- 一、名字常量 ---
    for const, value in (("AttrPanelName", "AttrPanel"),
                         ("AttrTooltipPanelName", "AttrTooltipPanel"),
                         ("AttrTooltipLabelName", "AttrTooltipLabel")):
        results.append(check(f'private const string {const} = "{value}";' in code,
                             f"运行时节点名是常量（{const} = {value}）"))

    # --- 二、所有运行时节点都带名字 ---
    for ctor in ("new Control { Name = AttrPanelName }",
                 "new Panel { Name = AttrTooltipPanelName }",
                 "new Label { Name = AttrTooltipLabelName }",
                 'new ColorRect { Name = $"AttrBg{i}" }',
                 'new TextureRect { Name = $"AttrIcon{i}" }',
                 'new Label { Name = "AttrMore" }'):
        results.append(check(ctor in code, f"具名创建：{ctor}"))

    results.append(check('hoverHighlight.Name = "HoverHighlight";' in code,
                         "HoverHighlight 仍然是具名节点"))

    unnamed = re.findall(r"new (?:Control|Panel|Label|TextureRect|ColorRect)\(\);", code)
    results.append(check(unnamed == ["new Panel();"],
                         f"除了随后会被命名的 hoverHighlight，没有其它匿名节点（实际 {unnamed}）"))

    # --- 三、复制体认领旧面板 + 先摘出树再释放 ---
    results.append(check("_attrPanel ??= GetNodeOrNull<Control>(AttrPanelName);" in code,
                         "复制体认领 AttrPanel"))
    results.append(check("_attrTooltipPanel ??= GetNodeOrNull<Panel>(AttrTooltipPanelName);" in code,
                         "复制体认领 AttrTooltipPanel"))
    results.append(check("_attrTooltipLabel ??= _attrTooltipPanel?.GetNodeOrNull<Label>(AttrTooltipLabelName);" in code,
                         "复制体认领 AttrTooltipLabel"))

    clear = code[code.index("// 清除旧面板和tooltip"):code.index("var attrs = newAttrs;")]
    panel_block = clear[clear.index("if (_attrPanel != null)"):clear.index("if (_attrTooltipPanel != null)")]
    tooltip_block = clear[clear.index("if (_attrTooltipPanel != null)"):]
    results.append(check(panel_block.index("RemoveChild(_attrPanel)") < panel_block.index("QueueFree()"),
                         "清 AttrPanel：先 RemoveChild 再 QueueFree（避免同名重建被改名）"))
    results.append(check(tooltip_block.index("RemoveChild(_attrTooltipPanel)") < tooltip_block.index("QueueFree()"),
                         "清 AttrTooltipPanel：同样先摘出树再释放"))

    # --- 四、行为回归在场 ---
    results.append(check((ROOT / "tests" / "CardDuplicateTest.cs").exists()
                         and (ROOT / "tests" / "card_duplicate_test.tscn").exists(),
                         "真跑的回归（tests/card_duplicate_test.tscn）在场"))

    failed = results.count(False)
    print(f"\nResult: {len(results) - failed} passed, {failed} failed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
