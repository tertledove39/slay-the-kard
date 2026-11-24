using Godot;
using System.Threading.Tasks;

/// <summary>
/// 设置面板的进出场动画回归：**从屏幕下方飞入，关闭时滑回下方并淡出**。
///
/// `PauseMenu.PlayFlyIn` 把 `Panel.Position` 先挪到「静止位置 + 一屏高度」，
/// 再用 0.45s 的 Cubic-Out 补间拉回来；`StartExit` 反过来：0.3s Cubic-In 滑回屏幕下方、
/// 背景淡出，`tween.Finished` 之后才释放节点。这条测试真起场景，确认：
///   1. 刚 _Ready 时面板在屏幕外（y 明显大于视口高度）；
///   2. 约 0.7 秒后停在场景里写的静止位置；
///   3. 背景压暗同时从透明淡入；
///   4. Close() 后面板开始下滑、背景变淡，等动画播完节点才被释放。
///
/// 跑法：godot --headless --path . res://tests/settings_panel_flyin_test.tscn
/// </summary>
public partial class SettingsPanelFlyInTest : Node
{
    private int _failed;

    public override void _Ready() => _ = RunAsync();

    private async Task RunAsync()
    {
        var scene = ResourceLoader.Load<PackedScene>("res://bin/pause_menu.tscn");
        if (scene?.Instantiate() is not PauseMenu menu)
        {
            GD.Print("[FAIL] pause_menu.tscn 没实例化成 PauseMenu");
            GetTree().Quit(1);
            return;
        }
        AddChild(menu);

        var panel = menu.GetNode<Control>("Panel");
        var dim = menu.GetNode<ColorRect>("Dim");

        GD.Print(">>> 进场：面板从屏幕下方飞入");
        Check(panel.Position.Y > 900f, $"刚打开时面板在屏幕外（y={panel.Position.Y:0}）");
        Check(dim.Modulate.A < 0.1f, $"背景还没淡入（alpha={dim.Modulate.A:0.00}）");

        await SecondsAsync(0.7f);

        Check(panel.Position.Y < 200f, $"0.7 秒后面板已飞到静止位置（y={panel.Position.Y:0}）");
        Check(dim.Modulate.A > 0.95f, $"背景已淡入（alpha={dim.Modulate.A:0.00}）");

        GD.Print(">>> 出场：面板滑回屏幕下方并淡出，播完才释放");
        float restY = panel.Position.Y;
        menu.Close();
        await SecondsAsync(0.12f);
        Check(panel.Position.Y > restY + 5f, $"面板正在下滑（y={panel.Position.Y:0}）");
        Check(dim.Modulate.A < 0.95f, $"背景正在淡出（alpha={dim.Modulate.A:0.00}）");

        await SecondsAsync(0.5f);
        Check(!GodotObject.IsInstanceValid(menu), "出场动画播完后菜单才被释放");

        GD.Print(_failed == 0 ? "\nResult: all passed" : $"\nResult: {_failed} failed");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private async Task SecondsAsync(float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
    }

    private void Check(bool ok, string message)
    {
        if (!ok) _failed++;
        GD.Print($"[{(ok ? "PASS" : "FAIL")}] {message}");
    }
}
