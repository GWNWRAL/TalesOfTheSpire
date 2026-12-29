using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;

namespace VillageAct;

internal static class VillageCombatEffects
{
    private static GradientTexture2D? _windStreak;
    private static GradientTexture2D? _slimeDrop;

    internal static async Task ThrowSpear(Creature source, IReadOnlyList<Creature> targets)
    {
        var speed = SaveManager.Instance.PrefsSave.FastMode;
        if (speed == FastModeType.Instant || source.GetCreatureNode() is not { } from ||
            NCombatRoom.Instance?.CombatVfxContainer is not { } container ||
            VillageArt.FindTexture(VillageArt.Root + "monsters/thrown_spear.png") is not { } texture)
            return;

        VillageMonsterArt.ReleaseSpear(from, speed == FastModeType.Fast ? .22 : .34);
        var origin = from.VfxSpawnPosition;
        if (from.Visuals.GetNodeOrNull<Sprite2D>("%Visuals") is { } pose)
        {
            var rect = pose.GetRect();
            origin = pose.ToGlobal(rect.Position + rect.Size * new Vector2(.09f, .48f));
        }
        float duration = speed == FastModeType.Fast ? 0.22f : 0.34f;
        foreach (var target in targets.Where(target => target.IsAlive))
        {
            if (target.GetCreatureNode() is not { } to)
                continue;
            var tip = to.VfxSpawnPosition;
            var projectile = new Node2D { Name = "VillageThrownSpear" };
            container.AddChild(projectile);
            projectile.GlobalPosition = origin;
            var shaft = new Sprite2D
            {
                Texture = texture, Centered = false, Offset = new Vector2(0, -texture.GetHeight() * 0.36f),
                Scale = new Vector2(147f / texture.GetWidth(), 0.29f)
            };
            var trail = new Line2D
            {
                Width = 8, DefaultColor = new Color(1f, 0.9f, 0.7f, 0.65f),
                Points = [new Vector2(20, 0), new Vector2(194, 0)],
                WidthCurve = new Curve()
            };
            trail.WidthCurve.AddPoint(new Vector2(0, 1));
            trail.WidthCurve.AddPoint(new Vector2(1, 0));
            projectile.AddChild(trail);
            projectile.AddChild(shaft);
            var travel = projectile.CreateTween();
            travel.TweenMethod(Callable.From<float>(t =>
            {
                projectile.GlobalPosition = origin.Lerp(tip, t) + Vector2.Up * (180f * t * (1f - t));
                var velocity = tip - origin + Vector2.Up * (180f * (1f - 2f * t));
                projectile.GlobalRotation = (-velocity).Angle();
            }), 0f, 1f, duration);
            travel.TweenProperty(projectile, "modulate:a", 0f, 0.1);
            travel.TweenCallback(Callable.From(projectile.QueueFree));
        }
        await Cmd.Wait(duration);
    }

    internal static void Throw(Creature source, Creature target, Color color, bool smoke)
    {
        if (source.GetCreatureNode() is not { } from || target.GetCreatureNode() is not { } to ||
            NCombatRoom.Instance?.CombatVfxContainer is not { } container)
            return;

        var projectile = new Polygon2D
        {
            Polygon = [new(-9, -4), new(-3, -9), new(6, -7), new(10, 1), new(5, 8), new(-7, 6)],
            Color = color
        };
        container.AddChild(projectile);
        projectile.GlobalPosition = from.VfxSpawnPosition + new Vector2(-25, -16);
        var destination = to.VfxSpawnPosition + (smoke ? new Vector2(-28, 42) : Vector2.Zero);
        var apex = (projectile.GlobalPosition + destination) / 2f + new Vector2(smoke ? -58 : 0, -84);
        var tween = projectile.CreateTween();
        tween.TweenProperty(projectile, "global_position", apex, 0.16);
        tween.TweenProperty(projectile, "global_position", destination, 0.18);
        tween.Parallel().TweenProperty(projectile, "rotation", Mathf.Tau, 0.18);
        tween.TweenCallback(Callable.From(() =>
        {
            if (smoke)
                container.AddChildSafely(NSmokePuffVfx.Create(target, NSmokePuffVfx.SmokePuffColor.Purple));
            else
                container.AddChildSafely(NFireBurstVfx.Create(destination, 0.55f));
            projectile.QueueFree();
        }));
    }

    internal static Node? Smoke(Creature creature)
    {
        if (creature.GetCreatureNode() is not { } node)
            return null;

        var texture = new GradientTexture2D
        {
            Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1, 0.5f),
            Gradient = new Gradient { Colors = [new Color(0.32f, 0.27f, 0.37f, 0.37f), Colors.Transparent] }
        };
        var cloud = new CpuParticles2D
        {
            Name = "VillageSmoke", Texture = texture, Position = new Vector2(0, -35), Amount = 18,
            Lifetime = 1.45, Preprocess = 1.0, Gravity = new Vector2(5, -42), Direction = Vector2.Up,
            Spread = 75f, InitialVelocityMin = 8f, InitialVelocityMax = 30f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(50, 14), ScaleAmountMin = 0.9f, ScaleAmountMax = 1.9f
        };
        node.AddChild(cloud);
        return cloud;
    }

    internal static void SlimeSpray(Creature source, Creature target)
    {
        if (source.GetCreatureNode() is not { } from || target.GetCreatureNode() is not { } to ||
            target.GetVfxContainer() is not { } container)
            return;

        // Launch at the mouth on the snail's stretched pose.
        var origin = from.VfxSpawnPosition;
        if (from.Visuals.GetNodeOrNull<Sprite2D>("%Visuals") is { } pose)
        {
            var rect = pose.GetRect();
            origin = pose.ToGlobal(rect.Position + rect.Size * new Vector2(0.17f, 0.54f));
        }

        var spray = new Node2D { Name = "VillageSlimeSpray" };
        container.AddChild(spray);
        var start = spray.ToLocal(origin);
        var end = spray.ToLocal(to.VfxSpawnPosition);
        for (int i = 0; i < 5; i++)
        {
            int track = i;
            var glob = new Sprite2D
            {
                Texture = SlimeDropTexture,
                Position = start,
                Scale = Vector2.One * (i == 0 ? 1.0f : 0.34f + 0.10f * i),
                Visible = false
            };
            spray.AddChild(glob);
            var landing = end + new Vector2((i - 2) * 13f, (i - 2) * 11f);
            var travel = glob.CreateTween();
            travel.TweenInterval(0.045 * i);
            travel.TweenCallback(Callable.From(glob.Show));
            travel.TweenMethod(Callable.From<float>(t =>
            {
                glob.Position = start.Lerp(landing, t) + Vector2.Up * (62f + track * 22f) * (4f * t * (1f - t));
                glob.Rotation = 0.15f - t * 0.23f;
            }), 0f, 1f, 0.29 + i * 0.012);
            travel.TweenCallback(Callable.From(() =>
            {
                if (track == 0)
                    SplashSlime(spray, landing);
                glob.QueueFree();
            }));
        }

        var cleanup = spray.CreateTween();
        cleanup.TweenInterval(1.05);
        cleanup.TweenCallback(Callable.From(spray.QueueFree));
    }

    private static Texture2D SlimeDropTexture => _slimeDrop ??= new GradientTexture2D
    {
        Width = 46, Height = 28, Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.4f, 0.36f), FillTo = new Vector2(0.93f, 0.66f),
        Gradient = new Gradient
        {
            Offsets = [0f, 0.33f, 0.75f, 1f],
            Colors = [new Color("d6e494"), new Color("98b94d"), new Color("577236"), new Color(0.24f, 0.31f, 0.11f, 0f)]
        }
    };

    private static void SplashSlime(Node2D parent, Vector2 at)
    {
        var splash = new CpuParticles2D
        {
            Name = "SlimeSplash", Texture = SlimeDropTexture, Position = at,
            Amount = 14, Lifetime = 0.44, Emitting = false, OneShot = true, Explosiveness = 1f,
            Direction = Vector2.Up, Spread = 70f, Gravity = new Vector2(0f, 420f),
            InitialVelocityMin = 85f, InitialVelocityMax = 245f,
            ScaleAmountMin = 0.18f, ScaleAmountMax = 0.5f
        };
        parent.AddChild(splash);
        splash.Emitting = true;
    }

    internal static Node2D? StartWind(Creature creature, bool tailwind)
    {
        if (creature.GetCreatureNode() is not { } node)
            return null;

        var wind = new Node2D
        {
            Name = tailwind ? "VillageTailwind" : "VillageHeadwind",
            Position = node.Visuals.VfxSpawnPosition.Position + new Vector2(0f, tailwind ? -18f : 22f)
        };
        node.Visuals.AddChild(wind);
        wind.AddChild(CreateWindParticles(tailwind, burst: false));
        return wind;
    }

    internal static void Gust(Node2D wind, bool tailwind)
    {
        var gust = CreateWindParticles(tailwind, burst: true);
        gust.Finished += gust.QueueFree;
        wind.AddChild(gust);
        gust.Emitting = true;
    }

    private static CpuParticles2D CreateWindParticles(bool tailwind, bool burst)
    {
        _windStreak ??= new GradientTexture2D
        {
            Width = 128, Height = 10, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
            Gradient = new Gradient
            {
                Offsets = [0f, 0.45f, 1f],
                Colors = [Colors.White, new Color(1f, 1f, 1f, 0.65f), new Color(1f, 1f, 1f, 0f)]
            }
        };

        var direction = tailwind ? 1f : -1f;
        return new CpuParticles2D
        {
            Name = burst ? "WindGust" : "WindFlow",
            Texture = _windStreak,
            Position = new Vector2(-direction * (burst ? 225f : 135f), 0f),
            Amount = burst ? 20 : 14,
            Lifetime = burst ? 0.8 : 1.2,
            Preprocess = burst ? 0.0 : 0.75,
            Emitting = !burst,
            OneShot = burst,
            Explosiveness = burst ? 0.8f : 0f,
            LocalCoords = true,
            Direction = new Vector2(direction, 0f),
            Gravity = Vector2.Zero,
            Spread = 7f,
            InitialVelocityMin = burst ? 420f : 180f,
            InitialVelocityMax = burst ? 580f : 270f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(40f, burst ? 92f : 68f),
            ScaleAmountMin = burst ? 0.75f : 0.45f,
            ScaleAmountMax = burst ? 1.45f : 0.98f,
            Color = tailwind ? new Color(1f, 0.91f, 0.72f) : new Color(0.65f, 0.86f, 1f),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.17f, 0.7f, 1f],
                Colors = [new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, burst ? 0.88f : 0.65f),
                    new Color(1f, 1f, 1f, 0.43f), new Color(1f, 1f, 1f, 0f)]
            }
        };
    }
}

