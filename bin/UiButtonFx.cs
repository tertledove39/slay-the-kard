using Godot;

/// <summary>
/// 图标按钮（齿轮等）的悬停 / 按下反馈：
///
///   悬停 → 1.05x；按下 → 0.95x 并**快速转一整圈**；松开 / 移出 → 回到 1x。
///
/// 用法：`UiButtonFx.Attach(button);`
/// 它给按钮加一个同名子节点来承载 Tween（普通 `Node`，不参与布局），
/// 同一个按钮重复调用只会挂一次。
///
/// 缩放和旋转都绕**按钮中心**：`_Ready` 里把 `PivotOffset` 设成 `Size / 2`，
/// 否则齿轮会绕着左上角甩出去。
/// </summary>
public partial class UiButtonFx : Node
{
    /// <summary>鼠标悬停时的放大倍数（验收要求：1.05）。</summary>
    public const float HoverScale = 1.05f;

    /// <summary>按下时的缩小倍数（验收要求：0.95）。</summary>
    public const float DownScale = 0.95f;

    /// <summary>缩放动画时长（秒）。</summary>
    private const float ScaleSeconds = 0.08f;

    /// <summary>按下时「快速转一下」的时长（秒）。</summary>
    private const float SpinSeconds = 0.28f;

    private const string FxNodeName = "UiButtonFx";

    private Control _button;
    private Tween _scaleTween;
    private Tween _spinTween;
    private bool _hovered;
    private bool _down;

    /// <summary>场景里给按钮调过的基础缩放（例如老板把齿轮调到 1.2）。反馈要乘在它上面，
    /// 不能直接 tween 到 1.05——那会把按钮"缩回去"。</summary>
    private Vector2 _baseScale = Vector2.One;

    /// <summary>按下时是否转一圈。设置齿轮要转；卡组 / 军需处只做缩放（老板明确说过卡组不转）。</summary>
    public bool SpinOnPress { get; set; } = true;

    /// <summary>给按钮挂上悬停 / 按下反馈（幂等）。</summary>
    /// <param name="spinOnPress">按下时是否快速转一圈（默认转；卡组/军需处传 false）。</param>
    public static void Attach(Control button, bool spinOnPress = true)
    {
        if (button == null) return;
        if (button.GetNodeOrNull<UiButtonFx>(FxNodeName) != null) return;
        button.AddChild(new UiButtonFx { Name = FxNodeName, SpinOnPress = spinOnPress });
    }

    public override void _Ready()
    {
        _button = GetParent() as Control;
        if (_button == null)
        {
            QueueFree();
            return;
        }

        // 绕中心缩放/旋转（场景里也写了 pivot_offset，这里兜底）。
        _button.PivotOffset = _button.Size / 2f;
        // 记住场景里的基础缩放：反馈是"在此基础上乘"，不是把按钮统一拉回 1x。
        _baseScale = _button.Scale;
        _button.MouseEntered += OnMouseEntered;
        _button.MouseExited += OnMouseExited;

        if (_button is BaseButton baseButton)
        {
            baseButton.ButtonDown += OnButtonDown;
            baseButton.ButtonUp += OnButtonUp;
        }
    }

    private void OnMouseEntered()
    {
        _hovered = true;
        ApplyScale();
    }

    private void OnMouseExited()
    {
        _hovered = false;
        ApplyScale();
    }

    private void OnButtonDown()
    {
        _down = true;
        ApplyScale();
        if (SpinOnPress) SpinOnce();
    }

    private void OnButtonUp()
    {
        _down = false;
        ApplyScale();
    }

    /// <summary>按下 0.95x / 悬停 1.05x / 其余 1x（都乘在场景里的基础缩放上）。</summary>
    private void ApplyScale()
    {
        if (!IsInstanceValid(_button)) return;

        float target = _down ? DownScale : (_hovered ? HoverScale : 1f);
        KillTween(ref _scaleTween);
        _scaleTween = CreateTween();
        _scaleTween.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        _scaleTween.TweenProperty(_button, "scale", _baseScale * target, ScaleSeconds);
    }

    /// <summary>
    /// 快速转一整圈：从当前角度转到「当前角度 + 360°」，转完把角度归零
    /// （360° 与 0° 视觉等价，归一化后下一次还能从 0 再转，不会越转越大）。
    /// </summary>
    private void SpinOnce()
    {
        if (!IsInstanceValid(_button)) return;

        KillTween(ref _spinTween);

        float from = Mathf.PosMod(_button.Rotation, Mathf.Tau);
        _button.Rotation = from;

        _spinTween = CreateTween();
        _spinTween.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _spinTween.TweenProperty(_button, "rotation", from + Mathf.Tau, SpinSeconds);
        _spinTween.TweenCallback(Callable.From(() =>
        {
            if (IsInstanceValid(_button)) _button.Rotation = 0f;
        }));
    }

    private static void KillTween(ref Tween tween)
    {
        if (tween != null && tween.IsValid()) tween.Kill();
        tween = null;
    }
}
