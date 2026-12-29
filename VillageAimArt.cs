using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace VillageAct;

[HarmonyPatch]
internal static class VillageAimArt
{
    private static IEnumerable<VillageAim> Aimers(CardModel card) =>
        card.Pile?.Type == PileType.Hand && card.Owner.Creature.CombatState is { } combat
            ? combat.Enemies.Where(enemy => enemy.IsAlive).Select(enemy => enemy.GetPower<VillageAim>())
                .OfType<VillageAim>().Where(aim => aim.Marks(card))
            : [];

    [HarmonyPostfix, HarmonyPatch(typeof(CardModel), nameof(CardModel.HoverTips), MethodType.Getter)]
    private static void AddTips(CardModel __instance, ref IEnumerable<IHoverTip> __result)
    {
        if (__instance.Pile?.Type == PileType.Hand && Aimers(__instance).FirstOrDefault() is { } aim)
            __result = __result.Append(new HoverTip(aim,"该牌在手时，此投矛手对你的攻击伤害提高50%。",true));
    }

    internal static void Refresh(CardModel card)
    {
        if (NCombatRoom.Instance?.Ui.Hand.GetCard(card) is { } node)
            Update(node, PileType.Hand);
        if (!Aimers(card).Any())
            Highlight(null);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MonsterModel), nameof(MonsterModel.SetMoveImmediate))]
    private static void MoveChanged(MonsterModel __instance)
    {
        if (__instance is VillageSpearman && __instance.Creature.GetPower<VillageAim>() is { } aim)
            aim.OnMoveChanged();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
    private static void Update(NCard __instance, PileType pileType)
    {
        var body = __instance.Body;
        if (body == null)
            return;
        var reticle = body.GetNodeOrNull<Sprite2D>("VillageAimReticle");
        bool marked = pileType == PileType.Hand && __instance.Model is { } card && Aimers(card).Any();
        if (reticle == null && marked && VillageArt.FindTexture(VillageArt.Icon("aim")) is { } texture)
        {
            // Keep the mark on the card face, above the portrait but below adjacent cards.
            reticle = new Sprite2D
            {
                Name = "VillageAimReticle",
                Position = new Vector2(0, -75),
                Texture = texture,
                Scale = Vector2.One * (126f / texture.GetWidth())
            };
            body.AddChild(reticle);
            AnimateReticle(reticle,126f);
        }
        if (reticle != null)
            reticle.Visible = marked;
    }

    private static void AnimateReticle(Sprite2D icon,float diameter)
    {
        float unit=diameter/icon.Texture.GetWidth();
        var brackets=new Node2D {Name="LockOn"};
        icon.AddChild(brackets);
        var backing=new Node2D {Name="Contrast",ShowBehindParent=true,Scale=Vector2.One/unit};
        icon.AddChild(backing);
        backing.Draw+=()=>
        {
            backing.DrawCircle(Vector2.Zero,diameter*.48f,new Color(.07f,.012f,.024f,.65f));
            backing.DrawArc(Vector2.Zero,diameter*.38f,0,Mathf.Tau,48,new Color(1,.91f,.52f),5,true);
        };
        icon.SelfModulate=new Color(1.55f,1.15f,1.1f);
        float phase=0;
        brackets.Draw+=()=>
        {
            float r=diameter*.54f+3*Mathf.Cos(phase);
            for(int i=0;i<4;i++)
            {
                float angle=i*Mathf.Pi*.5f+phase*.25f;
                brackets.DrawArc(Vector2.Zero,r,angle-.34f,angle+.34f,10,new Color(.28f,.07f,.01f,.86f),6,true);
                brackets.DrawArc(Vector2.Zero,r,angle-.34f,angle+.34f,10,new Color(1,.74f,.19f,.93f),3,true);
            }
        };
        Tween? pulse=null;
        void Start()
        {
            pulse?.Kill();
            if(!icon.IsVisibleInTree()) return;
            brackets.Scale=Vector2.One/unit;
            pulse=icon.CreateTween();
            pulse.TweenProperty(icon,"scale",Vector2.One*unit,.21).From(Vector2.One*unit*1.42f)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            pulse.TweenCallback(Callable.From(()=>
            {
                pulse=icon.CreateTween().SetLoops();
                pulse.TweenMethod(Callable.From<float>(a=>
                {
                    phase=a;
                    icon.Scale=Vector2.One*unit*(1+.047f*Mathf.Sin(a));
                    icon.Rotation=.055f*Mathf.Sin(a);
                    brackets.QueueRedraw();
                }),0f,Mathf.Tau,1.42);
            }));
        }
        icon.VisibilityChanged+=Start;
        Start();
    }

    // A mark can be chosen before the draw animation creates the hand holder.
    [HarmonyPostfix, HarmonyPatch(typeof(NPlayerHand), nameof(NPlayerHand.Add))]
    private static void EnterHand(NHandCardHolder __result)
    {
        if (__result.CardNode is { } node)
            Update(node, PileType.Hand);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NCard), nameof(NCard.OnFreedToPool))]
    private static void Clear(NCard __instance)
    {
        if (__instance.Body?.GetNodeOrNull<Sprite2D>("VillageAimReticle") is { } icon)
            icon.Hide();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NHandCardHolder), "OnFocus")]
    private static void Focus(NHandCardHolder __instance)
    {
        if (__instance.CardNode is { } node)
            Update(node, PileType.Hand);
        Highlight(__instance.CardNode?.Model);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(NPlayerHand), "OnHolderPressed")]
    private static void Press(NCardHolder holder) => Highlight(holder.CardNode?.Model);

    [HarmonyPostfix, HarmonyPatch(typeof(NHandCardHolder), "OnUnfocus")]
    private static void Unfocus() => Highlight(null);

    private static void Highlight(CardModel? card)
    {
        if (NCombatRoom.Instance is not { } room)
            return;
        var spearTarget = (card as VillageJavelin)?.Aimed;
        foreach (var node in room.CreatureNodes)
        {
            var enemy = node.Entity;
            bool target = enemy == spearTarget && spearTarget != null;
            var marker = node.GetNodeOrNull<Sprite2D>("JavelinAim");
            if (target && marker == null)
            {
                marker = new Sprite2D { Name="JavelinAim", Texture=VillageArt.FindTexture(VillageArt.Icon("aim")),
                    Scale=Vector2.One*.44f, ZIndex=3 };
                node.AddChild(marker);
                AnimateReticle(marker,68f);
            }
            if (marker != null)
            {
                marker.Visible = target;
                if (target)
                {
                    // The enlarged hand card can cover the lower half of a small enemy.
                    var top = node.GetTopOfHitbox();
                    marker.GlobalPosition = top + new Vector2(-85,-42);
                    marker.Scale = Vector2.One * (68f / (marker.Texture?.GetWidth() ?? 96));
                }
            }
            if (marker != null || enemy.Monster is VillageSpearman)
                VillageMonsterArt.HighlightAim(node, target || (card != null && enemy.GetPower<VillageAim>()?.Marks(card) == true));
        }
    }
}
