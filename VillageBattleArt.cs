using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;

namespace VillageAct;

[HarmonyPatch]
internal static class VillageBattleArt
{
    private const string ShadowName = "VillageGroundShadow";
    private static GradientTexture2D? _shadowTexture;
    private sealed record SpawnPosition(Vector2 GlobalPosition, bool Reflow);
    private static readonly ConditionalWeakTable<MonsterModel, SpawnPosition> Spawns = new();
    private static readonly Action<NCombatRoom, List<NCreature>, float> PositionEnemies =
        AccessTools.MethodDelegate<Action<NCombatRoom, List<NCreature>, float>>(AccessTools.Method(typeof(NCombatRoom), "PositionEnemies"));
    private static readonly Action<NCombatRoom> FitEnemies =
        AccessTools.MethodDelegate<Action<NCombatRoom>>(AccessTools.Method(typeof(NCombatRoom), "AdjustCreatureScaleForAspectRatio"));

    internal static Vector2? GetPosition(Creature creature)
    {
        if (NCombatRoom.Instance is not { } room)
            return null;
        return (room.GetCreatureNode(creature) ?? room.RemovingCreatureNodes.FirstOrDefault(node => node.Entity == creature))?.GlobalPosition;
    }

    internal static void StageHaystackReplacement(Creature haystack, MonsterModel replacement)
    {
        if (GetPosition(haystack) is { } position)
            Spawns.Add(replacement, new SpawnPosition(position, true));
    }

    internal static void StageMinion(MonsterModel replacement, Vector2 position) =>
        Spawns.Add(replacement, new SpawnPosition(position, false));

    internal static void AttachEye(Creature giant, Creature eye)
    {
        if (giant.GetCreatureNode()?.Visuals.GetNodeOrNull<Sprite2D>("%Visuals") is not { } body ||
            eye.GetCreatureNode() is not { } node)
            return;
        var rect = body.GetRect();
        var anchor = new Marker2D
        {
            Name = "VillageEyeSocket",
            Position = rect.Position + rect.Size * new Vector2(0.335f, 0.135f) + new Vector2(0, 32)
        };
        body.AddChild(anchor);
        if (node.Visuals.GetNodeOrNull<Sprite2D>("%Visuals") is { } iris)
            VillageBlink.Bind(iris, anchor);
        node.ZIndex = 2;
        node.GlobalPosition = anchor.GlobalPosition;
        // NCreature is a Control. RemoteTransform2D only drives Node2D targets.
        void Follow()
        {
            if (eye.IsAlive && giant.IsAlive)
                node.GlobalPosition = anchor.GlobalPosition;
            else if (!eye.IsAlive)
                node.Visuals.Visible = false;
        }
        void Detach()
        {
            RenderingServer.FramePreDraw -= Follow;
            anchor.TreeExiting -= Detach;
            node.TreeExiting -= Detach;
        }
        RenderingServer.FramePreDraw += Follow;
        anchor.TreeExiting += Detach;
        node.TreeExiting += Detach;
        if (node.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar") is { } bar)
            bar.Reposition(new Vector2(-68, -108));
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(EncounterModel), "GetBackgroundAssets")]
    private static void SelectBackground(EncounterModel __instance, ActModel parentAct, ref BackgroundAssets? ____backgroundAssets)
    {
        if (parentAct is not Village village || ____backgroundAssets != null)
            return;

        var location = __instance switch
        {
            VillageBlacksmithEncounter => "battle_forge",
            VillageGiantSnailEncounter => "battle_orchard",
            VillageBanditKingEncounter => "battle_tollgate",
            VillageEvilWindmillEncounter => "battle_mill",
            VillageEncounter encounter when encounter.MonstersInFormation.Any(m =>
                m is VillageHaystack or VillageScarecrow or VillageCrow) => "battle_field",
            VillageEncounter encounter when encounter.MonstersInFormation.Any(m =>
                m is VillageBull or VillageBoar or VillageSnake or VillagePoacher or VillageLion or VillageGiant
                    or VillageGoblin or VillageSpearman or VillageWitch) => "battle_wild",
            _ => null
        };
        if (location != null)
            ____backgroundAssets = village.CreateBattleBackground(location);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom.SetUpBackground))]
    private static void ScatterLeaves(NCombatRoom __instance)
    {
        var background = __instance.Background;
        if (background == null) return;
        var woods = background.FindChild("VillageWoods", true, false) as TextureRect;
        var art = woods ?? background.FindChild("VillageWheat", true, false) as TextureRect;
        if (art == null)
        {
            VillageYards.Dress(background);
            FitPartyFloor(__instance, background);
            return;
        }
        if (art.HasNode("AutumnLeaves")) return;
        if (woods == null)
        {
            // Preserve the foreground ears and sun while retaining a camera margin.
            art.PivotOffset = art.Size * .5f;
            void FrameField()
            {
                var view = art.GetViewportRect().Size;
                art.Scale = new Vector2(Mathf.Clamp((view.X + 260) / art.Size.X, .8f, 1f), 1);
                art.Position = -art.Size * .5f + new Vector2(0, -Mathf.Clamp((art.Size.Y-view.Y)*.25f,0,50));
            }
            FrameField();
            VillageWindLayers.Field(art);
            var viewport = art.GetViewport();
            viewport.SizeChanged += FrameField;
            art.TreeExiting += () => viewport.SizeChanged -= FrameField;
        }
        FitPartyFloor(__instance, background);
        var leaves = new VillageLeaves(art, woods != null ? 23 : 12);
        leaves.Node.CreateTween().SetLoops().TweenMethod(Callable.From<float>(t =>
            leaves.Fall(t, art.Size)), 0f, 120f, 120);
    }

    // Normalized lower edge of the scenery on the players' side, including
    // the forge steps and the grass verge. All animation layers follow the stage.
    private static readonly (string Name, float Ground)[] PartyStages =
    [
        ("VillageSquare",.569f), ("VillageForgeYard",.64f), ("VillageOrchard",.585f),
        ("VillageTollgate",.608f), ("VillageMillYard",.607f),
        ("VillageWheat",.652f), ("VillageWoods",.555f)
    ];

    private static void FitPartyFloor(NCombatRoom room, Node background)
    {
        if (room.CreatureNodes.Count(n => n.Entity.IsPlayer) < 2) return;
        foreach (var (name, ground) in PartyStages)
        {
            if (background.FindChild(name,true,false) is not TextureRect stage) continue;
            if (stage.HasNode("FloorMargin")) return;

            // Extend only the near ground into the camera margin. Keep the
            // artwork, wind layers, actors and targeting areas at native scale.
            var size = stage.Texture.GetSize();
            float depth = Mathf.Floor(size.Y * .22f);
            var margin = new Sprite2D
            {
                Name="FloorMargin", Texture=stage.Texture, Material=stage.Material,
                Centered=false, FlipV=true, RegionEnabled=true,
                RegionRect=new Rect2(0,size.Y-depth,size.X,depth),
                Position=new Vector2(0,stage.Size.Y-.5f), Scale=stage.Size/size
            };
            stage.AddChild(margin);
            var viewport=stage.GetViewport();
            var original=stage.Position;
            void Fit()
            {
                // The other stages reset their framing in their resize handler.
                if (name=="VillageWoods") stage.Position=original;
                float feet=room.CreatureNodes.Where(n=>n.Entity.IsPlayer)
                    .Select(n=>n.GlobalPosition.Y).DefaultIfEmpty(float.PositiveInfinity).Min();
                var bounds=stage.GetGlobalRect();
                float rise=bounds.Position.Y+bounds.Size.Y*ground+28f-feet;
                if (rise>0) stage.GlobalPosition-=Vector2.Down*rise;
            }
            Fit();
            viewport.SizeChanged+=Fit;
            stage.TreeExiting+=()=>viewport.SizeChanged-=Fit;
            return;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom.AddCreature))]
    private static void AddGroundShadow(NCombatRoom __instance, ICombatRoomVisuals ____visuals, Creature creature)
    {
        if (____visuals.Act is not Village || __instance.GetCreatureNode(creature) is not { } node)
            return;

        if (creature.Monster is { } model && Spawns.TryGetValue(model, out var spawn))
        {
            Spawns.Remove(model);
            node.GlobalPosition = spawn.GlobalPosition;
            if (spawn.Reflow)
            {
                var parent = node.GetParent();
                var formation = __instance.CreatureNodes.Where(other => other.Entity.IsAlive && other.GetParent() == parent)
                    .OrderBy(other => other.GlobalPosition.X).ToList();
                PositionEnemies(__instance, formation, ____visuals.Encounter.GetCameraScaling());
                FitEnemies(__instance);
            }
            __instance.UpdateCreatureNavigation();
        }

        if (creature.Monster is VillageGiantEye)
            return;
        var visual = node.Visuals;
        var bounds = visual.Bounds;
        float ground = bounds.Position.Y + bounds.Size.Y;
        float footprint = bounds.Size.X * 0.8f;
        if (creature.Monster is VillageCrow)
        {
            ground = 0f;
            footprint *= 0.8f;
        }
        else if (creature.Monster is VillageHorse)
            footprint = bounds.Size.X * 0.9f;

        var shadow = new Sprite2D
        {
            Name = ShadowName,
            Texture = _shadowTexture ??= CreateShadowTexture(),
            Position = new Vector2(0f, ground),
            Scale = new Vector2(Math.Clamp(footprint, 70f, 550f) / 128f, Math.Clamp(footprint * 0.15f, 18f, 64f) / 32f),
            SelfModulate = creature.Monster is VillageCrow ? new Color(1f, 1f, 1f, 0.64f) : Colors.White
        };
        visual.AddChild(shadow);
        visual.MoveChild(shadow, 0);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay._Ready))]
    private static void AlignWindmillHealthBar(NCreatureStateDisplay __instance)
    {
        if (__instance.GetParent() is NCreature { Entity.Monster: VillageEvilWindmill })
            __instance.Position += Vector2.Down * VillageMonsterArt.WindmillGroundOffset;
    }

    internal static void SetShadowVisible(NCreature node, bool visible)
    {
        if (node.Visuals.GetNodeOrNull<Sprite2D>(ShadowName) is { } shadow)
            shadow.Visible = visible;
    }

    private static GradientTexture2D CreateShadowTexture() => new()
    {
        Width = 128,
        Height = 32,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1f, 0.5f),
        Gradient = new Gradient
        {
            Offsets = [0f, 0.42f, 1f],
            Colors = [new Color(0.09f, 0.07f, 0.06f, 0.65f), new Color(0.09f, 0.07f, 0.06f, 0.35f),
                new Color(0.09f, 0.07f, 0.06f, 0f)]
        }
    };
}
