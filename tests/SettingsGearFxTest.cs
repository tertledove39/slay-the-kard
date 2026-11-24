using Godot;
using System;
using System.Threading.Tasks;

/// <summary>
/// 齿轮设置按钮的**行为**验收：悬停 1.05x、按下 0.95x 并快速转一圈、松开/移出回 1x。
///
/// `tests/verify_settings_gear_button.py` 只管「代码长成该有的样子」，
/// 这里真起引擎、真发信号，确认 Tween 真的把 Button 的 scale / rotation 动到了。
///
/// 跑法：godot --headless --path . res://tests/settings_gear_fx_test.tscn
/// </summary>
public partial class SettingsGearFxTest : Node
{
    private int _failed;

    public override void _Ready() => _ = RunAsync();

    private async Task RunAsync()
    {
        var button = new TextureButton { Name = "GearButton", Size = new Vector2(48, 48) };
        AddChild(button);
        UiButtonFx.Attach(button);
        await FramesAsync(2);

        GD.Print(">>> 悬停 1.05x / 按下 0.95x + 转一圈 / 松开回 1x");
        Check(Mathf.Abs(button.PivotOffset.X - 24f) < 0.01f
              && Mathf.Abs(button.PivotOffset.Y - 24f) < 0.01f,
              $"绕按钮中心（pivot={button.PivotOffset}）");
        Check(Mathf.Abs(button.Scale.X - 1f) < 0.01f, $"初始 1x（实际 {button.Scale.X:0.000}）");

        button.EmitSignal(Control.SignalName.MouseEntered);
        await SecondsAsync(0.25f);
        Check(Mathf.Abs(button.Scale.X - UiButtonFx.HoverScale) < 0.02f,
              $"悬停 → {UiButtonFx.HoverScale:0.00}x（实际 {button.Scale.X:0.000}）");

        button.EmitSignal(BaseButton.SignalName.ButtonDown);
        await SecondsAsync(0.2f);
        Check(Mathf.Abs(button.Scale.X - UiButtonFx.DownScale) < 0.02f,
              $"按下 → {UiButtonFx.DownScale:0.00}x（实际 {button.Scale.X:0.000}）");
        Check(Mathf.Abs(button.Rotation) > 0.5f, $"按下时在快速旋转（角度 {button.Rotation:0.00} rad）");

        button.EmitSignal(BaseButton.SignalName.ButtonUp);
        button.EmitSignal(Control.SignalName.MouseExited);
        await SecondsAsync(0.9f);
        Check(Mathf.Abs(button.Scale.X - 1f) < 0.02f, $"松开/移出 → 回到 1x（实际 {button.Scale.X:0.000}）");
        Check(Mathf.Abs(button.Rotation) < 0.01f, $"转完一整圈后角度归零（实际 {button.Rotation:0.000} rad）");

        // 第二段：spinOnPress:false（卡组 / 军需处）——按下只缩小，不旋转。
        GD.Print(">>> spinOnPress:false：按下 0.95x 但不旋转");
        var plain = new TextureButton { Name = "PlainButton", Size = new Vector2(48, 48) };
        AddChild(plain);
        UiButtonFx.Attach(plain, spinOnPress: false);
        await FramesAsync(2);

        plain.EmitSignal(BaseButton.SignalName.ButtonDown);
        await SecondsAsync(0.2f);
        Check(Mathf.Abs(plain.Scale.X - UiButtonFx.DownScale) < 0.02f,
              $"按下 → {UiButtonFx.DownScale:0.00}x（实际 {plain.Scale.X:0.000}）");
        Check(Mathf.Abs(plain.Rotation) < 0.001f,
              $"不旋转（角度 {plain.Rotation:0.000} rad）");
        plain.EmitSignal(BaseButton.SignalName.ButtonUp);
        await SecondsAsync(0.2f);

        GD.Print(_failed == 0 ? "\nResult: all passed" : $"\nResult: {_failed} failed");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private async Task SecondsAsync(float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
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
