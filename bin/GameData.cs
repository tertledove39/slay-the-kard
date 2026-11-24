using Godot;

/// <summary>
/// 玩家可改的数据文件（.ini）的路径解析。
///
/// 规则：**优先用 exe 旁边的真实文件**（玩家可以改），没有才回退到 `res://`
/// （pck 内的默认值）。这样既保证「缺数据也能跑」，又保证「玩家改了外面那份就生效」。
///
/// - 编辑器里 `OS.GetExecutablePath()` 指向 Godot 编辑器，exe 目录不会有这些文件，
///   自动回退到 `res://`，行为不变。
/// - 导出版里 exe 目录就是玩家看到的目录，`bin/cards/configs` 下的文件优先。
/// </summary>
public static class GameData
{
    public static string Resolve(string resPath)
    {
        if (string.IsNullOrEmpty(resPath) || !resPath.StartsWith("res://"))
            return resPath;

        string relative = resPath.Substring("res://".Length);
        string external = OS.GetExecutablePath().GetBaseDir().PathJoin(relative);
        return Godot.FileAccess.FileExists(external) ? external : resPath;
    }

    /// <summary>读文本：先 exe 旁边的玩家文件，再 pck 默认值。失败返回 null。</summary>
    public static string ReadText(string resPath)
    {
        string path = Resolve(resPath);
        if (!Godot.FileAccess.FileExists(path)) return null;
        using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
        return file?.GetAsText();
    }
}
