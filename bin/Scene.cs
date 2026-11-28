using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>
/// 全屏过场（淡入 → 引言 → 淡出）。
///
/// **必须是 CanvasLayer**：它作为 autoload 会先于当前场景加入 root，如果根节点是普通
/// Control，就会被后加入的主场景（StartMenu 的全屏背景）盖住——这正是「过场在主菜单
/// 看不到」的原因。layer 设得比 SceneLoader 的加载遮罩（100）高，才能盖住它。
///
/// 用法（StartMenu 里）：
///   await Scene.instance.FadeInAsync();
///   await SceneLoader.ChangeSceneAsync(...);
///   await Scene.instance.FadeOutAsync();
/// </summary>
public partial class Scene : CanvasLayer
{
    private ColorRect _bgColor;
    private RichTextLabel _quote;
    private Control _root;
    private Random _ran;
    private Tween _fadeTween;

    /// <summary>FadeIn 开始的毫秒数，用来保证整段过场至少 1.5s。</summary>
    private ulong _fadeInStart;

    public static Scene instance;

    public override void _Ready()
    {
        _root = GetNode<Control>("Root");
        _bgColor = GetNode<ColorRect>("Root/bgColor");
        _quote = GetNode<RichTextLabel>("Root/quote");
        _ran = new Random();


        _bgColor.Color = new Color(0.086f, 0.086f, 0.086f, 0f);
        _quote.Modulate = new Color(1f, 1f, 1f, 0f);
        _root.MouseFilter = Control.MouseFilterEnum.Ignore;

        instance = this;
    }

    /// <summary>淡入到黑场并显示一条引言（0.5s）。返回时画面已经完全盖住。</summary>
    public async Task FadeInAsync()
    {
        if (_fadeTween != null && _fadeTween.IsValid()) _fadeTween.Kill();

        _fadeInStart = Time.GetTicksMsec();
        _bgColor.Color = new Color(0.086f, 0.086f, 0.086f, 0f);
        _quote.Modulate = new Color(1f, 1f, 1f, 0f);
        _quote.Text = sentences[_ran.Next(sentences.Count)];

        // 过场期间挡住输入，避免玩家在黑幕里继续点按钮
        _root.MouseFilter = Control.MouseFilterEnum.Stop;

        _fadeTween = CreateTween();
        _fadeTween.SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Cubic);
        _fadeTween.TweenProperty(_bgColor, "color", new Color("#161616", 1f), 0.5);
        _fadeTween.Parallel().TweenProperty(_quote, "modulate", new Color(1f, 1f, 1f, 1f), 0.5);

        await ToSignal(_fadeTween, Tween.SignalName.Finished);
    }

    /// <summary>
    /// 从淡入开始算起至少停留 1.5s，然后淡出（0.3s），并解除输入拦截。
    /// 应在场景切换之后调用，这样淡出发生在新场景上。
    /// </summary>
    public async Task FadeOutAsync()
    {
        long remaining = 1500 - (long)(Time.GetTicksMsec() - _fadeInStart);
        if (remaining > 0)
            await Task.Delay((int)remaining);

        if (_fadeTween != null && _fadeTween.IsValid()) _fadeTween.Kill();

        _fadeTween = CreateTween();
        _fadeTween.SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Cubic);
        _fadeTween.TweenProperty(_bgColor, "color", new Color("#161616", 0f), 0.3);
        _fadeTween.Parallel().TweenProperty(_quote, "modulate", new Color(1f, 1f, 1f, 0f), 0.3);

        await ToSignal(_fadeTween, Tween.SignalName.Finished);

        _quote.Modulate = new Color(1f, 1f, 1f, 0f);
        _root.MouseFilter = Control.MouseFilterEnum.Ignore;
    }

    /// <summary>随机显示的引用库</summary>
    private readonly List<string> sentences = [
        "等着我吧，我一定回来，只是你要苦苦等待。等到那愁煞人的黄雨，勾起你忧伤满怀。等到大雪纷飞，等到酷暑难耐，等到别人已忘记过去，不再把亲人等待。",
        "等着我吧，我一定回来，死神一次次被我击败。就让没等我的人说这是侥幸，意外。那些没等下去的人不会懂得，正是你的苦苦等待，在枪林弹雨中把我拯救出来。",
        "胜利日这一天，柔雾弥漫，朝霞如同反照一片殷红，迟到的春天像一位寡妇，在无名战士的墓前忙碌。",
        "他参加殊死的战斗不是为了光荣，而是为了大地上的生活，为了子孙万代的幸福和永恒的和平。",
        "痛苦如此持久，就像蜗牛充满耐心地移动。快乐如此短暂，就像兔子的尾巴掠过秋天的草原。",
        "一切为了前线，一切为了胜利！",
        "祖国——母亲在召唤！",
        "决不后退一步！",
        "荣耀属于红军！",
        "人民与军队不可战胜。",
        "苏联虽大，但已无路可退，因为后面就是莫斯科。",
        "不是列宁格勒惧怕死亡，而是死亡惧怕列宁格勒。",
        "全世界都在望着你们，认定你们是能够消灭德国侵略者的！",
        "同志们，如果向每一颗子弹低头，我们的脖子会酸掉的，来！和我一起冲锋！",
        "全部力量用于粉碎敌人！前进，为了我们的胜利！",
        "我们就要死了，但我们绝不离开要塞。",
        "我很渴，我不会投降，永别了，祖国。",
        "没什么，我们会回来的。",
        "劳动，如同战斗！",
        "同志们，我不怕死！为自己的人民而死，是幸福！别了，同志们！",
        "最后一颗子弹留给自己。再见了，同志们！胜利万岁！"
    ];
}
