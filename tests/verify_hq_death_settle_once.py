#!/usr/bin/env python3
"""打死敌方总部时游戏不能卡死（BUGS #71）。

现象：把柏林（敌方总部）打到 -4 后游戏直接冻住。日志里 `WarnIfDeathSkippedByGate`
和 `总部 berlin 的血在本轮结算里降到 ≤ 0，随后被治疗回 -4` 刷了 **11 万条**，
最后一行停在 `CheckIfAnyUnitDiedAsync` 的 `do/while` 里。

链条：

    ProcessDeadUnitsOnceAsync 里为了修 BUGS #70（「先挨打、后回血」）记了一份
    `hqWasLethal = 所有 isHq 且防御 ≤ 0 的总部`

    第一次结算：Berlin 进 deadUnits → ProcessDeadUnitAsync → state 打成 destroyed
                但节点还要在 cardInPlaces 里停一拍播死亡动画
    第二轮循环：hqWasLethal **又**把 Berlin 算进来（没有 state 过滤）
                → 补进 deadUnits → 再次 ProcessDeadUnitAsync → deathCheckRequested 又为真
    → do/while 永远出不来，主线程被占满 → 游戏卡死

修法（两层）：
1. `hqWasLethal` 只统计 `state == placed` 的总部；补录循环里再挡一次；
2. `CheckIfAnyUnitDiedAsync` 维护一个「本次检查已结算过」的 HashSet，
   同一张卡在一次顶层检查里只结算一次——就算以后又冒出别的补录路径，也循环不出去。

顺带：`WarnIfDeathSkippedByGate` / `WarnIfHqShouldHaveDied` 原来只要
「闸门=1 且有单位 ≤ 0」就报，正常一次攻击动画期间就会误报；现在要求闸门
连续关闭超过 `DeathCheckGateWarnSeconds` 才报。

行为回归：`tests/death_gate_hang_test.tscn`（甲/乙/丙）+ `tests/hq_death_test.tscn`（丁），
两条都会在 headless 下真跑并打印 `Result: all passed`。
"""
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]


def check(condition, message):
    print(f"[{'PASS' if condition else 'FAIL'}] {message}")
    return condition


def body_of(source, signature):
    start = source.index(signature)
    brace = source.index("{", start)
    depth = 0
    for index in range(brace, len(source)):
        if source[index] == "{":
            depth += 1
        elif source[index] == "}":
            depth -= 1
            if depth == 0:
                return source[start:index + 1]
    raise AssertionError(f"大括号不配平: {signature}")


def strip_comments(text):
    return "\n".join(line.split("//")[0] for line in text.splitlines())


def main():
    code = strip_comments((ROOT / "bin" / "battlefield_.cs").read_text(encoding="utf-8"))
    results = []

    # --- 一、hqWasLethal 只统计还活着的总部 ---
    process = body_of(code, "private async Task ProcessDeadUnitsOnceAsync(HashSet<cardBase_> processedThisCheck)")
    hq_block = process[process.index("var hqWasLethal"):process.index("foreach (var card in allCards)")]
    results.append(check("c.getState() == CardState.placed" in hq_block,
                         "hqWasLethal 只收 state == placed 的总部（否则死亡中的总部会被反复补录）"))

    results.append(check("if (hq.getState() != CardState.placed) continue;" in process,
                         "补录循环里再挡一次（state 已变 destroyed 的不重复结算）"))

    # --- 二、一次顶层检查里每张卡只结算一次 ---
    died = body_of(code, "async Task CheckIfAnyUnitDiedAsync()")
    results.append(check("var processedThisCheck = new HashSet<cardBase_>();" in died,
                         "顶层检查维护「本次已结算」集合"))
    results.append(check("await ProcessDeadUnitsOnceAsync(processedThisCheck);" in died,
                         "每轮把集合传下去"))
    results.append(check(".Where(processedThisCheck.Add)" in process,
                         "deadUnits 也按该集合去重（循环的硬保险）"))
    results.append(check("if (!processedThisCheck.Add(hq)) continue;" in process,
                         "总部补录同样过集合（BUGS #70 的修复不因此失效）"))

    # --- 三、闸门告警不再把正常动画当卡死 ---
    results.append(check("private const int DeathCheckGateWarnSeconds" in code,
                         "误报阈值是命名常量"))
    results.append(check("Time.GetTicksMsec() - _deathCheckPausedSinceMsec"
                         in died and "DeathCheckGateWarnSeconds * 1000UL" in died,
                         "只有闸门关闭超过阈值才调用两个警告（正常攻击动画不刷屏）"))
    warn_pos = died.index("DeathCheckGateWarnSeconds * 1000UL")
    results.append(check(died.index("WarnIfHqShouldHaveDied();") > warn_pos
                         and died.index("WarnIfDeathSkippedByGate();") > warn_pos,
                         "两条警告都在阈值判断之后"))

    # --- 四、BUGS #70 的修复不能被这次改动弄丢 ---
    results.append(check("hqWasLethal" in process and "被治疗回" in process,
                         "「先挨打、后回血」的总部仍然会被补进待处理列表（BUGS #70）"))
    results.append(check("ProcessDeadUnitAsync(deadUnit)" in process,
                         "死亡处理仍走唯一入口 ProcessDeadUnitAsync"))

    failed = results.count(False)
    print(f"\nResult: {len(results) - failed} passed, {failed} failed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
