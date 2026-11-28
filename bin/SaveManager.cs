using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 存档 / 读档。**单存档位**：导出版落在 **exe 同目录的 `save.cfg`**（方便玩家备份），
/// 编辑器里落在**工程根目录的 `save.cfg`**；旧版 user:// 档只读出来迁移，不再写入。
///
/// 存的是 <see cref="BattleStateManager"/> 里的**本局进度**，外加一个战斗 id
/// （`SelectedEnemy`，如 `berlin`）——读档时靠它决定「直接进这场战斗」还是「回世界地图」：
///
/// | 存档时的处境 | `SelectedEnemy` | `InBattle` | 读档后 |
/// |---|---|---|---|
/// | 战斗中按「保存并退出」 | 那一场的敌人预设 | `1` | **直接重新进这场战斗** |
/// | 世界地图按「保存并退出」 | 上一次的残留值 | `0` | 回世界地图 |
///
/// **战斗内的棋盘不还原**（手牌、场上单位、指挥点）：存档只记 id，读档是**重新打这一场**。
///
/// 目录/卡组/烈度这些「配置」不进存档——它们由 `card.ini` / `deck.ini` / `AreaPool.ini`
/// 决定，每次开局重新解析（见 `BattleStateManager.IsCardDataCached`）。
/// </summary>
public static class SaveManager
{
    /// <summary>存档文件名：导出版放在 exe 旁边，编辑器放在工程根目录。</summary>
    private const string SaveFileName = "save.cfg";
    /// <summary>只用于读取/迁移旧版存档，不再写入 user://。</summary>
    private const string LegacyUserSavePath = "user://save.cfg";

    /// <summary>游戏目录（导出版 exe 同目录 / 编辑器工程根目录）的存档路径。</summary>
    private static string GameSavePath =>
        OS.HasFeature("editor")
            ? ProjectSettings.GlobalizePath("res://" + SaveFileName)
            : OS.GetExecutablePath().GetBaseDir().PathJoin(SaveFileName);

    /// <summary>当前唯一写入位置：游戏目录，不再写 user://。</summary>
    private static string PreferredSavePath => GameSavePath;

    /// <summary>
    /// 实际存在的存档：优先游戏目录；旧版 user://save.cfg 只读出来迁移，不再写入。
    /// 没有档返回 null。
    /// </summary>
    private static string ExistingSavePath()
    {
        if (Godot.FileAccess.FileExists(PreferredSavePath)) return PreferredSavePath;
        if (Godot.FileAccess.FileExists(LegacyUserSavePath)) return LegacyUserSavePath;
        return null;
    }
    private const string ProgressSection = "progress";
    private const string AreaSection = "area";
    private const string IntensitySection = "intensity";
    private const string StoreSection = "store";

    /// <summary>存档格式版本。以后字段变了靠它判断要不要丢弃旧档。</summary>
    private const int Version = 1;

    public static bool HasSave() => ExistingSavePath() != null;

    /// <summary>把当前进度写盘。写失败只报警、不抛出——调用方多半正在切场景。</summary>
    public static void Save()
    {
        var config = new ConfigFile();

        config.SetValue(ProgressSection, "version", Version);
        config.SetValue(ProgressSection, "enemy", BattleStateManager.SelectedEnemy ?? "");
        config.SetValue(ProgressSection, "area", BattleStateManager.SelectedArea ?? "");
        config.SetValue(ProgressSection, "inBattle", BattleStateManager.IsCampaignMode ? 1 : 0);
        config.SetValue(ProgressSection, "hp", BattleStateManager.Hp);
        config.SetValue(ProgressSection, "points", BattleStateManager.MaterialPoints);
        config.SetValue(ProgressSection, "deck", Join(BattleStateManager.DeckCardIds));

        foreach (var pair in BattleStateManager.UnlockedArea)
            config.SetValue(AreaSection, pair.Key, pair.Value);

        foreach (var pair in BattleStateManager.ReadAllAreaIntensity())
            config.SetValue(IntensitySection, pair.Key, pair.Value);

        // 商店：库存队列 + 当前 7 个货架（含折扣与已售状态）
        config.SetValue(StoreSection, "queue", Join(BattleStateManager.StoreCardQueue));
        var slots = BattleStateManager.StoreCurrentSlots;
        config.SetValue(StoreSection, "slotCount", slots?.Count ?? 0);
        for (int i = 0; i < (slots?.Count ?? 0); i++)
        {
            var slot = slots[i];
            config.SetValue(StoreSection, $"slot{i}", $"{slot.CardId}|{slot.OriginalPrice}|{(slot.IsDiscounted ? 1 : 0)}|{(slot.IsSold ? 1 : 0)}");
        }

        string savePath = PreferredSavePath;
        Error error = config.Save(savePath);
        if (error != Error.Ok)
        {
            // 不再回退 user://：游戏目录不可写就明确报错，玩家可把游戏放到可写目录。
            GD.PushWarning($"{Time.GetDatetimeStringFromSystem()} SaveManager.cs: 存档写入失败（{savePath}）{error}");
            return;
        }
        GD.Print($"[Save] 已存档（{savePath}）：敌人={BattleStateManager.SelectedEnemy} 区域={BattleStateManager.SelectedArea} "
               + $"血量={BattleStateManager.Hp} 物资={BattleStateManager.MaterialPoints} 卡组={BattleStateManager.DeckCardIds.Count} 张");
        GD.Print("[Save] deck ids = " + string.Join(",", BattleStateManager.DeckCardIds));
    }

    /// <summary>把存档读回 <see cref="BattleStateManager"/>。返回 false 表示没有档或档读不了。</summary>
    public static bool Load()
    {
        string savePath = ExistingSavePath();
        if (savePath == null) return false;

        var config = new ConfigFile();
        if (config.Load(savePath) != Error.Ok)
        {
            GD.PushWarning($"{Time.GetDatetimeStringFromSystem()} SaveManager.cs: 存档读取失败 {savePath}");
            return false;
        }

        int version = (int)config.GetValue(ProgressSection, "version", 0).AsInt64();
        if (version != Version)
        {
            // 版本对不上就当作没有档：宁可让玩家重开一局，也不要用半截数据把状态弄坏。
            GD.PushWarning($"{Time.GetDatetimeStringFromSystem()} SaveManager.cs: 存档版本 {version} ≠ {Version}，已忽略");
            return false;
        }

        BattleStateManager.SelectedEnemy = config.GetValue(ProgressSection, "enemy", BattleStateManager.DefaultEnemyPreset).AsString();
        BattleStateManager.SelectedArea = config.GetValue(ProgressSection, "area", "").AsString();
        BattleStateManager.IsCampaignMode = config.GetValue(ProgressSection, "inBattle", 0).AsInt64() != 0;
        BattleStateManager.Hp = (int)config.GetValue(ProgressSection, "hp", BattleStateManager.InitialHp).AsInt64();
        BattleStateManager.MaterialPoints = (int)config.GetValue(ProgressSection, "points", 0).AsInt64();

        BattleStateManager.DeckCardIds.Clear();
        var savedDeck = Split(config.GetValue(ProgressSection, "deck", "").AsString());
        BattleStateManager.DeckCardIds.AddRange(savedDeck);
        // 空卡组（旧档/损坏档）不能把 IsDeckInitialized 锁成 true，否则 WorldMap 不会回退 deck.ini，
        // 玩家会带着空卡组进战斗。非空时以存档为准，禁止 deck.ini 再覆盖。
        BattleStateManager.IsDeckInitialized = savedDeck.Count > 0;
        if (savedDeck.Count == 0)
            GD.PushWarning($"{Time.GetDatetimeStringFromSystem()} SaveManager.cs: 存档卡组为空，回退到 deck.ini");

        foreach (string area in BattleStateManager.UnlockedArea.Keys.ToList())
            BattleStateManager.UnlockedArea[area] = (int)config.GetValue(AreaSection, area, 0).AsInt64();

        var intensity = new Dictionary<string, int>();
        if (config.HasSection(IntensitySection))
        {
            foreach (string key in config.GetSectionKeys(IntensitySection))
                intensity[key] = (int)config.GetValue(IntensitySection, key, 0).AsInt64();
        }
        BattleStateManager.RestoreAreaIntensity(intensity);

        BattleStateManager.StoreCardQueue.Clear();
        foreach (string cardId in Split(config.GetValue(StoreSection, "queue", "").AsString()))
            BattleStateManager.StoreCardQueue.Enqueue(cardId);

        int slotCount = (int)config.GetValue(StoreSection, "slotCount", 0).AsInt64();
        if (slotCount > 0)
        {
            var slots = new List<BattleStateManager.StoreSlot>();
            for (int i = 0; i < slotCount; i++)
            {
                string[] parts = config.GetValue(StoreSection, $"slot{i}", "").AsString().Split('|');
                if (parts.Length < 4) continue;
                slots.Add(new BattleStateManager.StoreSlot
                {
                    CardId = parts[0],
                    OriginalPrice = int.TryParse(parts[1], out int price) ? price : 0,
                    IsDiscounted = parts[2] == "1",
                    IsSold = parts[3] == "1",
                });
            }
            BattleStateManager.StoreCurrentSlots = slots;
        }
        else
        {
            BattleStateManager.StoreCurrentSlots = null;
        }

        GD.Print($"[Save] 已读档（{savePath}）：敌人={BattleStateManager.SelectedEnemy} 区域={BattleStateManager.SelectedArea} "
               + $"血量={BattleStateManager.Hp} 物资={BattleStateManager.MaterialPoints} 卡组={BattleStateManager.DeckCardIds.Count} 张");
        GD.Print("[Save] loaded deck ids = " + string.Join(",", BattleStateManager.DeckCardIds));

        // 旧版档在 user://，导出版读到后迁移到游戏目录，方便玩家直接备份
        if (!OS.HasFeature("editor") && savePath != GameSavePath)
        {
            if (config.Save(GameSavePath) == Error.Ok)
                GD.Print($"[Save] 旧档已迁移到 {GameSavePath}");
        }
        return true;
    }

    /// <summary>删掉存档（「放弃」与「覆盖」都走它）。没有档时什么都不做。</summary>
    public static void Delete()
    {
        bool deleted = false;
        foreach (string path in new[] { PreferredSavePath, LegacyUserSavePath })
        {
            if (!Godot.FileAccess.FileExists(path)) continue;
            if (DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path)) == Error.Ok)
                deleted = true;
            else
                GD.PushWarning($"{Time.GetDatetimeStringFromSystem()} SaveManager.cs: 删档失败 {path}");
        }
        if (deleted)
            GD.Print("[Save] 存档已删除");
    }

    /// <summary>
    /// 读档后该进哪个场景：存档里带着「当时在哪」。
    /// `IsCampaignMode` 为真表示**在战斗中存的**，直接回到那一场；否则回世界地图。
    /// </summary>
    public static string ResolveScenePath()
        => BattleStateManager.IsCampaignMode ? "res://bin/battleField.tscn" : "res://bin/worldMap.tscn";

    private static string Join(IEnumerable<string> values)
        => values == null ? "" : string.Join(",", values.Where(v => !string.IsNullOrWhiteSpace(v)));

    private static List<string> Split(string raw)
        => string.IsNullOrWhiteSpace(raw)
            ? new List<string>()
            : raw.Split(',').Select(v => v.Trim()).Where(v => v.Length > 0).ToList();
}
