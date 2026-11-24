using Godot;

/// <summary>
/// 导出环境冒烟测试：检查 8 个玩家可改的 .ini 是否能在**导出后的游戏**里读到。
///
/// 场景被临时设成 main_scene，导出到临时目录、把 ini 以散装形式放到 exe 旁边，
/// 再 `--headless` 跑一次；用来验证 `res://` 的「pck → exe 目录」两级查找确实生效
/// （玩家改 ini 的方案就依赖它）。
/// </summary>
public partial class ExportDataSmokeTest : Node
{
    private static readonly string[] Paths =
    {
        "res://bin/AreaPool.ini",
        "res://bin/deck.ini",
        "res://bin/event.ini",
        "res://bin/setting.ini",
        "res://bin/timesList.ini",
        "res://cards/card.ini",
        "res://cards/enemyTurn.ini",
        "res://configs/music.ini",
    };

    public override void _Ready()
    {
        int missing = 0;
        foreach (string path in Paths)
        {
            bool exists = Godot.FileAccess.FileExists(path);
            string detail = "";
            if (exists)
            {
                using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
                detail = file == null ? "open=null" : $"open=ok bytes={file.GetLength()}";
            }
            GD.Print($"[{(exists ? "PASS" : "FAIL")}] {path} {detail}");
            if (!exists) missing++;
        }

        GD.Print($"Result: {(missing == 0 ? "all passed" : $"{missing} missing")}");
        GetTree().Quit(missing == 0 ? 0 : 1);
    }
}
