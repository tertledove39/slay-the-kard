using Godot;
using System.Reflection;
using System.Threading.Tasks;

/// <summary>
/// 卡牌层级的行为回归：老板要的顺序是
/// **弃牌动画 &gt; 手牌 &gt; 移动动画 &gt; 场上的卡**。
///
/// 重点是「手牌不能被场上的卡盖住」：`SetHover(false)` / `ResetVisualsInstant()` 曾经
/// 把手牌的 `ZIndex` 写死成 10（和场上卡同层），再按子节点顺序排就沉到场上卡下面了。
///
/// 跑法：godot --headless --path . res://tests/hand_layering_test.tscn
/// </summary>
public partial class HandLayeringTest : Node
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private int _failed;

    public override void _Ready() => _ = RunAsync();

    private async Task RunAsync()
    {
        BattleStateManager.IsCampaignMode = true;
        BattleStateManager.SelectedEnemy = "Orsha";

        var scene = ResourceLoader.Load<PackedScene>("res://bin/battleField.tscn");
        if (scene?.Instantiate() is not battlefield_ field)
        {
            GD.Print("[FAIL] battleField.tscn 没实例化成 battlefield_");
            GetTree().Quit(1);
            return;
        }

        await FramesAsync(2);
        AddChild(field);

        // 自动点掉换牌界面，拿回正常手牌。
        // 确认按钮是在 DealIn 动画播完后才接上信号的，按一次可能太早——反复按到界面关闭为止。
        var screen = await WaitForMulliganAsync();
        Check(screen != null, "换牌界面出现了");
        for (int attempt = 0; attempt < 40; attempt++)
        {
            var current = FindMulligan(GetTree().Root);
            if (current == null) break;
            var confirm = current.GetNodeOrNull<Button>("ConfirmButton");
            if (confirm != null && !confirm.Disabled)
            {
                confirm.EmitSignal(BaseButton.SignalName.Pressed);
            }
            await FramesAsync(20);
        }
        Check(FindMulligan(GetTree().Root) == null, "换牌界面已经关闭");
        await FramesAsync(10);

        var player1 = (Player)field.GetType().GetField("player1", Any).GetValue(field);
        var hand = player1.GetCardsInHand();
        GD.Print($">>> 手牌 {hand.Count} 张");
        Check(hand.Count > 0, "有手牌可以检查");

        foreach (var card in hand)
        {
            Check(card.ZIndex == cardBase_.ZIndexHand,
                  $"手牌「{card.name}」在手牌层（z={card.ZIndex}，期望 {cardBase_.ZIndexHand}，"
                  + $"state={card.getState()}，parent={card.GetParent()?.Name}）");
        }

        var hq = (cardBase_)field.GetType().GetField("myHq", Any).GetValue(field);
        Check(hq != null && hq.ZIndex == cardBase_.ZIndexField,
              $"场上的总部在场上层（z={hq?.ZIndex}，期望 {cardBase_.ZIndexField}）");
        if (hand.Count > 0 && hq != null)
        {
            Check(hand[0].ZIndex > hq.ZIndex,
                  $"手牌（{hand[0].ZIndex}）压在场上的卡（{hq.ZIndex}）上面");
        }

        // 悬停移出不能把手牌打回场上层级（老板看到的「手牌沉到场上单位下面」）
        if (hand.Count > 0)
        {
            hand[0].SetHover(false);
            await FramesAsync(2);
            Check(hand[0].ZIndex == cardBase_.ZIndexHand,
                  $"SetHover(false) 之后手牌仍在手牌层（z={hand[0].ZIndex}）");
        }

        // 鼠标指向的手牌必须在最上层；而且「视觉状态没变化」的短路不能把层级漏掉
        if (hand.Count > 0)
        {
            var hovered = hand[0];
            hovered.SetHover(true);
            await FramesAsync(2);
            Check(hovered.ZIndex == 30, $"悬停的手牌在最上层（z={hovered.ZIndex}，期望 30）");

            hovered.ZIndex = cardBase_.ZIndexHand;   // 模拟一次被刷回 20
            hovered.SetHover(true);                  // 视觉状态没变 → 旧实现会在这里短路
            await FramesAsync(2);
            Check(hovered.ZIndex == 30,
                  $"悬停空转也必须把层级补回 30（z={hovered.ZIndex}）");
            hovered.SetHover(false);
            await FramesAsync(2);
        }

        // 刚部署的单位必须落回场上层（10），不能停在手牌层（20）压住手牌
        if (hand.Count > 0)
        {
            var deployed = hand[0];
            Vector2 target = deployed.Position + new Vector2(0, -300);
            await deployed.MoveToPosition(target, 0.1f);
            deployed.setState(CardState.placed);
            await FramesAsync(5);
            Check(deployed.ZIndex == cardBase_.ZIndexField,
                  $"刚部署的单位落回场上层（z={deployed.ZIndex}，期望 {cardBase_.ZIndexField}）");
            Check(deployed.ZIndex < cardBase_.ZIndexHand,
                  "刚部署的单位不会压在手牌上面");
        }

        // 弃牌动画要压在手牌上面（21..29）
        if (hand.Count > 0)
        {
            var discardCard = hand[hand.Count - 1];
            _ = field.CardDiscardAndRemove(discardCard);
            await FramesAsync(2);
            Check(discardCard.ZIndex > cardBase_.ZIndexHand && discardCard.ZIndex < 30,
                  $"弃牌动画在手牌上面、悬停手牌下面（z={discardCard.ZIndex}）");
        }

        Free(field);
        GD.Print(_failed == 0 ? "\nResult: all passed" : $"\nResult: {_failed} failed");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private async Task<MulliganScreen> WaitForMulliganAsync()
    {
        for (int i = 0; i < 240; i++)
        {
            var screen = FindMulligan(GetTree().Root);
            if (screen != null) return screen;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        return null;
    }

    private static MulliganScreen FindMulligan(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is MulliganScreen screen) return screen;
            var found = FindMulligan(child);
            if (found != null) return found;
        }
        return null;
    }

    private async Task FramesAsync(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task WaitUntilAsync(System.Func<bool> condition, int maxFrames)
    {
        for (int i = 0; i < maxFrames; i++)
        {
            if (condition()) return;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private void Free(battlefield_ field)
    {
        RemoveChild(field);
        field.QueueFree();
    }

    private void Check(bool ok, string message)
    {
        if (!ok) _failed++;
        GD.Print($"[{(ok ? "PASS" : "FAIL")}] {message}");
    }
}
