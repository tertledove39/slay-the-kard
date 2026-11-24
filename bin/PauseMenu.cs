using Godot;
using System;
using System.Threading.Tasks;

/// <summary>
/// 暂停菜单要执行的两个动作。菜单自己**不知道**这是战斗还是世界地图——
/// 文案与行为都由调用方给，所以同一个菜单能同时服务两边（规范 A：不写第二套）。
/// </summary>
public sealed class PauseAction
{
    /// <summary>动作的名字（如「认输」「放弃」「保存并退出」）。新面板用图片，它落到按钮 tooltip 上。</summary>
    public string Text { get; init; }

    /// <summary>按下后干什么。要切场景就自己 await。</summary>
    public Func<Task> OnPressed { get; init; }

    /// <summary>按下去是不是要二次确认（「认输/放弃」这类不可逆的），确认文案写这里。</summary>
    public string ConfirmText { get; init; }
}

/// <summary>
/// 设置 / 暂停面板：**音量 + 两个可配置动作 + 返回**。
///
/// 场景 `bin/pause_menu.tscn` 按老板的手绘参考图摆好：木板背景、标题「设置」、
/// 左侧四行音量、右侧「放弃」印章 /「保存并退出」/ 返回箭头。
/// 打开时面板**从屏幕下方飞入**，关闭时**滑回屏幕下方**并淡出，播完才释放（见 PlayFlyIn / StartExit）。
///
/// 两个界面共用一个场景，差别只在调用方传进来的两个 <see cref="PauseAction"/>：
///
/// | 界面 | 动作一 | 动作二 |
/// |---|---|---|
/// | 战斗（`battlefield_`） | **认输**（玩家总部防御归零，走既有失败流程） | **保存并退出** |
/// | 世界地图（`WorldMap`） | **放弃**（删档 + 重置进度 + 回主菜单） | **保存并退出** |
///
/// 音量滑条直接摆在场景里（`Panel/VolumeRows/VolumeSlider1..4`），运行时绑到 `SettingsManager`，
/// 与主菜单设置界面共用同一份滑块外观（`SettingRow.ApplySliderTheme`：导轨 + 游标）。
/// 按钮反馈统一走 `UiButtonFx`（悬停 1.05x / 按下 0.95x；这里不旋转）。
/// </summary>
public partial class PauseMenu : CanvasLayer
{
    /// <summary>盖在战斗/世界地图之上，但低于对白气泡与卡组查看器（那两个是 Layer 2）。</summary>
    private const int OverlayLayer = 10;

    private const string ScenePath = "res://bin/pause_menu.tscn";

    /// <summary>飞入距离：面板从下方这么多像素处滑到静止位置（足够整块面板藏到屏幕外）。</summary>
    private const float FlyInDistance = 1000f;

    /// <summary>飞入时长（秒）。</summary>
    private const float FlyInSeconds = 0.45f;

    /// <summary>出场时长（秒）：面板滑回屏幕下方。</summary>
    private const float ExitSeconds = 0.3f;

    /// <summary>背景压暗的淡出时长（秒）。</summary>
    private const float ExitDimSeconds = 0.18f;

    /// <summary>背景压暗的淡入时长（秒）。</summary>
    private const float DimFadeSeconds = 0.2f;

    /// <summary>面板的静止位置（场景里摆的位置），进出场都以它为基准。</summary>
    private Vector2 _restPosition;

    private PauseAction _action1;
    private PauseAction _action2;
    private Action _onClosed;

    /// <summary>二次确认框开着。此时 ESC 归对话框管，菜单不能抢。</summary>
    private bool _confirming;

    /// <summary>已经调过 Close()（防止动作 + ESC 之类重复走关闭流程）。</summary>
    private bool _closing;

    /// <summary>当前有没有菜单开着。调用方据此忽略其它输入（战斗中尤其重要）。</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>
    /// 弹一个暂停菜单。`onClosed` 在菜单关掉（含按动作按钮之后）时调一次，
    /// 调用方用它解锁输入。已经开着就返回 null，不会叠第二个。
    /// </summary>
    public static PauseMenu Show(Node host, PauseAction action1, PauseAction action2, Action onClosed = null)
    {
        if (IsOpen) return null;
        if (host == null || !GodotObject.IsInstanceValid(host)) return null;

        var scene = ResourceLoader.Load<PackedScene>(ScenePath);
        if (scene?.Instantiate() is not PauseMenu menu)
        {
            GD.PushWarning($"{Time.GetDatetimeStringFromSystem()} PauseMenu.cs: 场景加载失败 {ScenePath}");
            return null;
        }

        menu._action1 = action1;
        menu._action2 = action2;
        menu._onClosed = onClosed;
        host.AddChild(menu);
        IsOpen = true;
        return menu;
    }

    /// <summary>
    /// 关掉菜单（动作按钮里、或外面按 ESC 时调）：先播**出场动画**（面板滑回屏幕下方 + 背景淡出），
    /// 播完才释放、才通知调用方。
    /// </summary>
    public void Close() => StartExit(null);

    public override void _Ready()
    {
        Layer = OverlayLayer;

        BuildVolumeRows();
        WireButtons();
        UiClickSound.AttachAll(this);
        PlayFlyIn();
    }

    public override void _Input(InputEvent @event)
    {
        if (_confirming || _closing) return;   // 确认框开着 / 正在出场：ESC 都不归菜单
        if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;

        if (key.Keycode == Key.Escape)
        {
            // 吃掉，别让底下那层也响应同一个 ESC。
            // 本类是 CanvasLayer 不是 Control，没有 `AcceptEvent()`，用 Viewport 那个。
            GetViewport()?.SetInputAsHandled();
            Close();
        }
    }

    /// <summary>
    /// 音量滑条：四行标签画在背景图里，滑条本身**摆在场景**（`Panel/VolumeRows/VolumeSlider1..4`，
    /// 编辑器里能看见），这里把它们依次绑到 `SettingsManager` 的四个 float 项上，
    /// 并套上导轨 / 游标外观（与主菜单设置界面共用 `SettingRow.ApplySliderTheme`）。
    /// </summary>
    private void BuildVolumeRows()
    {
        var container = GetNodeOrNull<Control>("Panel/VolumeRows");
        if (container == null) return;

        var sliders = new System.Collections.Generic.List<HSlider>();
        foreach (Node child in container.GetChildren())
        {
            if (child is HSlider slider) sliders.Add(slider);
        }

        int index = 0;
        foreach (SettingItem item in SettingsManager.Items)
        {
            if (item.Type != "float") continue;
            if (index >= sliders.Count) break;

            HSlider slider = sliders[index++];
            slider.MinValue = item.MinValue;
            slider.MaxValue = item.MaxValue;
            slider.Step = item.Step;
            slider.Value = SettingsManager.GetFloat(item.Key);
            slider.ValueChanged += value => SettingsManager.SetFloat(item.Key, (float)value);
            SettingRow.ApplySliderTheme(slider);
        }
    }

    /// <summary>把场景里的三个图片按钮接到调用方给的动作 / 关闭上。</summary>
    private void WireButtons()
    {
        WireActionButton(GetNodeOrNull<TextureButton>("Panel/AbandonButton"), _action1);
        WireActionButton(GetNodeOrNull<TextureButton>("Panel/SaveQuitButton"), _action2);

        var back = GetNodeOrNull<TextureButton>("Panel/BackButton");
        if (back != null)
        {
            back.Pressed += Close;
            back.TooltipText = "返回游戏";
            UiButtonFx.Attach(back, spinOnPress: false);
        }
    }

    private void WireActionButton(TextureButton button, PauseAction action)
    {
        if (button == null) return;
        if (action == null)
        {
            button.Visible = false;
            return;
        }

        // 新面板用图片表达「认输/放弃」「保存并退出」，动作名只作 tooltip。
        button.TooltipText = action.Text;
        button.Pressed += () => _ = RunActionAsync(action);
        UiButtonFx.Attach(button, spinOnPress: false);
    }

    private async Task RunActionAsync(PauseAction action)
    {
        if (_closing) return;

        // 「认输/放弃」这类不可逆动作要二次确认。确认框就是**这一个**菜单的一个状态，
        // 不再另开一层暂停菜单。
        if (!string.IsNullOrWhiteSpace(action.ConfirmText) && !await ConfirmAsync(action.ConfirmText)) return;

        // 先播出场动画，播完再跑动作：动作多半要切场景，而菜单是当前场景的子节点。
        StartExit(action.OnPressed);
    }

    /// <summary>二次确认。实现在 <see cref="UiConfirm"/>，主菜单的覆盖确认也用它。</summary>
    private async Task<bool> ConfirmAsync(string text)
    {
        // `_confirming` 让菜单自己的 ESC 让位给确认框（那时 ESC 是「取消」）。
        _confirming = true;
        bool confirmed = await UiConfirm.AskAsync(this, text);
        _confirming = false;
        return confirmed;
    }

    /// <summary>
    /// 出场动画：整块面板滑回屏幕下方、背景淡出；播完才调 `onClosed`、释放节点、再跑 `after`。
    /// 进场/出场都只动画 `Panel.Position`（配 `_restPosition`），面板内部布局不动。
    /// </summary>
    private void StartExit(Func<Task> after)
    {
        if (_closing) return;
        _closing = true;

        var panel = GetNodeOrNull<Control>("Panel");
        var dim = GetNodeOrNull<ColorRect>("Dim");
        if (panel == null || !IsInsideTree())
        {
            FinishExit(after);
            return;
        }

        Vector2 target = _restPosition + new Vector2(0, FlyInDistance);
        var tween = CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(panel, "position", target, ExitSeconds)
             .SetTrans(Tween.TransitionType.Cubic)
             .SetEase(Tween.EaseType.In);
        if (dim != null)
        {
            tween.TweenProperty(dim, "modulate:a", 0f, ExitDimSeconds)
                 .SetTrans(Tween.TransitionType.Sine)
                 .SetEase(Tween.EaseType.In);
        }
        tween.Finished += () => FinishExit(after);
    }

    private void FinishExit(Func<Task> after)
    {
        IsOpen = false;
        _onClosed?.Invoke();
        _onClosed = null;
        QueueFree();
        if (after != null) _ = after();
    }

    /// <summary>
    /// 进场动画：背景先淡入，整块木板面板从屏幕下方飞入到静止位置。
    /// 只动画 `Panel.Position`，面板内部的锚点/布局保持不变。
    /// </summary>
    private void PlayFlyIn()
    {
        var panel = GetNodeOrNull<Control>("Panel");
        if (panel == null) return;

        _restPosition = panel.Position;
        panel.Position = _restPosition + new Vector2(0, FlyInDistance);

        var dim = GetNodeOrNull<ColorRect>("Dim");
        if (dim != null)
        {
            Color color = dim.Modulate;
            dim.Modulate = new Color(color.R, color.G, color.B, 0f);
        }

        var tween = CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(panel, "position", _restPosition, FlyInSeconds)
             .SetTrans(Tween.TransitionType.Cubic)
             .SetEase(Tween.EaseType.Out);
        if (dim != null)
        {
            tween.TweenProperty(dim, "modulate:a", 1f, DimFadeSeconds)
                 .SetTrans(Tween.TransitionType.Sine)
                 .SetEase(Tween.EaseType.Out);
        }
    }
}
