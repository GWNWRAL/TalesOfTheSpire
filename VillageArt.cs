using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.TreasureRooms;
using MegaCrit.Sts2.Core.Runs;

namespace VillageAct;

internal static class VillageArt
{
    internal const string Root = "res://village_art/";
    internal static string Icon(string name) => Root + "icons/" + name + ".png";
    internal static string Portrait(string name) => Root + "events/" + name + ".png";
    internal static string Landscape(string name) => Root + "landscapes/" + name + ".png";
    internal static Texture2D? FindTexture(string path) =>
        ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
}

[HarmonyPatch(typeof(NEventLayout), nameof(NEventLayout.SetPortrait))]
internal static class VillageEventArt
{
    private static void Postfix(Texture2D portrait, TextureRect? ____portrait)
    {
        if (____portrait != null &&
            portrait.ResourcePath.StartsWith(VillageArt.Root + "events/", StringComparison.Ordinal))
        {
            ____portrait.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            // The default event layout is shifted 39 px up for the text entrance.
            ____portrait.OffsetTop = 39f;
            ____portrait.OffsetBottom = 39f;
            ____portrait.Scale = Vector2.One;
            ____portrait.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
        }
    }
}

[HarmonyPatch(typeof(NMapBg), "OnVisibilityChanged")]
internal static class VillageMapArt
{
    internal const int EdgeHeight = 324;

    private static void Postfix(IRunState ____runState, TextureRect ____mapTop, TextureRect ____mapMid,
        TextureRect ____mapBot)
    {
        bool isVillage = ____runState.Act is Village;
        var fit = isVillage
            ? TextureRect.StretchModeEnum.Scale
            : TextureRect.StretchModeEnum.KeepAspectCentered;
        ____mapTop.StretchMode = fit;
        ____mapMid.StretchMode = fit;
        ____mapBot.StretchMode = fit;
        UpdateEdge(____mapTop, "map_above", isVillage, isTop: true);
        UpdateEdge(____mapBot, "map_below", isVillage, isTop: false);
    }

    private static void UpdateEdge(TextureRect tile, string name, bool visible, bool isTop)
    {
        var edge = tile.GetNodeOrNull<TextureRect>("VillageMapEdge");
        if (edge != null)
        {
            edge.Visible = visible;
            return;
        }
        if (!visible || VillageArt.FindTexture(VillageArt.Landscape(name)) is not { } texture)
            return;

        edge = new TextureRect
        {
            Name = "VillageMapEdge",
            Texture = texture,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            UseParentMaterial = true
        };
        tile.AddChild(edge);
        edge.AnchorRight = 1f;
        edge.AnchorTop = edge.AnchorBottom = isTop ? 0f : 1f;
        edge.OffsetTop = isTop ? -EdgeHeight : 0f;
        edge.OffsetBottom = isTop ? 0f : EdgeHeight;
    }
}

[HarmonyPatch]
internal static class VillageMonsterArt
{
    internal const float WindmillGroundOffset = 34f;
    private static readonly ConditionalWeakTable<NCreatureVisuals, Motion> Motions = new();
    private static readonly ConditionalWeakTable<Texture2D, GroundInset> GroundInsets = new();


    private sealed record GroundInset(int Pixels);

    internal static int BottomInset(Texture2D texture) => GroundInsets.GetValue(texture, static frame =>
    {
        using var image = frame.GetImage();
        if (image == null || (image.IsCompressed() && image.Decompress() != Error.Ok))
            return new GroundInset(0);

        int width = image.GetWidth();
        int height = image.GetHeight();
        int minimumOpaquePixels = Math.Max(4, width / 100);
        for (int y = height - 1; y >= height * 3 / 4; y--)
        {
            int opaquePixels = 0;
            for (int x = 0; x < width; x++)
            {
                if (image.GetPixel(x, y).A >= 0.45f && ++opaquePixels >= minimumOpaquePixels)
                    return new GroundInset(height - y - 1);
            }
        }
        return new GroundInset(0);
    }).Pixels;

    internal static void Mount(NCreature rider, NCreature horse)
    {
        VillageBattleArt.SetShadowVisible(rider, false);
        horse.Position = new Vector2((rider.Position.X + horse.Position.X) * 0.5f, horse.Position.Y);
        rider.Visuals.ZIndex = horse.Visuals.ZIndex + 1;
        if (rider.GetNodeOrNull<Control>("%HealthBar") is { } healthBar)
            healthBar.ZIndex = rider.Visuals.ZIndex + 1;

        if (Motions.TryGetValue(rider.Visuals, out var riderMotion) &&
            Motions.TryGetValue(horse.Visuals, out var horseMotion))
        {
            var saddle = horseMotion.IdleAnchor(new Vector2(431f / 724, 182f / 724));
            var seat = riderMotion.IdleAnchor(new Vector2(448f / 720, 450f / 800));
            riderMotion.IsMounted = true;
            horseMotion.CarryingRider = true;
            var tree = rider.GetTree();
            var originalSize = rider.Hitbox.Size;
            void Stop()
            {
                tree.ProcessFrame -= Align;
                rider.TreeExiting -= Stop;
                horse.TreeExiting -= Stop;
                rider.Hitbox.Size = originalSize;
            }
            void Align()
            {
                if (!riderMotion.IsMounted || !horseMotion.CarryingRider) { Stop(); return; }
                rider.GlobalPosition += horse.Visuals.ToGlobal(saddle) - rider.Visuals.ToGlobal(seat);
                var box = rider.Hitbox.GetGlobalRect();
                float split = horse.Hitbox.GetGlobalRect().Position.Y - box.Position.Y;
                float scale = rider.Hitbox.GetGlobalTransform().Y.Length();
                if (scale > .001f)
                    rider.Hitbox.Size = new Vector2(originalSize.X, Mathf.Clamp(split / scale, 1, originalSize.Y));
            }
            tree.ProcessFrame += Align;
            rider.TreeExiting += Stop;
            horse.TreeExiting += Stop;
            Align();
        }
        else
        {
            rider.Position = horse.Position + new Vector2(22, -125);
        }
    }

    internal static void ReleaseMount(NCreature? horse)
    {
        if (horse != null && Motions.TryGetValue(horse.Visuals, out var motion))
            motion.CarryingRider = false;
    }

    internal static void Dismount(NCreature rider, NCreature? horse)
    {
        ReleaseMount(horse);
        VillageBattleArt.SetShadowVisible(rider, true);
        if (Motions.TryGetValue(rider.Visuals, out var motion))
            motion.Dismount(VillageArt.FindTexture(VillageArt.Root + "monsters/knight_standing.png"));
        if (horse != null)
        {
            rider.Visuals.ZIndex = horse.Visuals.ZIndex;
            if (rider.GetNodeOrNull<Control>("%HealthBar") is { } healthBar)
                healthBar.ZIndex = 0;
            rider.CreateTween().TweenProperty(rider, "position", horse.Position + new Vector2(55, 0), 0.23)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(MonsterModel), nameof(MonsterModel.CreateVisuals))]
    private static void InstallSprite(MonsterModel __instance, NCreatureVisuals __result)
    {
        var (name, height) = __instance switch
        {
            VillageCrow => ("crow", 250),
            VillageScarecrow => ("scarecrow", 267),
            VillageThief => ("thief", 268),
            VillageGoblin => ("goblin", 121),
            VillageSpearman => ("spearman", 126),
            VillageKnight => ("knight", 280),
            VillageHorse => ("horse", 333),
            VillageLion => ("lion", 440),
            VillageGiantSnail => ("snail", 548),
            VillageBanditKing => ("bandit_king", 411),
            VillageBandit => ("bandit", 244),
            VillageKingBag => ("bag", 218),
            VillageEvilWindmill => ("windmill", 623),
            VillageBoar => ("boar", 184),
            VillageSnake => ("snake", 158),
            VillageWitch => ("witch", 304),
            VillageBull => ("bull", 282),
            VillagePoacher => ("poacher", 247),
            VillageGiant => ("giant", 425),
            VillageGiantEye => ("giant_eye", 56),
            VillageLargeHaystack => ("large_haystack", 215),
            VillageHaystack => ("haystack", 118),
            VillageMercenary => ("mercenary", 371),
            VillageBlacksmith => ("blacksmith", 418),
            _ => ("", 0)
        };
        if (height == 0)
            return;
        string prefix = VillageArt.Root + "monsters/" + name;
        if (VillageArt.FindTexture(prefix + ".png") is not { } texture)
            return;
        var size = texture.GetSize();
        float factor = height / size.Y;
        float top = __instance switch
        {
            VillageCrow => -height - 45,
            VillageEvilWindmill => -height + WindmillGroundOffset,
            _ => -height
        };
        bool groundFeet = __instance is not VillageCrow;
        var original = __result.GetNode<Node2D>("%Visuals");
        original.Free();
        __result.GetNodeOrNull<Node2D>("%PhobiaModeVisuals")?.Free();
        var body = new Sprite2D
        {
            Name = "Visuals",
            Texture = texture,
            Material = VillagePigments.For(name),
            Scale = Vector2.One * factor,
            Offset = new Vector2(0f, (top + height * 0.5f) / factor + (groundFeet ? BottomInset(texture) : 0))
        };
        __result.AddChild(body);
        __result.MoveChild(body, 0);
        body.Owner = __result;
        body.UniqueNameInOwner = true;

        var bounds = __result.GetNode<Control>("%Bounds");
        float width = size.X * factor;
        float hitHeight = __instance is VillageHorse ? height * 0.62f : height;
        bounds.SetPosition(new Vector2(-width / 2f, top + height - hitHeight));
        bounds.SetSize(new Vector2(width, hitHeight));
        __result.GetNode<Marker2D>("%IntentPos").Position = __instance switch
        {
            VillageHorse => new Vector2(width * 0.45f, top + 12),
            VillageEvilWindmill => new Vector2(width * 0.23f, top + 105),
            VillageCrow => new Vector2(0, top - 108),
            VillageKnight or VillageMercenary or VillageLion or VillageGiantSnail => new Vector2(0, top - 34),
            _ => new Vector2(0, top - 66)
        };
        __result.GetNode<Marker2D>("%CenterPos").Position = new Vector2(0, top + height / 2f);

        var rotor = __instance is VillageEvilWindmill ? AttachWindmillRotor(body, size) : null;

        var motion = new Motion(body, rotor, prefix, top + height, height, texture,
            name is "horse" or "lion" or "bandit_king" ? null : VillageArt.FindTexture(prefix + "_attack.png"), name == "snail" ? VillageArt.FindTexture(prefix + "_hit.png") : null, __instance as VillageKingBag, __instance as VillageBurnable);
        Motions.Add(__result, motion);
        body.Ready += motion.Start;
    }

    internal static VillageRig? RigFor(NCreature node) =>
        Motions.TryGetValue(node.Visuals,out var motion)?motion.Rig:null;

    internal static void BeginMove(NCreature node,string move)
    {
        if(Motions.TryGetValue(node.Visuals,out var motion)) motion.BeginMove(move);
    }

    internal static void HighlightAim(NCreature node, bool on)
    {
        if (Motions.TryGetValue(node.Visuals, out var motion)) motion.Highlight(on);
    }

    internal static void ReleaseSpear(NCreature from, double duration)
    {
        if (Motions.TryGetValue(from.Visuals, out var motion)) motion.Release(duration);
    }

    internal static Task Fire(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature)
    {
        if (creature.GetCreatureNode() is { } node && Motions.TryGetValue(node.Visuals, out var motion))
            motion.Shoot();
        return Task.CompletedTask;
    }

    internal static void DropTorch(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature)
    {
        if (creature.GetCreatureNode()?.Visuals.GetNodeOrNull<Sprite2D>("%Visuals") is { } sprite &&
            VillageArt.FindTexture(VillageArt.Root + "monsters/poacher_unarmed.png") is { } texture)
        {
            sprite.Texture = texture;
            if (Motions.TryGetValue(creature.GetCreatureNode()!.Visuals, out var motion))
                motion.Disarm(texture);
        }
    }

    private static Sprite2D? AttachWindmillRotor(Sprite2D tower, Vector2 towerSize)
    {
        if (VillageArt.FindTexture(VillageArt.Root + "monsters/rotor.png") is not { } texture)
            return null;

        var axle = new Node2D
        {
            Name = "RotorAxle",
            Position = tower.Offset + new Vector2(-towerSize.X * 0.16f, -towerSize.Y * 0.025f),
            // Project the shared plane after the blades rotate, including the fixed hub.
            Scale = new Vector2(0.82f, 1f) * (towerSize.Y * 0.92f / texture.GetWidth())
        };
        tower.AddChild(axle);
        var blades = new Sprite2D
        {
            Name = "Rotor", Material = VillagePigments.For("windmill"), Texture = texture
        };
        axle.AddChild(blades);
        if (VillageArt.FindTexture(VillageArt.Root + "monsters/rotor_shaft.png") is { } shaft)
            axle.AddChild(new Sprite2D { Name = "FixedShaft", Material = VillagePigments.For("windmill"), Texture = shaft });
        return blades;
    }

    internal static void CoverEye(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature, bool covered)
    {
        if (creature.GetCreatureNode() is { } node && Motions.TryGetValue(node.Visuals, out var motion))
            motion.CoverEye(covered);
    }

    internal static void ShowMiss(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature)
    {
        if (creature.GetCreatureNode() is not { } node) return;
        var label = new Label
        {
            Name = "VillageMiss", Text = "落空", ZIndex = 6,
            Position = new Vector2(-232, -458), MouseFilter = Control.MouseFilterEnum.Ignore
        };
        label.AddThemeFontSizeOverride("font_size", 38);
        label.AddThemeColorOverride("font_color", new Color("ffd47f"));
        label.AddThemeColorOverride("font_outline_color", new Color("22182a"));
        label.AddThemeConstantOverride("outline_size", 9);
        node.AddChild(label);
        var tween = label.CreateTween();
        tween.TweenProperty(label, "position:y", -518f, .82).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(label, "modulate:a", 0f, .27).SetDelay(.55);
        tween.TweenCallback(Callable.From(label.QueueFree));
        if (Motions.TryGetValue(node.Visuals, out var motion))
            motion.Play("VillageMiss");
    }

    internal static void Flee(NCreature node,float duration,bool goblin)
    {
        if (Motions.TryGetValue(node.Visuals,out var motion))
            motion.Flee(node,duration,goblin);
    }

    internal static void SetSnailShell(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature, bool closed)
    {
        if (creature.GetCreatureNode() is { } node && Motions.TryGetValue(node.Visuals, out var motion))
            motion.SetShell(closed);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(NCreature), nameof(NCreature.SetAnimationTrigger))]
    private static void PlayTrigger(NCreature __instance, string trigger)
    {
        if (Motions.TryGetValue(__instance.Visuals, out var motion))
            motion.Play(trigger);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(NCreature), nameof(NCreature.StartDeathAnim))]
    private static void Death(NCreature __instance) => PlayTrigger(__instance, "Dead");

    [HarmonyPostfix]
    [HarmonyPatch(typeof(NCreature), nameof(NCreature.StartReviveAnim))]
    private static void Revive(NCreature __instance) => PlayTrigger(__instance, "Revive");

    private sealed class Motion(Sprite2D body, Sprite2D? rotor, string prefix, float baseline, float height,
        Texture2D idlePose, Texture2D? attackPose, Texture2D? hitPose, VillageKingBag? bag, VillageBurnable? burnable)
    {

        private readonly bool _flies = prefix.EndsWith("/crow", StringComparison.Ordinal);
        private readonly Texture2D? _wingDown = VillageArt.FindTexture(prefix + "_wing_down.png");
        private Tween? _bodyTween;
        private Tween? _rotorTween;
        private readonly Texture2D? _landed = VillageArt.FindTexture(prefix + "_ground.png");
        private readonly Texture2D? _launch = VillageArt.FindTexture(prefix + "_launch.png");
        private bool _grounded;
        private bool _dead;
        private bool _inShell;
        internal bool IsMounted { get; set; }
        internal bool CarryingRider { get; set; }
        internal void Disarm(Texture2D texture)
        {
            idlePose = texture;
        }

        internal Vector2 IdleAnchor(Vector2 fraction)
        {
            var dimensions = idlePose.GetSize();
            return new Vector2((fraction.X - 0.5f) * dimensions.X * height / dimensions.Y,
                baseline + (fraction.Y - 1f) * height + (_flies ? 0f : BottomInset(idlePose) * height / dimensions.Y));
        }

        internal void Dismount(Texture2D? standing)
        {
            IsMounted = false;
            if (standing != null)
            {
                idlePose = standing;
                attackPose = null;
                hitPose = null;
            }
            Idle();
        }

        internal void Start()
        {
            _rig = VillageRig.Attach(body, _kind);
            if(bag!=null) _rig?.BindBag(bag);
            Idle();
            StartRotorIdle();
        }

        private float _windSign = 1;
        private void StartRotorIdle()
        {
            if (rotor == null || _dead)
                return;
            _rotorTween = rotor.CreateTween().SetLoops();
            _rotorTween.TweenProperty(rotor, "rotation", _windSign * Mathf.Tau, 10f).AsRelative();
        }

        private void SpinRotor(float turns, double duration)
        {
            if (rotor == null)
                return;
            _rotorTween?.Kill();
            _rotorTween = rotor.CreateTween();
            _rotorTween.TweenProperty(rotor, "rotation", _windSign * turns * Mathf.Tau, duration).AsRelative()
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            _rotorTween.TweenCallback(Callable.From(StartRotorIdle));
        }

        private void SetPose(Texture2D texture, float heightScale = 1f)
        {
            if (IsMounted && texture == attackPose)
            {
                // Keep the boot on the same stirrup. The sword extends 98 source
                // pixels farther left of centre in the wider attack frame.
                body.Texture = texture;
                body.Scale = Vector2.One * (height / idlePose.GetHeight());
                body.Offset = new Vector2(-98, BottomInset(idlePose) - idlePose.GetHeight() * .5f);
                return;
            }
            float idleWidth = height * idlePose.GetWidth() / idlePose.GetHeight();
            float scale = Math.Min(height * heightScale / texture.GetHeight(), idleWidth * 1.3f / texture.GetWidth());
            float poseHeight = texture.GetHeight() * scale;
            body.Texture = texture;
            body.Scale = Vector2.One * scale;
            body.Offset = new Vector2(0f, (baseline - poseHeight * 0.5f) / scale + (_flies ? 0 : BottomInset(texture)));
            if (_kind == "giant" && body.GetNodeOrNull<Marker2D>("VillageEyeSocket") is { } socket)
            {
                var face = texture == _raise ? new Vector2(.395f,.14f)
                    : texture == attackPose ? new Vector2(.275f,.302f)
                    : texture == hitPose ? new Vector2(.66f,.113f)
                    : new Vector2(.335f,.135f);
                var rect = body.GetRect();
                socket.Position = rect.Position + rect.Size * face + new Vector2(0, 27f / scale);
                if (socket.GetNodeOrNull<Sprite2D>("ClosedLid") is { } lid)
                    lid.Visible = _blinded && !_coveringEye;
            }
        }

        private bool _coveringEye;
        private bool _blinded;
        internal void CoverEye(bool covered)
        {
            if (_dead || !body.IsInsideTree()) return;
            _coveringEye = covered;
            _blinded = true;
            if (!covered) { Idle(); return; }
            _rig?.Cue("Idle");
            Reset();
            var frames = Enumerable.Range(0, 3).Select(i => VillageArt.FindTexture(prefix + $"_pain_{i}.png")).ToArray();
            if (frames.Any(f => f == null)) return;
            void Pose(int i)
            {
                SetPose(frames[i]!);
                // Keep both soles planted as the giant leans onto his crook.
                body.Offset += new Vector2(-20, 0);
            }
            Pose(0);
            _bodyTween = body.CreateTween();
            _bodyTween.TweenInterval(.14);
            _bodyTween.TweenCallback(Callable.From(() => Pose(1)));
            _bodyTween.TweenInterval(.20);
            _bodyTween.TweenCallback(Callable.From(() => Pose(2)));
            _bodyTween.TweenInterval(.23);
            _bodyTween.TweenCallback(Callable.From(() => Pose(1)));
            _bodyTween.TweenInterval(.13);
            _bodyTween.TweenCallback(Callable.From(() => Pose(2)));
        }

        internal void SetShell(bool closed)
        {
            _inShell = closed;
            Reset();
            _bodyTween = body.CreateTween().SetTrans(Tween.TransitionType.Quad);
            body.Scale *= closed ? 1.12f : 0.88f;
            _bodyTween.TweenProperty(body, "scale", body.Scale / (closed ? 1.12f : 0.88f), 0.25);
            _bodyTween.TweenCallback(Callable.From(Idle));
        }

        private void Reset()
        {
            _bodyTween?.Kill();
            body.Position = Vector2.Zero;
            body.Rotation = 0f;
            if (_grounded) GroundPose();
            else SetPose(_inShell && hitPose != null ? hitPose : idlePose);
            body.SelfModulate = Colors.White;
        }

        private readonly string _kind = prefix[(prefix.LastIndexOf('/') + 1)..];
        private readonly Texture2D? _raise = VillageArt.FindTexture(prefix + "_raise.png");
        private readonly Texture2D? _reload = VillageArt.FindTexture(prefix + "_reload.png");
        private readonly Texture2D? _torch = VillageArt.FindTexture(prefix + "_torch.png");

        private VillageRig? _rig;
        internal VillageRig? Rig=>_rig;
        internal void Highlight(bool on) => _rig?.Highlight(on);
        internal void Release(double duration)
        {
            if (_dead || !body.IsInsideTree()) return;
            Reset();
            if (attackPose != null) SetPose(attackPose, 1.055f);
            body.Position = new Vector2(-17, 0);
            _bodyTween = body.CreateTween();
            _bodyTween.TweenProperty(body, "position:x", -28f, .065).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
            _bodyTween.TweenProperty(body, "position:x", 0f, duration);
            _bodyTween.TweenCallback(Callable.From(Idle));
        }

        internal void Shoot()
        {
            if (_dead || !body.IsInsideTree() || attackPose == null) return;
            Reset();
            SetPose(attackPose);
            var rect = body.GetRect();
            var flash = new Polygon2D
            {
                Position = rect.Position + rect.Size * new Vector2(.096f, .225f),
                Polygon = [new(0,-5),new(-42,-29),new(-31,-8),new(-102,0),new(-32,10),new(-55,27),new(0,6)],
                Color = new Color("ffdf87")
            };
            body.AddChild(flash);
            var flare = flash.CreateTween();
            flare.TweenProperty(flash, "modulate:a", 0f, .09);
            flare.TweenCallback(Callable.From(flash.QueueFree));
            _bodyTween = body.CreateTween().SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            _bodyTween.TweenProperty(body, "rotation", .07f, .055);
            _bodyTween.TweenProperty(body, "rotation", 0f, .18);
            _bodyTween.TweenCallback(Callable.From(Idle));
        }

        private void Strike(Tween tween, bool miss)
        {
            if (CarryingRider)
            {
                tween.TweenProperty(body,"position:x",-5f,.13);
                return;
            }
            // Travel, vertical lift, lean and pose height at contact.
            var (reach, lift, tilt, size) = _kind switch
            {
                "boar" => (83, 5, -.035f, 1.18f),
                "snake" => (51, 0, -.035f, .98f),
                "lion" => (86, 38, -.07f, .94f),
                "crow" => (76, 33, -.18f, .93f),
                "goblin" or "thief" => (56, 11, -.13f, .94f),
                "blacksmith" => (29, 0, -.065f, .97f),
                "giant" => (miss ? 60 : 22, 0, miss ? -.12f : -.015f, 1f),
                "snail" => (48, 0, -.024f, 1f),
                "scarecrow" => (15, 0, -.18f, 1f),
                "bandit_king" or "mercenary" => (46, 3, -.06f, .97f),
                _ => (35, 0, -.08f, .96f)
            };
            if (_raise != null) SetPose(_raise);
            var baseScale = body.Scale;
            tween.TweenProperty(body, "rotation", .035f, .064);
            if (_kind != "lion") tween.Parallel().TweenProperty(body, "scale:y", baseScale.Y * .954f, .064);
            tween.TweenCallback(Callable.From(() =>
            {
                if (attackPose != null && !_inShell) SetPose(attackPose, size);
                else body.Scale = baseScale;
            }));
            tween.TweenProperty(body, "position", new Vector2(-reach, -lift), .085).SetEase(Tween.EaseType.In);
            tween.Parallel().TweenProperty(body, "rotation", tilt, .085);
            tween.TweenInterval(miss ? .17 : .052);
            if (lift > 0 || _kind is "giant" or "blacksmith")
                tween.TweenProperty(body, "position:y", 0f, .09);
            tween.TweenProperty(body, "position:x", -reach * .45f, .115);
            tween.Parallel().TweenProperty(body, "rotation", 0f, .115);
            tween.TweenCallback(Callable.From(() => SetPose(_inShell && hitPose != null ? hitPose : idlePose)));
        }

        private void Idle()
        {
            Reset();
            if (_grounded || (!_flies && !IsMounted)) return;

            _bodyTween = body.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.InOut);
            Vector2 rise = new(0f, IsMounted ? -2f : -13f);
            double half = _flies ? 0.24 : 0.95;
            if (_wingDown != null)
                _bodyTween.TweenCallback(Callable.From(() => SetPose(_wingDown)));
            _bodyTween.TweenProperty(body, "position", rise, half);
            if (_wingDown != null)
                _bodyTween.TweenCallback(Callable.From(() => SetPose(idlePose)));
            _bodyTween.TweenProperty(body, "position", Vector2.Zero, half);
        }

        private void GroundPose()
        {
            SetPose(_landed ?? _wingDown ?? idlePose,.53f);
            body.Offset -= new Vector2(0,baseline/body.Scale.Y);
        }

        private void KnockDown()
        {
            _grounded = true;
            var fall = _bodyTween!;
            fall.TweenProperty(body,"position",new Vector2(18,-12),.075);
            fall.Parallel().TweenProperty(body,"rotation",-.21f,.075);
            fall.TweenCallback(Callable.From(()=>SetPose(_wingDown ?? idlePose,.94f)));
            fall.TweenProperty(body,"position",new Vector2(8,-baseline),.20).SetEase(Tween.EaseType.In);
            fall.Parallel().TweenProperty(body,"rotation",-.07f,.20);
            fall.TweenCallback(Callable.From(()=>
            {
                body.Position = new Vector2(8,0);
                body.Rotation = 0;
                GroundPose();
                MegaCrit.Sts2.Core.Commands.SfxCmd.Play("event:/sfx/enemy/enemy_attacks/owl_magistrate/owl_magistrate_hurt",.54f);
            }));
            fall.TweenProperty(body,"position",new Vector2(4,-9),.07);
            fall.TweenProperty(body,"position",Vector2.Zero,.105).SetEase(Tween.EaseType.In);
            fall.TweenCallback(Callable.From(Idle));
        }

        private void TakeOff()
        {
            _grounded = false;
            var leap = _bodyTween!;
            leap.TweenProperty(body,"position:y",4f,.08);
            leap.TweenCallback(Callable.From(()=>
            {
                SetPose(_launch ?? idlePose,.90f);
                body.Position = new Vector2(0,-baseline);
            }));
            leap.TweenProperty(body,"position:y",-baseline-10,.08);
            leap.TweenCallback(Callable.From(()=>SetPose(_wingDown ?? idlePose)));
            leap.TweenProperty(body,"position:y",-31f,.18);
            leap.Parallel().TweenProperty(body,"rotation",.075f,.16);
            leap.TweenCallback(Callable.From(()=>SetPose(idlePose)));
            leap.TweenProperty(body,"position:y",0f,.20).SetTrans(Tween.TransitionType.Sine);
            leap.Parallel().TweenProperty(body,"rotation",0f,.20);
            leap.TweenCallback(Callable.From(Idle));
        }

        private void RapidFlutter()
        {
            for (int i = 0; i < 4; i++)
            {
                _bodyTween!.TweenCallback(Callable.From(() => SetPose(_wingDown ?? idlePose)));
                _bodyTween.TweenProperty(body, "position:y", -10f, 0.065);
                _bodyTween.TweenCallback(Callable.From(() => SetPose(idlePose)));
                _bodyTween.TweenProperty(body, "position:y", 0f, 0.065);
            }
            _bodyTween!.TweenCallback(Callable.From(Idle));
        }

        internal void Flee(NCreature node,float duration,bool goblin)
        {
            Reset();
            var shadow=node.Visuals.GetNodeOrNull<Sprite2D>("VillageGroundShadow");
            float scale=body.Scale.X;
            var view=body.GetViewportRect();
            var transform=node.Visuals.GetGlobalTransformWithCanvas();
            float distance=(view.End.X-transform.Origin.X+220)/Mathf.Max(.1f,transform.X.Length());
            int lastStep=-1;
            float steps=Mathf.Clamp(distance/(goblin?136f:196f),2,6);
            _bodyTween=body.CreateTween();
            _bodyTween.TweenMethod(Callable.From<float>(t=>
            {
                float turn=Mathf.SmoothStep(.08f,.265f,t);
                float u=Mathf.Clamp((t-.19f)/.81f,0,1);
                float weight=Mathf.SmoothStep(0,.13f,u);
                float stride=Mathf.Tau*steps*(.69f*u+.31f*u*u);
                float hop=Mathf.Abs(Mathf.Sin(stride));
                float crouch=Mathf.Sin(Mathf.Pi*Mathf.SmoothStep(0,.26f,t));
                float side=Mathf.Cos(Mathf.Pi*turn);
                float x=distance*u*(.32f+.68f*u)-12*crouch;
                body.Scale=scale*new Vector2((side<0?-1:1)*Mathf.Max(.075f,Mathf.Abs(side)),1-.14f*crouch);
                body.Position=new Vector2(x,-hop*weight*(goblin?22:13));
                body.Rotation=.09f*weight+.04f*Mathf.Sin(stride);
                _rig?.Stride(stride,weight);
                int step=Mathf.FloorToInt(stride/Mathf.Pi);
                if(u>0 && step>lastStep && x<distance-165)
                {
                    lastStep=step;
                    VillageActionEffects.Dust(node.Visuals,new Vector2(x-20,0),goblin ? .56f : .86f);
                }
                if(shadow!=null) shadow.Position=new Vector2(x,shadow.Position.Y);
            }),0f,1f,duration);
        }

        internal void BeginMove(string move)
        {
            if(_dead || _coveringEye || !body.IsInsideTree()) return;
            _rig?.Gesture(move);
            if(rotor!=null && move is "FORTIFY_WEAK" or "FORTIFY_VULNERABLE")
                SpinRotor(.24f,.6);
            if(move=="WATCH") Play("Cast");
        }

        internal void Play(string trigger)
        {
            if (trigger == "Revive")
            {
                _rig?.Cue("Revive");
                _coveringEye = false;
                _grounded = false;
                _dead = false;
                _rotorTween?.Play();
                Idle();
                return;
            }
            if (_dead || !body.IsInsideTree())
                return;

            if (_coveringEye && trigger != "Dead") return;
            if (_grounded && trigger is not ("Dead" or "Hit" or "VillageTakeOff")) return;
            if(_kind=="bag" && trigger is "Hit" or "VillageBagImpact")
            {
                if(trigger=="VillageBagImpact") _rig?.Impact();
                return;
            }
            if(trigger=="Hit" && _rig!=null) { _rig.Impact(); return; }
            _rig?.Cue(trigger);
            if(_kind=="lion" && trigger is "VillageBite" or "VillageClaws" or "VillageRoar") { Reset(); return; }
            if(trigger=="VillageSnakeBite") { Reset(); return; }
            if (rotor != null)
            {
                switch (trigger)
                {
                    case "VillageMillBlades":
                        SpinRotor(1.15f, 0.62);
                        return;
                    case "VillageMillHeadwind":
                        VillageYards.SetWind(_windSign = -1);
                        SpinRotor(2.25f, 1.48);
                        return;
                    case "VillageMillTailwind":
                        VillageYards.SetWind(_windSign = 1);
                        SpinRotor(2.25f, 1.48);
                        return;
                    case "Cast":
                    case "PowerUp":
                        return;
                }
            }

            Reset();
            if (trigger=="Dead" && burnable is { Burned:true } && VillageHayFire.Ignite(body))
            {
                _dead=true;
                return;
            }
            _bodyTween = body.CreateTween().SetTrans(Tween.TransitionType.Quad)
                .SetEase(Tween.EaseType.Out);
            switch (trigger)
            {
                case "VillageMiss":
                case "VillageClub":
                case "VillageCut":
                case "VillageRiposte":
                case "VillageCharge":
                case "VillageHorns":
                    _bodyTween.SetSpeedScale(VillageImpact.Speed);
                    _rig?.Perform(_bodyTween,trigger);
                    _bodyTween.TweenCallback(Callable.From(Idle));
                    return;
                case "VillageDrink":
                    if(VillageArt.FindTexture(prefix+"_drink.png") is { } drink) SetPose(drink);
                    _bodyTween.SetSpeedScale(VillageImpact.Speed);
                    _rig?.Perform(_bodyTween,trigger);
                    _bodyTween.TweenCallback(Callable.From(Idle));
                    return;
                case "VillageKnockDown":
                    KnockDown();
                    return;
                case "VillageTakeOff":
                    TakeOff();
                    return;
                case "VillageFlutter":
                    RapidFlutter();
                    return;
                case "VillageSpearThrow":
                    if (_raise != null) SetPose(_raise, 1.14f);
                    _bodyTween.TweenProperty(body, "rotation", .105f, .135);
                    _bodyTween.TweenProperty(body, "rotation", -.08f, .055);
                    break;
                case "VillageShot":
                    if (attackPose != null) SetPose(attackPose);
                    body.Rotation = -.08f;
                    _bodyTween.TweenProperty(body, "rotation", 0f, .145);
                    _bodyTween.TweenInterval(.10);
                    break;
                case "VillageReload":
                    if (_reload != null) SetPose(_reload);
                    _bodyTween.TweenProperty(body, "rotation", -.065f, .19);
                    _bodyTween.TweenProperty(body, "rotation", -.025f, .11);
                    _bodyTween.TweenProperty(body, "rotation", -.06f, .13);
                    break;
                case "VillageTorch":
                    if (_torch != null) SetPose(_torch);
                    _bodyTween.TweenProperty(body, "position:x", -26f, .16);
                    _bodyTween.TweenInterval(.15);
                    break;
                case "VillageFeelers":
                    for(int i=0;i<3;i++)
                    {
                        if (i>0) _bodyTween.TweenCallback(Callable.From(()=>_rig?.Cue("VillageFeelers")));
                        _bodyTween.TweenProperty(body,"position",new Vector2(-59,8),.10);
                        _bodyTween.Parallel().TweenProperty(body,"rotation",-.079f,.10);
                        _bodyTween.TweenProperty(body,"position",Vector2.Zero,.11);
                        _bodyTween.Parallel().TweenProperty(body,"rotation",0f,.11);
                    }
                    _bodyTween.TweenCallback(Callable.From(Idle));
                    return;
                case "VillageShellRoll":
                    var center = body.GetRect().GetCenter()*body.Scale;
                    void Roll(float u)
                    {
                        float travel=Mathf.Sin(u*Mathf.Pi);
                        body.Rotation=-Mathf.Tau*travel;
                        body.Position=center-center.Rotated(body.Rotation)+new Vector2(-260*travel,-30*travel);
                    }
                    _bodyTween.TweenMethod(Callable.From<float>(Roll),0f,1f,.64).SetTrans(Tween.TransitionType.Linear);
                    _bodyTween.TweenCallback(Callable.From(Idle));
                    return;
                case "VillageSlimeSpit":
                    if (attackPose != null)
                        SetPose(attackPose);
                    _bodyTween.TweenProperty(body, "position:x", -16f, 0.12);
                    _bodyTween.TweenInterval(0.44);
                    break;
                case "VillageDagger":
                case "VillageCoals":
                case "VillageSmokeThrow":
                    string action = trigger switch
                    {
                        "VillageDagger" => "_dagger",
                        "VillageCoals" => "_coals",
                        _ => "_attack"
                    };
                    if (VillageArt.FindTexture(prefix + action + ".png") is { } pose)
                        SetPose(pose);
                    _bodyTween.TweenProperty(body, "position:x", -22f, 0.12);
                    _bodyTween.TweenInterval(0.20);
                    break;
                case "Dead":
                    _dead = true;
                    _rotorTween?.Pause();
                    if (_kind == "lion")
                    {
                        _bodyTween.SetTrans(Tween.TransitionType.Linear);
                        _bodyTween.TweenMethod(Callable.From<float>(v=>_rig?.Collapse(v)),0f,1f,VillageLion.FallTime);
                        _bodyTween.Parallel().TweenCallback(Callable.From(() =>
                            VillageActionEffects.Dust(body.GetParent(),new Vector2(-height*.46f,0),1.55f))).SetDelay(.345);
                        _bodyTween.Parallel().TweenCallback(Callable.From(() =>
                            VillageActionEffects.Dust(body.GetParent(),new Vector2(height*.29f,0),1f))).SetDelay(.48);
                        _bodyTween.Parallel().TweenProperty(body,"self_modulate",new Color(.74f,.62f,.54f,1f),.33);
                        _bodyTween.Parallel().TweenProperty(body,"self_modulate:a",0f,.17).SetDelay(VillageLion.FallTime-.17f);
                        return;
                    }
                    if (hitPose != null && !IsMounted)
                        SetPose(hitPose, 0.88f);
                    _bodyTween.TweenProperty(body, "rotation", -0.48f, 0.42);
                    _bodyTween.Parallel().TweenProperty(body, "self_modulate:a", 0.08f, 0.42);
                    return;
                case "Hit":
                    // Recoil is driven by the live rig. Never replace a body on impact.
                    var recoil = _kind switch
                    {
                        "goblin" or "spearman" or "crow" => new Vector2(26, -13),
                        "giant" or "blacksmith" or "windmill" or "snail" => new Vector2(6, 0),
                        "knight" when IsMounted => new Vector2(3, -1),
                        "horse" when CarryingRider => new Vector2(3, -1),
                        "giant_eye" or "boar" => Vector2.Zero,
                        _ => new Vector2(15, -4)
                    };
                    _bodyTween.TweenProperty(body, "position", recoil, .08);
                    _bodyTween.Parallel().TweenProperty(body, "rotation", recoil.X * .0018f, .08);
                    _bodyTween.Parallel().TweenProperty(body, "self_modulate", new Color(1f, 0.52f, 0.42f), 0.08);
                    _bodyTween.TweenProperty(body, "position", -recoil*.14f,.14);
                    _bodyTween.Parallel().TweenProperty(body, "rotation", -.0006f*recoil.X,.14);
                    break;
                case "Cast":
                case "PowerUp":
                    _bodyTween.TweenProperty(body, "scale", body.Scale * new Vector2(1.035f,.94f), .065);
                    _bodyTween.TweenProperty(body,"scale",body.Scale*new Vector2(.985f,1.095f),.12);
                    _bodyTween.Parallel().TweenProperty(body, "self_modulate", new Color(1.25f, 1.13f, 0.77f), 0.15);
                    break;
                case "Idle":
                    Idle();
                    return;
                default:
                    if (IsMounted && attackPose != null)
                    {
                        SetPose(attackPose);
                        _bodyTween.TweenInterval(.31);
                        break;
                    }
                    Strike(_bodyTween, false);
                    _bodyTween.TweenProperty(body, "position", Vector2.Zero, .14);
                    _bodyTween.TweenCallback(Callable.From(Idle));
                    return;
            }
            _bodyTween.TweenProperty(body, "position", Vector2.Zero, 0.22);
            _bodyTween.Parallel().TweenProperty(body, "scale", body.Scale, 0.22);
            _bodyTween.Parallel().TweenProperty(body, "rotation", 0f, 0.22);
            _bodyTween.Parallel().TweenProperty(body, "self_modulate", Colors.White, 0.22);
            _bodyTween.TweenCallback(Callable.From(Idle));
        }
    }
}

[HarmonyPatch]
internal static class VillageChestArt
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(NTreasureButton), nameof(NTreasureButton.Setup))]
    private static void Setup(NTreasureButton __instance, ActModel act, Node2D ____chestNode)
    {
        if (act is not Village)
            return;

        string path = VillageArt.Landscape("chest");
        if (!ResourceLoader.Exists(path))
            return;
        var texture = GD.Load<Texture2D>(path);
        var sprite = new Sprite2D
        {
            Name = "VillageChest",
            Texture = texture,
            Position = new Vector2(0, -50),
            Scale = Vector2.One * (220f / texture.GetWidth())
        };
        ____chestNode.SelfModulate = Colors.Transparent;
        ____chestNode.AddChild(sprite);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(NTreasureButton), nameof(NTreasureButton.UpdateChestSkin))]
    private static void Highlight(bool showOutline, Node2D ____chestNode)
    {
        if (____chestNode.GetNodeOrNull<Sprite2D>("VillageChest") is { } sprite)
            sprite.SelfModulate = showOutline ? new Color(1.28f, 1.18f, 0.95f) : Colors.White;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(NTreasureButton), nameof(NTreasureButton.AnimOut))]
    private static void ReactToOpen(Node2D ____chestNode)
    {
        if (____chestNode.GetNodeOrNull<Sprite2D>("VillageChest") is not { } sprite)
            return;
        if (VillageArt.FindTexture(VillageArt.Landscape("chest_open")) is { } opened && sprite.Texture != opened)
            SetChestFrame(sprite, opened);
        var tween = sprite.CreateTween().SetTrans(Tween.TransitionType.Sine);
        tween.TweenProperty(sprite, "rotation", -0.12f, 0.12);
        tween.TweenProperty(sprite, "rotation", 0.0f, 0.2);
        if (VillageArt.FindTexture(VillageArt.Landscape("chest_glow")) is { } glow)
            tween.TweenCallback(Callable.From(() => SetChestFrame(sprite, glow)));
    }

    private static void SetChestFrame(Sprite2D sprite, Texture2D texture)
    {
        float oldHeight = sprite.Texture.GetHeight() * sprite.Scale.Y;
        sprite.Texture = texture;
        sprite.Scale = Vector2.One * (240f / texture.GetWidth());
        sprite.Position += new Vector2(0, (oldHeight - texture.GetHeight() * sprite.Scale.Y) * 0.5f);
    }
}





