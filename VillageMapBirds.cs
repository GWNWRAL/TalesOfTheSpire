using Godot;

namespace VillageAct;

// Loose flights follow the terrain. Each bird alternates a few strokes with a glide.
internal sealed class VillageMapBirds
{
    private static readonly Color Ink = new("151a20");
    private static readonly Color FarWing = new("252b31");
    private static readonly Vector2[] Body = [
        new(-18,-2), new(-8,-1), new(-3,-3), new(5,-2), new(8,-3),
        new(11,-2), new(12,-1), new(17,0), new(11,1), new(6,2),
        new(1,3), new(-6,2), new(-17,4)];
    // Wrist ahead of shoulder, separated primaries trailing the tip.
    private static readonly Vector2[] Wing = [
        new(5,0), new(7,-10), new(6,-16), new(2,-25), new(2,-20),
        new(-2,-27), new(-1,-20), new(-6,-26), new(-4,-19),
        new(-10,-23), new(-7,-17), new(-13,-19), new(-7,-13),
        new(-6,-8), new(-7,0)];

    private sealed class Bird(int index, float phase, float size)
    {
        public readonly Node2D Sprite = new() { Name = $"VillageCrow_{index}", Visible = false };
        private float _stroke, _sweep;
        public void Paint()
        {
            void DrawWing(float lift, Color color)
            {
                if (Math.Abs(lift) < .04f) return;
                Sprite.DrawSetTransform(Vector2.Zero, _sweep * Math.Sign(lift), new(1, lift));
                Sprite.DrawColoredPolygon(Wing, color);
            }
            DrawWing(_stroke + .38f, FarWing);
            Sprite.DrawSetTransform(Vector2.Zero);
            Sprite.DrawColoredPolygon(Body, Ink);
            DrawWing(_stroke - .38f, Ink);
        }
        public void Move(float time, Vector2 point, float k, int direction)
        {
            float glide = Mathf.SmoothStep(-.35f, .55f, Mathf.Sin(time * 2.2f + phase));
            float beat = time * (17 + size * 3) + phase * 5;
            _stroke = Mathf.Lerp(.08f, Mathf.Sin(beat) * .82f, glide);
            _sweep = -.23f + .19f * Mathf.Cos(beat) * glide;
            Sprite.Position = point + Vector2.Down * (k * (_stroke * 2 + 9 * Mathf.Sin(time * 1.5f + phase)));
            Sprite.Scale = new Vector2(direction, 1) * (size * k);
            Sprite.Rotation = direction * (-.09f + .13f * Mathf.Sin(time * 1.2f + phase));
            Sprite.Modulate = new(1, 1, 1, Mathf.Clamp(.88f * k, .52f, .94f));
            Sprite.QueueRedraw();
        }
    }

    private readonly List<(Bird bird, Vector2 offset, int band)> _birds = [];
    private float _time;
    public VillageMapBirds(Node2D layer, float top, float bottom, int seed)
    {
        var random = new Random(seed);
        for (int band = 0; bottom - band * 850 >= top - 420; band++)
        {
            int count = random.Next(5, 8);
            for (int i = 0; i < count; i++)
            {
                var bird = new Bird(_birds.Count, random.NextSingle() * Mathf.Tau, .54f + .28f * random.NextSingle());
                layer.AddChild(bird.Sprite);
                bird.Sprite.Draw += bird.Paint;
                float x = i * 54 + random.Next(-13, 14);
                float y = bottom - band * 850 + random.Next(-58, 59) + (i % 2 == 0 ? 22 : -22);
                _birds.Add((bird, new(x, y), band));
            }
        }
    }

    public void Update(float delta, Vector2 focus, float height, Func<Vector2, Vector2> project, Func<Vector2, float> depth)
    {
        _time += delta;
        foreach (var (bird, offset, band) in _birds)
        {
            float t = (_time + 3 + band * 7.4f) % 16;
            int direction = band % 2 == 0 ? 1 : -1;
            float x = (t - 5) * 315 - offset.X;
            var ground = new Vector2(focus.X + direction * x, offset.Y - x * .14f + 47 * Mathf.Sin(t * .88f));
            float k = depth(ground);
            var point = project(ground) - Vector2.Down * (k * 170);
            bird.Sprite.Visible = Math.Abs(point.Y - focus.Y) < height * .56f && Math.Abs(x) < 1750;
            if (bird.Sprite.Visible) bird.Move(_time, point, k, direction);
        }
    }
}
