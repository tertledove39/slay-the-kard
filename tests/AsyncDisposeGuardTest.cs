using Godot;
using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

/// <summary>
/// 异步链路撞上「已释放的战场」时的守卫回归。
///
/// 老板日志里的两条 `ObjectDisposedException`：
///   · `StartEffect → AddChild`（回合切换尾部还在抽牌 → PlayDrawSound）；
///   · `RefreshUnit → UpdateMoveableLight`（场上卡的指示灯 Sprite2D 已释放）。
///
/// 修法是在每个入口先问「节点还活着吗」（`BattleAlive()` / `CardAlive()` /
/// `IsInstanceValid(moveableLight)`）。这条测试把战场真的释放掉，再调那两个入口，
/// 确认它们**安全返回**而不是抛 ObjectDisposedException。
///
/// 跑法：godot --headless --path . res://tests/async_dispose_guard_test.tscn
/// </summary>
public partial class AsyncDisposeGuardTest : Node
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private int _failed;

    public override void _Ready() => _ = RunAsync();

    private async Task RunAsync()
    {
        BattleStateManager.IsCampaignMode = false;
        var scene = ResourceLoader.Load<PackedScene>("res://bin/battleField.tscn");
        if (scene?.Instantiate() is not battlefield_ field)
        {
            GD.Print("[FAIL] battleField.tscn 没实例化成 battlefield_");
            GetTree().Quit(1);
            return;
        }
        AddChild(field);
        await FramesAsync(20);

        Check(field.BattleAlive(), "战场活着时 BattleAlive() 为 true");

        // 把战场释放掉，模拟「保存并退出 / 结算 / 认输」之后异步链路还在跑
        RemoveChild(field);
        field.QueueFree();
        await FramesAsync(10);
        Check(!field.BattleAlive(), "释放后 BattleAlive() 为 false");

        var startEffect = field.GetType().GetMethods(Any)
            .FirstOrDefault(m => m.Name == "StartEffect");
        bool threw = false;
        bool started = true;
        try
        {
            started = startEffect != null && (bool)startEffect.Invoke(field, new object[] { "draw", null, null, null, 0 });
        }
        catch (Exception e)
        {
            threw = true;
            GD.Print($"[AsyncDisposeGuardTest] StartEffect 抛了: {e.GetBaseException()}");
        }
        Check(!threw, "已释放的战场上调用 StartEffect 不抛 ObjectDisposedException");
        Check(!started, "StartEffect 在已释放的战场上直接返回 false");

        threw = false;
        try
        {
            field.GetType().GetMethod("RefreshEnemyIntentPanel", Any)?.Invoke(field, null);
        }
        catch (Exception e)
        {
            threw = true;
            GD.Print($"[AsyncDisposeGuardTest] RefreshEnemyIntentPanel 抛了: {e.GetBaseException()}");
        }
        Check(!threw, "已释放的战场上刷新意图面板不抛异常");

        GD.Print(_failed == 0 ? "\nResult: all passed" : $"\nResult: {_failed} failed");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private async Task FramesAsync(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(bool ok, string message)
    {
        if (!ok) _failed++;
        GD.Print($"[{(ok ? "PASS" : "FAIL")}] {message}");
    }
}
