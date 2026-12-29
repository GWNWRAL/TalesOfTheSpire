using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Runs;

namespace VillageAct;

internal static class VillageTheftArt
{
    internal static void Gold(Creature victim) =>
        VfxCmd.PlayOnCreatureCenter(victim, "vfx/vfx_coin_explosion_regular");

    internal static void Card(CardModel model, Creature bag)
    {
        if (!LocalContext.IsMine(model) || !TryStart(model.Owner.Creature, bag, out var flight, out var destination))
            return;
        if (NCard.Create(model) is not { } card)
        {
            flight.QueueFree();
            return;
        }
        flight.Name = "StolenCard";
        flight.AddChild(card);
        card.UpdateVisuals(PileType.Deck, CardPreviewMode.Normal);
        card.Scale = Vector2.One * 0.48f;
        card.Position = -card.Size * 0.24f;
        Fly(flight, destination);
    }

    internal static void Relic(RelicModel relic, Creature bag)
    {
        if (!LocalContext.IsMe(relic.Owner) || !TryStart(relic.Owner.Creature, bag, out var flight, out var destination))
            return;
        flight.Name = "StolenRelic";
        flight.AddChild(new Sprite2D { Texture = relic.IconOutline, Scale = Vector2.One * 1.2f,
            SelfModulate = new Color("ffc56c") });
        flight.AddChild(new Sprite2D { Texture = relic.Icon, Scale = Vector2.One * 1.2f });
        Fly(flight, destination);
    }

    internal static Task FinishSwipe(Creature thief, bool isCard)
    {
        if (isCard)
            SfxCmd.Play("event:/sfx/enemy/enemy_attacks/thieving_hopper/thieving_hopper_steal");
        return CreatureCmd.TriggerAnim(thief, "Steal", 0.55f);
    }

    private static bool TryStart(Creature victim, Creature bag, out Node2D flight, out Vector2 destination)
    {
        flight = null!;
        destination = default;
        if (victim.GetCreatureNode() is not { } source || bag.GetCreatureNode() is not { } target ||
            bag.GetVfxContainer() is not { } container)
            return false;
        flight = new Node2D();
        container.AddChild(flight);
        flight.GlobalPosition = source.VfxSpawnPosition;
        destination = target.VfxSpawnPosition;
        return true;
    }

    private static void Fly(Node2D flight, Vector2 destination)
    {
        var apex = (flight.GlobalPosition + destination) * 0.5f + new Vector2(0, -160);
        var tween = flight.CreateTween().SetTrans(Tween.TransitionType.Sine);
        tween.TweenProperty(flight, "global_position", apex, 0.28);
        tween.TweenProperty(flight, "global_position", destination, 0.30);
        tween.Parallel().TweenProperty(flight, "scale", Vector2.One * 0.16f, 0.30);
        tween.Parallel().TweenProperty(flight, "modulate:a", 0f, 0.19).SetDelay(0.11);
        tween.TweenCallback(Callable.From(flight.QueueFree));
    }
}
