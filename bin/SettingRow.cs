using Godot;

/// <summary>
/// 设置项的**行**——一个名字 + 一根滑条 + 右侧数值。
///
/// 抽出来是因为**两个界面都要用**：设置界面（`SettingsMenu`）与暂停菜单（`PauseMenu`）。
/// 原先这套构建写在 `SettingsMenu.AddSlider` 里而且是 private，暂停菜单要用就只能再抄一遍
/// ——那就是第二份滑块实现，改一处漏一处（规范 A / H）。
///
/// 只处理 `float` 类型的设置项：`bool` 是 `CheckButton`，目前只有设置界面用得上，
/// 留在 `SettingsMenu` 里。改完走 `SettingsManager.SetFloat`——它**立即应用并落盘**，
/// 所以这里不用再管「保存设置」这件事。
/// </summary>
public static class SettingRow
{
    /// <summary>行高。与设置界面一致。</summary>
    public const int RowHeight = 48;

    /// <summary>往 `list` 里追加一行：`名称 | 滑条 | 数值`。</summary>
    public static void AddFloatSlider(VBoxContainer list, SettingItem item)
    {
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(540, RowHeight) };

        var name = new Label { Text = item.Name, CustomMinimumSize = new Vector2(130, 0) };
        name.AddThemeFontSizeOverride("font_size", 24);

        var slider = CreateFloatSlider(item, 330);

        var valueLabel = new Label { Text = FormatValue(slider.Value), CustomMinimumSize = new Vector2(70, 0) };
        valueLabel.AddThemeFontSizeOverride("font_size", 22);
        valueLabel.HorizontalAlignment = HorizontalAlignment.Right;

        slider.ValueChanged += value =>
        {
            valueLabel.Text = FormatValue(value);
        };

        row.AddChild(name);
        row.AddChild(slider);
        row.AddChild(valueLabel);
        list.AddChild(row);
    }

    /// <summary>
    /// 只建一根滑条（不带名称 / 数值标签），给「背景图上已经画好标签」的暂停面板用。
    /// 数值变化照样立即应用并落盘。外观统一走 <see cref="ApplySliderTheme"/>。
    /// </summary>
    public static HSlider CreateFloatSlider(SettingItem item, float width)
    {
        var slider = new HSlider
        {
            MinValue = item.MinValue,
            MaxValue = item.MaxValue,
            Step = item.Step,
            Value = SettingsManager.GetFloat(item.Key),
            CustomMinimumSize = new Vector2(width, SliderHeight),
            Size = new Vector2(width, SliderHeight),
        };
        slider.ValueChanged += value => SettingsManager.SetFloat(item.Key, (float)value);
        ApplySliderTheme(slider);
        return slider;
    }

    /// <summary>滑条高度：容得下 30px 的手绘导轨 + 三角游标。</summary>
    public const int SliderHeight = 34;

    private static StyleBoxTexture _railStyle;
    private static Texture2D _grabberTexture;

    /// <summary>
    /// 音量滑条的统一外观：手绘导轨（`assest/导轨.png`）+ 三角游标（`assest/游标.png`）。
    /// 暂停面板与主菜单设置界面共用（两处都走 CreateFloatSlider）。
    /// </summary>
    public static void ApplySliderTheme(HSlider slider)
    {
        if (slider == null) return;

        var rail = RailStyle();
        if (rail != null) slider.AddThemeStyleboxOverride("slider", rail);

        var grabber = GrabberIcon();
        if (grabber != null)
        {
            slider.AddThemeIconOverride("grabber", grabber);
            slider.AddThemeIconOverride("grabber_highlight", grabber);
            slider.AddThemeIconOverride("grabber_disabled", grabber);
        }

        // 默认主题会在导轨上再叠一条「已填充」色条，和手绘导轨打架；清空。
        var empty = new StyleBoxEmpty();
        slider.AddThemeStyleboxOverride("grabber_area", empty);
        slider.AddThemeStyleboxOverride("grabber_area_highlight", empty);
    }

    private static StyleBoxTexture RailStyle()
    {
        if (_railStyle != null) return _railStyle;

        var texture = GD.Load<Texture2D>("res://assest/导轨.png");
        if (texture == null) return null;

        _railStyle = new StyleBoxTexture { Texture = texture };
        _railStyle.AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch;
        _railStyle.AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch;

        // HSlider 画导轨时用的是 style 的**最小高度**（居中画）；StyleBoxTexture 只设 texture
        // 时最小高度是 0 —— 导轨会完全看不见（实测过）。上下 content margin 各取纹理高度的一半，
        // 最小高度正好等于纹理高度，导轨就按 30px 画出来。
        float halfHeight = texture.GetSize().Y / 2f;
        _railStyle.ContentMarginTop = halfHeight;
        _railStyle.ContentMarginBottom = halfHeight;
        return _railStyle;
    }

    private static Texture2D GrabberIcon()
    {
        if (_grabberTexture != null) return _grabberTexture;

        var texture = GD.Load<Texture2D>("res://assest/游标.png");
        if (texture == null) return null;

        var image = texture.GetImage();
        if (image == null)
        {
            _grabberTexture = texture;
            return _grabberTexture;
        }

        // 原图 61x57，直接当游标比导轨还大；缩到 ~22x21 才像个小三角。
        image.Resize(22, 21, Image.Interpolation.Lanczos);
        _grabberTexture = ImageTexture.CreateFromImage(image);
        return _grabberTexture;
    }

    /// <summary>整数就不显示小数点，否则最多两位。</summary>
    public static string FormatValue(double value) =>
        Mathf.IsEqualApprox((float)value, Mathf.Round((float)value))
            ? Mathf.RoundToInt((float)value).ToString()
            : value.ToString("0.##");
}
