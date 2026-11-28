using System.Threading.Tasks;
using Godot;
public partial class StartMenu : Control
{




    private const string WorldMapPath = "res://bin/worldMap.tscn";
    private const string SettingsPath = "res://bin/settings_menu.tscn";
    private const float HoverScale = 1.08f;
    private const float HoverBrightness = 1.2f;   // 悬停亮度
    private const float HoverDuration = 0.12f;

    /// <summary>鸣谢文字从屏幕下方滚到上方并消失所用的秒数（老板要「快速」）。</summary>
    private const float CreditsRollSeconds = 3.2f;

    private Tween _creditsTween;

    /// <summary>鸣谢：文字快速从屏幕下方滚过，滚完自动消失（再点一次 / ESC 可提前关）。</summary>
    public void _on_credits_pressed()
    {
        var credits = GetNodeOrNull<Control>("CreditsPanel");
        if (credits == null) return;
        if (credits.Visible)
        {
            CloseCredits();
            return;
        }
        ShowCreditsRoll();
    }

    /// <summary>
    /// 让整段鸣谢文字从屏幕下沿滚到上沿：先按文字实际高度摆到屏幕下方，
    /// 再用补间把它移到 `-文字高度` 的位置；滚完调 <see cref="CloseCredits"/> 收起。
    /// </summary>
    private void ShowCreditsRoll()
    {
        var panel = GetNodeOrNull<Control>("CreditsPanel");
        var clip = GetNodeOrNull<Control>("CreditsPanel/RollClip");
        var text = GetNodeOrNull<Label>("CreditsPanel/RollClip/CreditsText");
        if (panel == null || clip == null || text == null) return;

        panel.Visible = true;
        if (_creditsTween != null && _creditsTween.IsValid()) _creditsTween.Kill();

        float height = text.GetCombinedMinimumSize().Y;
        text.Size = new Vector2(900f, height);
        text.Position = new Vector2((clip.Size.X - 900f) / 2f, clip.Size.Y);

        _creditsTween = CreateTween();
        _creditsTween.SetTrans(Tween.TransitionType.Linear);
        _creditsTween.TweenProperty(text, "position:y", -height, CreditsRollSeconds);
        _creditsTween.Finished += CloseCredits;
    }

    private void CloseCredits()
    {
        if (_creditsTween != null && _creditsTween.IsValid()) _creditsTween.Kill();
        _creditsTween = null;
        var credits = GetNodeOrNull<Control>("CreditsPanel");
        if (credits != null) credits.Visible = false;
    }

    public override void _Input(InputEvent @event)
    {
        var credits = GetNodeOrNull<Control>("CreditsPanel");
        if (credits == null || !credits.Visible) return;
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            CloseCredits();
            GetViewport().SetInputAsHandled();
        }
    }

    public void _on_settings_pressed()
    {
        _ = SceneLoader.ChangeSceneAsync(this, SettingsPath);
    }

    /// <summary>
    /// **开始**：新开一局。已经有存档就先问要不要覆盖——覆盖是不可逆的，
    /// 直接开新局会把上一局的进度悄悄冲掉。
    /// 答「否」就退回主菜单（也就是什么都不做，关掉确认框即可）。
    /// </summary>
    public async void _on_start_pressed()
    {
        if (SaveManager.HasSave())
        {
            bool overwrite = await UiConfirm.AskAsync(this, "已有一个存档，开始新游戏会覆盖它。确定吗？");
            if (!overwrite) return;      // 否 → 留在主菜单
            SaveManager.Delete();
        }

        BattleStateManager.ResetCampaignProgress();

        
            await Scene.instance.FadeInAsync();
            await SceneLoader.ChangeSceneAsync(this, WorldMapPath);
            await Scene.instance.FadeOutAsync();
        

    }

    /// <summary>
    /// **继续**：有档就按存档里记的处境直接回去——战斗中存的直接回到那一场，
    /// 世界地图存的就回世界地图（见 `SaveManager.ResolveScenePath`）。
    /// 没有可读的档时按钮是灰的，走不到这里。
    /// </summary>
    public async void _on_continue_pressed()
    {
        if (!SaveManager.Load())
        {
            RefreshContinueButton();
            return;
        }
        await SceneLoader.ChangeSceneAsync(this, SaveManager.ResolveScenePath());
    }

    /// <summary>没有可读的档就把「继续」灰掉——比点下去没反应清楚。</summary>
    private void RefreshContinueButton()
    {
        var button = GetNodeOrNull<Button>("Menu/Continue");
        if (button != null) button.Disabled = !SaveManager.HasSave();
    }

    


    public override void _Ready()
    {
        // 游戏启动时就把卡牌数据与初始卡组准备好；后续世界地图/战斗只读取已初始化结果，
        // 不再各自解析 card.ini / deck.ini。
        WorldMap.LoadCardDataCache();
        WorldMap.LoadDeck();

        SettingsManager.Initialize();
        MusicManager.Instance?.PlaySlot("start_menu");

        //准备悬浮
        ConnectHover("Menu/Continue");
        ConnectHover("Menu/Start");
        ConnectHover("Menu/Settings");
        ConnectHover("Menu/Credits");

        // 「开始」悬停时额外提亮 10%（直接乘 modulate，见 AddStartHoverBrightness）
        AddStartHoverBrightness();

        // 主菜单四个按钮都响按键音
        UiClickSound.AttachAll(this);

        // 没有存档就把「继续」灰掉
        RefreshContinueButton();

    }

    /// <summary>
    /// 「开始」按钮悬停时亮度 +10%：直接把按钮自己的 modulate 乘 1.1，离开时还原。
    /// 场景里给「开始」调过暗红 tint，乘 1.1 看得出变亮；不需要额外 shader。
    /// </summary>
    private void AddStartHoverBrightness()
    {
        var start = GetNodeOrNull<Control>("Menu/Start");
        if (start == null) return;

        Color baseColor = start.Modulate;
        start.MouseEntered += () => start.Modulate = ScaleRgb(baseColor, HoverBrightness);
        start.MouseExited += () => start.Modulate = baseColor;
    }

    /// <summary>每个颜色通道乘系数并封顶到 1（modulate 是 0..1）。</summary>
    private static Color ScaleRgb(Color color, float factor) => new Color(
        Mathf.Min(color.R * factor, 1f),
        Mathf.Min(color.G * factor, 1f),
        Mathf.Min(color.B * factor, 1f),
        color.A);

    private void ConnectHover(string path)
    {
        // 「开始」现在换成 出发.png 的 TextureButton，所以按 Control 取——
        // Button 与 TextureButton 都能走同一套悬停缩放。
        var button = GetNode<Control>(path);
        button.MouseEntered += () => AnimateButton(button, HoverScale);
        button.MouseExited += () => AnimateButton(button, 1f);
    }

    private static void AnimateButton(Control button, float scale)
    {
        button.PivotOffset = button.Size / 2f;
        var tween = button.CreateTween();
        tween.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut)
        .TweenProperty(button, "scale", Vector2.One * scale, HoverDuration);
    }
}
