using Godot;
using System.Reflection;
using System.Threading.Tasks;

/// <summary>
/// 战斗 BGM 的「有标记才切」规则回归。
///
/// 规则：`PlayBattleSlot(id)` 只在本关 music.ini 里标了 `battleBGM_<id>` 时才切歌；
/// 没标记就**保持当前音乐**（老板要求：没标记本关音乐的关卡不要换歌），不回退通用槽位。
///
/// 跑法：godot --headless --path . res://tests/battle_music_rule_test.tscn
/// </summary>
public partial class BattleMusicRuleTest : Node
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private int _failed;

    public override void _Ready() => _ = RunAsync();

    private async Task RunAsync()
    {
        var music = MusicManager.Instance;
        Check(music != null, "MusicManager 可用");
        if (music == null)
        {
            GetTree().Quit(1);
            return;
        }

        // 先放世界地图曲，模拟「进战斗前的当前音乐」
        music.PlaySlotNow("world_map");
        await SecondsAsync(0.2f);
        Check(CurrentSlot(music) == "world_map", $"进战斗前放的是 world_map（实际 {CurrentSlot(music)}）");

        // 没标记的关卡：不动当前音乐
        music.PlayBattleSlot("Orsha");
        await SecondsAsync(0.2f);
        Check(CurrentSlot(music) == "world_map", $"没标记的关卡不切歌（实际 {CurrentSlot(music)}）");

        // 有标记的关卡：立刻切到专属曲（柏林 = 歼灭进行曲）
        music.PlayBattleSlot("berlin_final_battle");
        await SecondsAsync(0.2f);
        Check(CurrentSlot(music) == "battleBGM_berlin_final_battle",
              $"有标记的关卡立刻切到专属曲（实际 {CurrentSlot(music)}）");

        music.StopMusic();
        GD.Print(_failed == 0 ? "\nResult: all passed" : $"\nResult: {_failed} failed");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private static string CurrentSlot(MusicManager music)
        => (string)typeof(MusicManager).GetField("currentSlot", Any).GetValue(music);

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
