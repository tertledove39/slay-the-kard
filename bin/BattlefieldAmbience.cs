using Godot;

/// <summary>
/// 战场外层氛围：烟雾与摇曳暖光在 battlefield_ambience.gdshader 里用 canvas_item
/// 着色器完成。着色器只用 UV / TIME / sin / 值噪声，GL Compatibility / Mobile 都能跑，
/// 不用 SCREEN_TEXTURE、深度或计算着色器。
///
/// 层级 z=-5：背景（-8）之上、卡牌/场地/UI（0 以上）之下，不遮挡任何信息。
/// </summary>
public partial class BattlefieldAmbience : Control
{
}
