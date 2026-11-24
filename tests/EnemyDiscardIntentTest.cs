using Godot;
using System.Reflection;
using System.Threading.Tasks;

/// <summary>
/// 敌方意图「随机弃置友方N张卡」的行为回归。
///
/// `enemyTurn.ini` 里的行动来源卡是**敌方总部**：如果写 `DiscardRandomly(i)`，
/// 旧指令会按来源阵营去弃敌方自己的（空）手牌 —— 对玩家毫无影响，而且不报任何错。
/// 所以战役行动必须用 `DiscardPlayerRandomly(i)`。这条测试真起一场奥尔沙战斗，
/// 自动点掉换牌界面，再拿敌方总部当发起者执行效果，确认：
///   1. `DiscardPlayerRandomly(2)` 真的把玩家的手牌从 N 弃到 N-2；
///   2. 旧 `DiscardRandomly(2)` 在敌方来源下仍然不动玩家的手牌（老卡语义不受影响）。
///
/// 跑法：godot --headless --path . res://tests/enemy_discard_intent_test.tscn
/// </summary>
public partial class EnemyDiscardIntentTest : Node
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private int _failed;

    public override void _Ready() => _ = RunAsync();

    private async Task RunAsync()
    {
        // 走战役模式，让战斗读奥尔沙的敌方行动脚本（t3/t6/t9/t12 都是弃牌）
        BattleStateManager.IsCampaignMode = true;
        BattleStateManager.SelectedEnemy = "Orsha";
        BattleStateManager.Hp = 5;

        var scene = ResourceLoader.Load<PackedScene>("res://bin/battleField.tscn");
        if (scene?.Instantiate() is not battlefield_ field)
        {
            GD.Print("[FAIL] battleField.tscn 没实例化成 battlefield_");
            GetTree().Quit(1);
            return;
        }

        // 让出一帧再挂战场：直接在本节点 _Ready 里 AddChild 时树仍在建子节点，
        // 战斗内部往 root 上挂换牌界面会失败（add_child: parent busy）。
        await FramesAsync(2);
        AddChild(field);

        // 等起手抽牌落地，再自动点掉换牌界面（headless 里没人点按钮）
        var screen = await WaitForMulliganAsync();
        Check(screen != null, "换牌界面出现了");
        if (screen != null)
        {
            var confirm = screen.GetNodeOrNull<Button>("ConfirmButton");
            Check(confirm != null, "换牌界面有确认按钮");
            confirm?.EmitSignal(BaseButton.SignalName.Pressed);
            // 等换牌动画把牌还回手牌
            await FramesAsync(180);
        }

        var player1 = (Player)field.GetType().GetField("player1", Any).GetValue(field);
        int before = player1.GetCardsInHand().Count;
        GD.Print($">>> 换牌结束，手牌：{before} 张");
        Check(before > 0, $"手牌非空（{before} 张），可以验证弃牌");

        // 敌方意图：随机弃置玩家 2 张（来源卡 = 敌方总部）
        await field.EnemyExecuteEffect("DiscardPlayerRandomly(2)");
        // 弃牌是逐张播动画的异步流程，等手牌真的少 2 张（最多等 10 秒）
        await WaitUntilAsync(() => player1.GetCardsInHand().Count <= before - 2, 600);
        int after = player1.GetCardsInHand().Count;
        Check(before - after == 2, $"DiscardPlayerRandomly(2) 弃掉 2 张（{before} -> {after}）");

        // 旧指令在敌方来源下不能动玩家的牌（语义保留给「自己弃自己」的玩家卡）
        int beforeOld = after;
        await field.EnemyExecuteEffect("DiscardRandomly(2)");
        await FramesAsync(40);
        int afterOld = player1.GetCardsInHand().Count;
        Check(afterOld == beforeOld, $"旧 DiscardRandomly 在敌方来源下不动玩家手牌（{beforeOld} -> {afterOld}）");

        Free(field);
        GD.Print(_failed == 0 ? "\nResult: all passed" : $"\nResult: {_failed} failed");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private async Task<MulliganScreen> WaitForMulliganAsync()
    {
        for (int i = 0; i < 240; i++)
        {
            var screen = FindMulligan(GetTree().Root);
            if (screen != null) return screen;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        return null;
    }

    private static MulliganScreen FindMulligan(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is MulliganScreen screen) return screen;
            var found = FindMulligan(child);
            if (found != null) return found;
        }
        return null;
    }

    private async Task FramesAsync(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task WaitUntilAsync(System.Func<bool> condition, int maxFrames)
    {
        for (int i = 0; i < maxFrames; i++)
        {
            if (condition()) return;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private void Free(battlefield_ field)
    {
        RemoveChild(field);
        field.QueueFree();
    }

    private void Check(bool ok, string message)
    {
        if (!ok) _failed++;
        GD.Print($"[{(ok ? "PASS" : "FAIL")}] {message}");
    }
}
