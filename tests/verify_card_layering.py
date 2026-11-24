#!/usr/bin/env python3
"""卡牌层级（CanvasItem.ZIndex）约定。

实机反馈「起飞的单位不应该挡在手牌上面」时，查出来的东西比预想多：
拾取用的数字（10 / 15 / 20 / 30 / 40 / 100）散在四个文件里各写各的，
其中 `_discardZCounter = 50` 是**确实**会压住手牌的——弃牌动画整段盖在玩家
正要点的牌上面。这个脚本把整条链子钉住，让下一个改层级的人知道上下界在哪。

约定的完整顺序（数字小的在下）：

    场上卡 10 < 阵亡/弃置动画 11..19 < 抬起的卡 12 < 手牌 20 < 手牌悬停 30
        < 选项 UI 40 < 拖拽中的卡 100 < 控制台/顶层 UI 1000

不变式只有一条：**除了拖拽与选项 UI，任何"临时浮起来"的卡都必须低于手牌。**
手牌是玩家随时要点的东西，被盖住就没法操作了。
"""
import re
import sys
from pathlib import Path

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parents[1]
BATTLE = ROOT / "bin" / "battlefield_.cs"
FLYING = ROOT / "core_logic" / "FlyingEffect.cs"
CARD = ROOT / "bin" / "cardBase_.cs"
NOTICE = ROOT / "docs" / "NOTICE.md"

HAND_Z = 20          # 手牌
FIELD_Z = 10         # 场上的普通卡


def check(condition, message):
    print(f"[{'PASS' if condition else 'FAIL'}] {message}")
    return condition


def code_only(cs_text):
    """去掉整行注释。搜「某个写法已经不存在」之前必须剥掉注释——
    说明它被改掉的那段文档本身就会把旧写法写出来。"""
    return "\n".join(line for line in cs_text.split("\n") if not line.strip().startswith("//"))


def main():
    battle = BATTLE.read_text(encoding="utf-8")
    battle_code = code_only(battle)
    flying = FLYING.read_text(encoding="utf-8")
    card_code = code_only(CARD.read_text(encoding="utf-8"))
    results = []

    # ==================== 冒烟：层级数字确实存在 ====================
    print("--- 冒烟：层级基数 ---")
    results.append(check("handCards[i].ZIndex = (i == hoveredIdx) ? 30 : 20;".replace("  ", " ")
                         in battle.replace("  ", " "),
                         "手牌是 20、悬停的 30（这条是整条链子的锚点）"))

    # ==================== ① 抬起的卡必须低于手牌 ====================
    print("\n--- ① 飞掠抬起的卡 ---")
    match = re.search(r"\[Export\] public int TopZIndex = (\d+);", flying)
    results.append(check(match is not None, "TopZIndex 是 Export（调手感不必改代码）"))
    if match:
        top = int(match.group(1))
        results.append(check(top < HAND_Z,
                             f"抬起卡的层级 {top} < 手牌 {HAND_Z}（**绝不能盖住手牌**）"))
        results.append(check(top > FIELD_Z,
                             f"抬起卡的层级 {top} > 场上卡 {FIELD_Z}（要能压住旁边的卡）"))
    results.append(check("source.ZIndex = TopZIndex;" in flying, "播放期间真的应用了这个层级"))
    results.append(check("source.ZIndex = baseZIndex;" in flying, "播完还原回原来的层级"))

    # **还原还不够**：baseZIndex 是攻击开始那一刻的值，而攻击是从拖拽释放发起的
    # （`Attack(cardNowChoose, ...)`），那时卡被抬到 100。光还原等于把 100 永久留下——
    # 表现就是「落回桌面后仍然压在手牌上面」，而且不会自己好。
    results.append(check("if (GetParent() is battlefield_ field) field._displayOrderDirty = true;" in flying,
                         "还原后把显示顺序标脏（层级交还给战场重算，不自己猜一个值）"))
    results.append(check("private int TopZIndex" not in flying.replace("[Export] public int TopZIndex", ""),
                         "没有把场上卡的层级写死在特效里（那样等于同一约定配两处）"))

    # ==================== ② 阵亡/弃置动画：老板要求压在手牌上面 ====================
    print("\n--- ② 阵亡/弃置动画的层级 ---")
    results.append(check("_discardZCounter = 50" not in battle_code,
                         "弃置层级不再从 50 起（50 是压在手牌 20 上面的旧写法）"))
    base = re.search(r"private const int DiscardZBase = (\d+);", battle_code)
    cap = re.search(r"private const int DiscardZMax = (\d+);", battle_code)
    results.append(check(base is not None and cap is not None,
                         "弃置层级区间用常量写出来，不再散落成魔数"))
    if base and cap:
        lo, hi = int(base.group(1)), int(cap.group(1))
        # 老板给的顺序：弃牌动画 > 手牌 > 移动动画 > 场上卡
        results.append(check(lo > HAND_Z,
                             f"弃置层级下限 {lo} > 手牌 {HAND_Z}（弃牌动画压在手牌上面）"))
        results.append(check(hi > HAND_Z and hi < 30,
                             f"弃置层级上限 {hi} 仍低于悬停手牌 30（悬停时看得见）"))

    # 递增必须封顶，否则弃到第 10 张会爬到悬停手牌上面去
    results.append(check("private int NextDiscardZIndex() => Math.Min(_discardZCounter++, DiscardZMax);" in battle,
                         "取层级时封顶（弃到第 10 张也不会爬到悬停手牌上面）"))
    results.append(check("private void ResetDiscardZCounter() => _discardZCounter = DiscardZBase;" in battle,
                         "每批弃置前重置，批内顺序从下往上"))
    results.append(check(battle.count("NextDiscardZIndex()") >= 3,
                         "两条弃置路径都走同一个取号函数（不各写各的）"))
    results.append(check("card.ZIndex = _discardZCounter++;" not in battle,
                         "没有残留的直接自增（那样会绕过封顶）"))
    results.append(check("ResetDiscardZCounter();" in battle,
                         "DiscardUnitsWithStagger 每批重置一次"))

    # ==================== ②b 移动中的卡：压场上、但压不到手牌 ====================
    print("\n--- ②b 移动中的卡 ---")
    results.append(check("public bool isMoving = false;" in card_code,
                         "移动状态标记 isMoving"))
    moving = re.search(r"public const int ZIndexMoving = (\d+);", card_code)
    results.append(check(moving is not None, "移动层级写成常量 ZIndexMoving"))
    if moving:
        z = int(moving.group(1))
        results.append(check(z > FIELD_Z, f"移动中的卡 {z} > 场上卡 {FIELD_Z}（压得住场上的卡）"))
        results.append(check(z < HAND_Z, f"移动中的卡 {z} < 手牌 {HAND_Z}（仍然不挡手牌）"))
    results.append(check("isMoving = true;" in card_code
                         and "state == CardState.inHand" in card_code
                         and "Math.Max(ZIndex, ZIndexMoving)" in card_code,
                         "MoveToPosition 期间抬到移动层级（手牌移动留在手牌层）"))
    results.append(check("ZIndex = previousZIndex;" not in card_code
                         and "state == CardState.inHand ? ZIndexHand : ZIndexField" in card_code,
                         "移动结束按状态回层（手牌 20 / 场上 10），不再恢复移动前的层级"))
    results.append(check("if (isMoving) return;" in card_code
                         and "state == CardState.caught || state == CardState.inplaceAndCaught" in card_code,
                         "setState 同步层级，但移动中与拖拽中不抢"))
    results.append(check("card.isDiscarding || card.isUnderCardEffect || card.isMoving" in battle_code,
                         "战场刷新显示顺序时跳过移动中的卡"))
    results.append(check("state == CardState.inHand ? ZIndexHand" in card_code,
                         "悬停结束/重置视觉时，手牌回到手牌层级而不是被打回 10"))
    # 悬停层级要在「视觉状态没变化」的短路之前设置：否则空转的 SetHover(true) 不补层级
    hover_body = card_code.split("public void SetHover(")[1].split("public void ResetVisualsInstant")[0]
    results.append(check("ZIndex = hover ? 30" in hover_body
                         and hover_body.index("ZIndex = hover ? 30") < hover_body.index("if (isHovering == hover"),
                         "悬停层级先于视觉短路设置（指向的手牌始终在最上层）"))
    results.append(check("public const int ZIndexHand = 20;" in card_code
                         and "public const int ZIndexField = 10;" in card_code,
                         "手牌与场上卡的层级写成具名常量"))

    # ==================== ②c 总顺序：弃牌动画 > 手牌 > 移动 > 场上 ====================
    print("\n--- ②c 老板要求的层级顺序 ---")
    hand = re.search(r"public const int ZIndexHand = (\d+);", card_code)
    if hand:
        hz = int(hand.group(1))
        results.append(check(hz > FIELD_Z, f"手牌 {hz} > 场上卡 {FIELD_Z}（手牌不能被场上的卡盖住）"))
        results.append(check(hz > 15, f"手牌 {hz} > 移动中的卡 15"))
        results.append(check((int(base.group(1)) if base else 21) > hz,
                             "弃牌动画 > 手牌（老板给的顺序）"))

    # ==================== ③ 约定写进了文档 ====================
    print("\n--- ③ 约定有文档可查 ---")
    notice = NOTICE.read_text(encoding="utf-8")
    results.append(check("卡牌层级" in notice and "卡牌层级（`ZIndex`）约定" in notice,
                         "NOTICE.md 里记着整条层级链（下一个改层级的人能查到上下界）"))
    if "卡牌层级（`ZIndex`）约定" in notice:
        section = notice.split("卡牌层级（`ZIndex`）约定", 1)[1]
        results.append(check("弃牌动画" in section and "手牌" in section and "移动中的卡" in section,
                             "文档里写明了老板要求的顺序：弃牌动画 > 手牌 > 移动 > 场上"))
        results.append(check("TopZIndex = 200" in section,
                             "文档提醒「场景值优先于 C# 默认值」这个坑"))

    failed = results.count(False)
    print(f"\nResult: {len(results) - failed} passed, {failed} failed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
