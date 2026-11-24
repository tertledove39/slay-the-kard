using Godot;
using System.Threading.Tasks;

/// <summary>
/// BUGS #72 的行为回归：**带运行时面板的卡牌被 Duplicate() 时不能报错、不能丢子节点**。
///
/// 卡牌在 `_Ready` 里会建 `AttrPanel` / `AttrTooltipPanel`（运行时节点）。以前这些节点
/// 没有显式名字，Godot 给的是自动名 `@Control@123`；`Node.Duplicate()` 内部按名字回查
/// 子节点时对 `@` 开头的名字必然失败，于是卡组查看器每复制一张卡就刷一组：
///
///     Node not found: "@Control@124" (relative to "Control")
///     Child node disappeared while duplicating
///
/// 修法：运行时节点全部显式命名（见 cardBase_.cs 里的 AttrPanelName 等常量）。
/// 这条测试真起引擎、真复制，确认副本里能按名字找到面板，且只有一套。
///
/// 跑法：godot --headless --path . res://tests/card_duplicate_test.tscn
/// </summary>
public partial class CardDuplicateTest : Node
{
    private int _failed;

    public override void _Ready() => _ = RunAsync();

    private async Task RunAsync()
    {
        var scene = ResourceLoader.Load<PackedScene>("res://bin/cardbase.tscn");
        var card = scene.Instantiate<cardBase_>();
        card.traits = UnitTraits.Blitz;   // 让 _Ready 建出属性图标面板
        AddChild(card);
        await FramesAsync(2);

        GD.Print(">>> 复制带运行时面板的卡牌");
        Check(card.GetNodeOrNull<Control>("AttrPanel") != null, "原卡有具名 AttrPanel（不是 @Control@N）");
        Check(card.GetNodeOrNull<Panel>("AttrTooltipPanel") != null, "原卡有具名 AttrTooltipPanel");

        var copy = card.Duplicate() as cardBase_;
        Check(copy != null, "Duplicate() 返回卡牌副本");

        if (copy != null)
        {
            AddChild(copy);
            await FramesAsync(3);

            Check(copy.traits == UnitTraits.Blitz, "副本复制了导出字段（traits）");
            Check(copy.GetNodeOrNull<Control>("AttrPanel") != null,
                  "副本能按名字找到 AttrPanel（修复前是自动名，找不到）");
            Check(copy.GetNodeOrNull<Panel>("AttrTooltipPanel") != null, "副本能按名字找到 AttrTooltipPanel");

            int panels = 0;
            foreach (var child in copy.GetChildren())
            {
                if (child.Name == "AttrPanel") panels++;
            }
            Check(panels == 1, $"副本只有一套 AttrPanel，没叠两层（实际 {panels}）");
            copy.QueueFree();
        }

        card.QueueFree();
        await FramesAsync(2);

        GD.Print(_failed == 0 ? "\nResult: all passed" : $"\nResult: {_failed} failed");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private async Task FramesAsync(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(bool ok, string message)
    {
        if (!ok) _failed++;
        GD.Print($"[{(ok ? "PASS" : "FAIL")}] {message}");
    }
}
