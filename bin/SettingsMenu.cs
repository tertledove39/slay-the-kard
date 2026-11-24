using Godot;
using System.Collections.Generic;

/// <summary>
/// 主菜单的设置界面。**外观与游戏内（暂停菜单）保持一致**：
///
/// 同一张 `设置_背景.png` 放在 1000x710 的面板上（位置与 pause_menu 相同：300, 95），
/// 四根音量滑条摆在背景图已画好的「主音量/配乐音量/效果音量/UI音量」右侧，
/// 坐标与暂停面板一字不差（260, 386/440/493/543），外观走
/// <see cref="SettingRow.ApplySliderTheme"/>（导轨 + 游标）。
/// 返回用 `返回.png`，位置也照搬暂停面板的返回箭头。
///
/// 老板明确要求**删掉两个开关**（屏幕震动 / 悬浮动画），所以这里只保留音量与返回；
/// `setting.ini` 里的 bool 项仍可作为内部默认值使用，但界面上不再显示。
/// </summary>
public partial class SettingsMenu : Control
{
    private const string StartMenuPath = "res://bin/start_menu.tscn";

    /// <summary>四根滑条的场景路径，顺序对应 setting.ini 里四个 float 项（主/配乐/效果/UI）。</summary>
    private static readonly string[] VolumeSliderPaths =
    {
        "Panel/VolumeRows/VolumeSlider1",
        "Panel/VolumeRows/VolumeSlider2",
        "Panel/VolumeRows/VolumeSlider3",
        "Panel/VolumeRows/VolumeSlider4",
    };

    public override void _Ready()
    {
        SettingsManager.Initialize();
        WireVolumeSliders();
        WireBack();

        // 返回箭头与设置项都响按键音
        UiClickSound.AttachAll(this);
    }

    /// <summary>把场景里的四根滑条绑到四个音量设置项上（数值立即生效并落盘）。</summary>
    private void WireVolumeSliders()
    {
        var floats = new List<SettingItem>();
        foreach (var item in SettingsManager.Items)
            if (item.Type == "float") floats.Add(item);

        for (int i = 0; i < VolumeSliderPaths.Length && i < floats.Count; i++)
        {
            var slider = GetNodeOrNull<HSlider>(VolumeSliderPaths[i]);
            if (slider == null) continue;

            SettingRow.ApplySliderTheme(slider);
            var key = floats[i].Key;
            slider.Value = SettingsManager.GetFloat(key);
            slider.ValueChanged += value => SettingsManager.SetFloat(key, (float)value);
        }
    }

    private void WireBack()
    {
        var back = GetNodeOrNull<TextureButton>("Panel/BackButton");
        if (back == null) return;

        UiButtonFx.Attach(back, spinOnPress: false);
        back.Pressed += () => _ = SceneLoader.ChangeSceneAsync(this, StartMenuPath);
    }
}
