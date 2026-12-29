using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace VillageAct;

[HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.SetMap))]
internal static class VillageMap
{
    // Measure all positions in Paths coordinates, before applying the camera.
    private sealed record Prop(Node2D Root, Sprite2D Art, Vector2 Foot, float Delay, int Kind)
    {
        public float Time;
    }
    private record Anchor(Control Node, Vector2 Center, Vector2 Pivot, Vector2 Scale);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<NMapScreen, Scene> Scenes = new();

    // Use the same homography on road vertices, map controls and upright sprite bases.
    // Outside the visible strip the denominator is bounded to avoid a second horizon.
    private const string Common = """
        shader_type canvas_item;
        uniform vec2 focus;
        uniform float height;
        vec2 ground(vec2 p) {
            vec2 d = p-focus;
            float k = 1.0 - 0.56*clamp(d.y/height,-1.1,0.85);
            return focus + d*vec2(1.05,0.82)/k;
        }
        vec2 unproject(vec2 p) {
            vec2 d = p-focus;
            return focus + d*vec2(0.82/1.05,1.0)/max(0.3,0.82+0.56*d.y/height);
        }
        """;
    private const string Noise = """

        float hash21(vec2 p){
            vec3 v=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
            v+=dot(v,v.yzx+33.33);
            return fract((v.x+v.y)*v.z);
        }
        float cloud(vec2 p){
            vec2 i=floor(p);
            vec2 f=fract(p);
            f=f*f*(3.0-2.0*f);
            return mix(mix(hash21(i),hash21(i+vec2(1,0)),f.x),
                       mix(hash21(i+vec2(0,1)),hash21(i+vec2(1,1)),f.x),f.y);
        }
        float fog(vec2 p){
            return .58*cloud(p)+.28*cloud(p*2.07+7.0)+.14*cloud(p*4.13+2.0);
        }
        """;
    private const string Field = Noise + "\n" + """
        varying vec2 local;
        void vertex(){ local = VERTEX; }
        void fragment(){
            vec2 p=unproject(local);
            vec2 world=vec2(p.x-focus.x,p.y);
            vec2 uv=vec2(0.5)+world/vec2(2040.,4080.);
            uv=1.-abs(mod(uv,2.)-1.);
            vec3 base=texture(TEXTURE,uv).rgb;
            // The map is seen from above. Only ochre strips ripple in the gusts.
            float seedheads=smoothstep(.07,.24,base.r-base.b)*smoothstep(.23,.55,base.g);
            float gust=sin(world.x*.042-world.y*.025-TIME*2.1+sin(world.y*.018+TIME));
            uv.x+=seedheads*gust*.0013;
            base=texture(TEXTURE,uv).rgb;
            float depth=clamp((local.y-focus.y)/height+.5,0.,1.);
            vec3 ground_color=base*vec3(.86,.87,.94)+vec3(.0,.01,.025);
            // Narrow banks of moving mist belong to the terrain, not to the screen.
            vec2 q=world/vec2(330.,76.);
            float coverage=fog(q-vec2(TIME*.095,0.));
            float bank=sin(q.y*.97+1.3*cloud(q*.21+vec2(TIME*.045,0.)));
            float mist=smoothstep(.28,.81,coverage)*smoothstep(.23,.91,bank);
            float haze=.15*pow(1.-depth,3.)+mist*(.31-.14*depth);
            vec2 sky=world/vec2(770.,540.)-vec2(TIME*.053,TIME*.016);
            float sunlight=smoothstep(.30,.78,cloud(sky)+.16*cloud(sky*2.7));
            ground_color*=mix(vec3(.92,.94,.98),vec3(1.14,1.08,1.),sunlight);
            ground_color+=vec3(.057,.037,.007)*sunlight*(1.-depth);
            COLOR=vec4(mix(ground_color,vec3(.76,.82,.82),haze),1.);
        }
        """;
    private const string EdgeFog = """
        uniform vec2 ends;
        uniform vec2 span;
        void fragment(){
            vec2 p=UV*span;
            vec2 q=(p+focus)/vec2(280.,167.);
            float billow=cloud(q+vec2(.056*TIME,-.094*TIME));
            float side=min(UV.x,1.-UV.x);
            float veil=1.-smoothstep(.004,.115+.13*billow,side);
            float limit=max(ends.x*(1.-smoothstep(0.,.17+.11*billow,UV.y)),
                            ends.y*smoothstep(.83-.09*billow,1.,UV.y));
            float edge=max(veil,limit*.8);
            if(edge<.001){ COLOR=vec4(0.); }
            else {
                float w=fog(q*vec2(1.4,2.3)-vec2(TIME*.083,TIME*.071));
                vec3 color=mix(vec3(.45,.53,.56),vec3(.83,.84,.79),w);
                COLOR=vec4(color,edge*(.42+.49*w));
            }
        }
        """;
    private const string Ink = """
        varying vec2 local;
        uniform vec2 origin;
        uniform vec2 extent;
        void vertex(){ local=VERTEX; }
        void fragment(){
            vec2 uv=(unproject(local+origin)-origin)/extent;
            COLOR = texture(TEXTURE,uv)*step(0.0,min(uv.x,uv.y))*step(max(uv.x,uv.y),1.0);

        }
        """;
    private static ShaderMaterial Material(string body) => new() { Shader = new Shader { Code = Common + "\n" + body } };

    private sealed class Scene(Control paths, Node2D layer, NMapScreen screen)
    {
        public readonly List<Anchor> Points = [];
        public readonly List<Anchor> Dots = [];
        public readonly List<Prop> Props = [];
        public readonly ShaderMaterial Road = Material("void vertex(){ VERTEX=ground(VERTEX); }");
        public readonly ShaderMaterial Grass = Material(Field);
        private readonly ShaderMaterial _ink = Material(Ink);
        public VillageMapBirds? Birds;
        public VillageLeaves? Leaves;
        public readonly ColorRect Border = new()
        {
            Name = "VillageBorderFog", MouseFilter=Control.MouseFilterEnum.Ignore,
            Material = Material(Noise + "\n" + EdgeFog)
        };
        private float _windTime;
        public readonly Node2D Sky = new() { Name = "VillageSky" };
        public Control? Marked;
        private Vector2 _focus;
        private float _height;
        private bool _dirty = true;

        private float Depth(Vector2 p) => 1 / (1 - .56f * Mathf.Clamp((p.Y - _focus.Y) / _height, -1.1f, .85f));
        private Vector2 Project(Vector2 p) => _focus + (p - _focus) * new Vector2(1.05f, .82f) * Depth(p);
        public Vector2 Unproject(Vector2 p)
        {
            if (_height <= 0) return p;
            var origin = paths.ToLocalPosition(screen.Drawings);
            var d = p + origin - _focus;
            return _focus - origin + d * new Vector2(.82f / 1.05f, 1) / Math.Max(.3f, .82f + .56f * d.Y / _height);
        }
        public void Reset()
        {
            _dirty = true;
            foreach (var prop in Props) prop.Time = 0;
        }
        public void Clear()
        {
            screen.Opened -= Reset;
            if (GodotObject.IsInstanceValid(Sky)) Sky.QueueFree();
            foreach (var child in screen.Drawings.GetChildren())
                if (child.GetNodeOrNull<TextureRect>("DrawViewportTextureRect") is { } t && t.Material == _ink)
                    t.Material = null;
        }
        public void Update(float delta)
        {
            if (!layer.IsInsideTree()) return;
            var focus = paths.ToLocalPosition(screen) + screen.Size / 2;
            float height = screen.Size.Y;
            if (height < 1) return;
            bool moved = _dirty || focus != _focus || height != _height;
            if (moved)
            {
                Sky.GlobalTransform = layer.GlobalTransform;
                _focus = focus;
                _height = height;
                _dirty = false;
                foreach (var mat in new[] { Road, Grass, _ink })
                {
                    mat.SetShaderParameter("focus", focus);
                    mat.SetShaderParameter("height", height);
                }
                Border.Position=focus-screen.Size*.5f;
                Border.Size=screen.Size;
                var border=(ShaderMaterial)Border.Material;
                border.SetShaderParameter("focus",focus);
                border.SetShaderParameter("span",screen.Size);
                // NMapScreen clamps TheMap to [-600,1800]. Only fade at the stops.
                float scroll = screen.GetNode<Control>("TheMap").Position.Y;
                border.SetShaderParameter("ends", new Vector2(Mathf.SmoothStep(1730,1800,scroll),
                    1f-Mathf.SmoothStep(-600,-530,scroll)));
                foreach (var a in Points)
                {
                    var projected = Project(a.Center);

                    a.Node.Position = projected - a.Pivot;
                    a.Node.Scale = a.Scale * Mathf.Clamp(Depth(a.Center), .72f, 1.24f);
                }
                foreach (var a in Dots)
                {
                    var projected = Project(a.Center);

                    a.Node.Position = projected - a.Pivot;
                    a.Node.Scale = a.Scale * Mathf.Clamp(Depth(a.Center), .58f, 1.35f);
                }
            }
            var marker = screen.GetNode<Control>("TheMap/MapMarker");
            if (marker.Visible && Marked is { } node && GodotObject.IsInstanceValid(node))
            {
                var top = node.Position + node.PivotOffset - new Vector2(marker.Size.X / 2, node.PivotOffset.Y * node.Scale.Y + 35);
                marker.Position = top;
            }
            Birds?.Update(delta, focus, height, Project, Depth);
            _windTime = (_windTime + delta) % 120;
            Leaves?.Drift(_windTime, focus, height, Project, Depth);
            var speed = SaveManager.Instance.PrefsSave.FastMode;
            foreach (var p in Props)
            {
                if (!moved && p.Time > 1) continue;
                var foot = Project(p.Foot);
                float y = (foot.Y - focus.Y) / height;
                if (y < -.54f || y > .76f)
                {
                    if (moved || p.Time > 0) p.Root.Visible = false;
                    p.Time = 0;
                    continue;
                }
                if (moved || !p.Root.Visible)
                {
                    p.Root.Visible = true;
                    p.Root.Position = foot;
                    p.Root.Scale = Vector2.One * Depth(p.Foot);
                    p.Root.Modulate = new Color(1, 1, 1, Mathf.Lerp(.68f, 1f, Mathf.SmoothStep(-.46f, .04f, y)));
                }
                if (p.Time > 1) continue;
                p.Time += delta * (speed == FastModeType.Fast ? 2 : 1);
                float t = speed == FastModeType.Instant ? 1 : Mathf.Clamp((p.Time - p.Delay) / .47f, 0, 1);
                float u = t - 1;
                p.Art.Scale = new Vector2(1, .025f + .975f * (1 + u * u * (2.45f * u + 1.45f)));
            }
            foreach (var child in screen.Drawings.GetChildren())
            {
                if (child.GetNodeOrNull<TextureRect>("DrawViewportTextureRect") is not { } tex) continue;
                if (!moved && tex.Material == _ink) continue;
                _ink.SetShaderParameter("origin", paths.ToLocalPosition(tex));
                _ink.SetShaderParameter("extent", tex.Size);
                tex.Material = _ink;
            }
        }
    }
    private static Vector2 ToLocalPosition(this Control parent, Control child) =>
        parent.GetGlobalTransform().AffineInverse() * child.GlobalPosition;

    [HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen._Process))]
    private static class Scroll
    {
        private static void Postfix(NMapScreen __instance, double delta)
        {
            if (__instance.IsOpen && Scenes.TryGetValue(__instance, out var scene)) scene.Update((float)delta);
        }
    }
    [HarmonyPatch(typeof(NMapMarker), nameof(NMapMarker.SetMapPoint))]
    private static class Marker
    {
        private static void Postfix(NMapMarker __instance, Control node)
        {
            if (__instance.Visible && NMapScreen.Instance is { } screen && Scenes.TryGetValue(screen, out var s)) s.Marked = node;
        }
    }
    [HarmonyPatch(typeof(NMapScreen), "GetRowScrollPos")]
    private static class Row
    {
        private static void Postfix(NMapScreen __instance, int row, ref float __result)
        {
            if (!Scenes.TryGetValue(__instance, out var scene)) return;
            var points = scene.Points.Where(a => ((NMapPoint)a.Node).Point.coord.row == row).ToArray();
            if (points.Length > 0) __result = Mathf.Clamp(__instance.Size.Y * .5f + 150 - points.Average(a => a.Center.Y), -600, 1800);
        }
    }
    [HarmonyPatch]
    private static class Pen
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(NMapDrawings), nameof(NMapDrawings.BeginLineLocal));
            yield return AccessTools.Method(typeof(NMapDrawings), nameof(NMapDrawings.UpdateCurrentLinePositionLocal));
        }
        private static void Prefix(NMapDrawings __instance, ref Vector2 position)
        {
            if (NMapScreen.Instance is { } screen && screen.Drawings == __instance && Scenes.TryGetValue(screen, out var s))
                position = s.Unproject(position);
        }
    }

    private static void Postfix(NMapScreen __instance, ulong seed, RunState ____runState, Control ____pathsContainer,
        Dictionary<MapCoord, NMapPoint> ____mapPointDictionary)
    {
        if (Scenes.TryGetValue(__instance, out var old)) old.Clear();
        Scenes.Remove(__instance);
        if (____runState.Act is not Village) return;
        var layer = new Node2D { Name = "VillageRoads" };
        var scene = new Scene(____pathsContainer, layer, __instance);
        foreach (var dot in ____pathsContainer.GetChildren().OfType<TextureRect>())
            scene.Dots.Add(new(dot, dot.Position + dot.Size / 2, dot.Size / 2, dot.Scale));
        ____pathsContainer.AddChild(layer);
        ____pathsContainer.MoveChild(layer, 0);
        var field = new Sprite2D
        {
            Texture = VillageArt.FindTexture(VillageArt.Landscape("map_field")),
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, 6200, 6200),
            Material = scene.Grass
        };
        layer.AddChild(field);
        var roads = new Node2D { Material = scene.Road };
        layer.AddChild(roads);
        var points = ____mapPointDictionary.ToDictionary(p => p.Key, p => p.Value.Position + p.Value.PivotOffset);
        foreach (var (key, node) in ____mapPointDictionary)
        {
            scene.Points.Add(new(node, points[key], node.PivotOffset, node.Scale));
            // Keep the game's state-dependent tint, with deeper ink over the green hills.
            if (node is NBossMapPoint && node.GetNodeOrNull<TextureRect>("%PlaceholderImage") is { } stamp)
            {
                stamp.Modulate = new Color(.64f,.51f,.58f);
                if (node.GetNodeOrNull<TextureRect>("%PlaceholderOutline") is { } edge)
                    edge.Modulate = new Color(1.28f,1.27f,1.38f);
            }
        }
        var edges = (from pair in ____mapPointDictionary
                     from child in pair.Value.Point.Children
                     select (a: points[pair.Key], b: points[child.coord])).ToArray();
        roads.Draw += () =>
        {
            var brush = new System.Random(unchecked((int)seed));
            foreach (var (a, b) in edges) DrawRoad(roads, a, b, brush);
        };
        var random = new System.Random(unchecked((int)seed));
        var textures = Enumerable.Range(0, 32).Select(i => VillageArt.FindTexture(VillageArt.Landscape($"roadside_{i:00}"))).ToArray();
        // Keep the original spacing independent of the transparent trim on new paintings.
        float[] footprints = [
            231f/284, 315f/277, 225f/284, 297f/271, 273f/296, 293f/292, 310f/292, 244f/297,
            233f/274, 293f/246, 308f/279, 242f/277, 258f/253, 281f/251, 298f/256, 186f/276,
            320f/304, 308f/287, 313f/294, 312f/285, 277f/318, 356f/322, 304f/322, 317f/322,
            250f/336, 384f/336, 311f/336, 309f/336, 298f/288, 325f/288, 315f/288, 316f/288];
        float[] heights = [129, 102, 135, 100, 104, 101, 102, 134, 70, 65, 66, 68, 48, 51, 44, 91];
        var occupied = new List<Rect2>();
        float bottom = points.Values.Max(p => p.Y);
        float top = points.Values.Min(p => p.Y);
        var start = points.Values.MaxBy(p => p.Y);
        var shuffled = edges.OrderBy(_ => random.Next()).ToArray();
        void Place(int id, Texture2D tex, Vector2 foot, float h)
        {
            float w = h * footprints[id];
            var root = new Node2D { Visible = false, Name = $"Scenery_{id}_{scene.Props.Count}" };
            var art = new Sprite2D { Texture = tex, Centered = false, RegionEnabled = true, RegionRect = new Rect2(0, 0, tex.GetWidth(), tex.GetHeight()) };
            art.SelfModulate = id switch
            {

                16 or 18 => new Color(.82f, .87f, .96f),
                >= 16 => new Color(.88f, .91f, .96f),
                _ => new Color(.95f, .95f, .98f)
            };
            // Slot 15 now holds a wooden sign. Fit it within the original narrow footprint.
            if (id == 15) h = Math.Min(h, w * tex.GetHeight() / tex.GetWidth());
            var stand = new Node2D { Scale = Vector2.One * (h / tex.GetHeight()) };
            art.Offset = new Vector2(-tex.GetWidth() / 2f, -tex.GetHeight() * .97f + (id >= 16 ? VillageMonsterArt.BottomInset(tex) : 0));
            if (id == 7)
                VillageYards.Sails(art,art.Offset + tex.GetSize()*new Vector2(.5f,.374f),tex.GetHeight()*.518f,false);
            // Flatten the painted silhouette towards the lower right in afternoon light.
            var shadow = new Sprite2D {
                Texture = tex, Centered = false, Offset = art.Offset,
                SelfModulate = new Color(.19f, .23f, .42f, .40f),
                Transform = new Transform2D(new Vector2(.91f, 0), new Vector2(-.77f, -.32f), Vector2.Zero)
            };
            if (id is 16 or 17 or 18)
            {
                shadow.SelfModulate = new Color(.19f,.23f,.37f,.18f);
                shadow.Transform = new Transform2D(new Vector2(.92f,0),new Vector2(-.26f,-.145f),Vector2.Zero);
            }
            stand.AddChild(shadow);
            root.Draw += () =>
            {
                root.DrawSetTransform(Vector2.Zero, .04f, new(1, .19f));
                root.DrawCircle(Vector2.Zero, Math.Min(w, h * tex.GetWidth() / tex.GetHeight()) * .35f, new Color("26263762"), true, -1, true);
            };
            stand.AddChild(art);
            root.AddChild(stand);
            scene.Props.Add(new(root, art, foot, random.NextSingle() * .16f, id));
        }
        // A pair of foreground groups frames the entrance without crossing outgoing paths.
        foreach (var (id, dx, dy, h) in new (int, float, float, float)[]{
            (0,-385,104,170),(2,-295,132,130),(12,-225,148,56),
            (4,332,132,138),(15,225,158,83),(13,270,166,50),(1,460,99,149)})
        {
            if (textures[id] is not { } texture) continue;
            var foot = start + new Vector2(dx, dy);
            float width = h * footprints[id];
            var bounds = new Rect2(foot.X - width / 2, foot.Y - h * 1.5f, width, h * 1.5f);
            if (edges.Any(e => Crosses(bounds.Grow(22), e.a, e.b))) continue;
            occupied.Add(bounds);
            Place(id, texture, foot, h);
        }
        // Draw without replacement so a stretch of road cannot be all barns.
        int[] placed = [0, 0];
        int[][] order = [[7, 0, 5, 3, 6, 2, 4, 1], [15, 10, 9, 15, 8, 15, 12, 11]];
        for (int pass = 0; pass < 2; pass++)
            foreach (var (a, b) in shuffled)
            {
                int id = order[pass][placed[pass] % 8];
                if (textures[id] is not { } tex) continue;
                float h = heights[id] * (.9f + .26f * random.NextSingle());
                if (id == 15) h = 83;
                float w = h * footprints[id];
                int side = random.Next(2) * 2 - 1;
                for (int attempt = 0; attempt < 10; attempt++, side = -side)
                {
                    var mid = a.Lerp(b, .19f + random.NextSingle() * .62f);
                    var center = mid + (b - a).Normalized().Orthogonal() * side * (w * .5f + 26 + attempt * 12);
                    var box = new Rect2(center - new Vector2(w, h * 1.62f) / 2, w, h * 1.62f);
                    if (box.End.Y > bottom - 35 || (Math.Abs(center.X - start.X) < 90 && box.End.Y > bottom - 221) || box.Position.Y < top - 80 || occupied.Any(r => r.Grow(10).Intersects(box)) ||
                        points.Any(p => box.Grow(____mapPointDictionary[p.Key] is NBossMapPoint ? 145 : p.Value.Y == bottom ? 115 : 49).HasPoint(p.Value)) ||
                        edges.Any(e => Crosses(box.Grow(18), e.a, e.b))) continue;
                    occupied.Add(box);
                    Place(id, tex, new Vector2(center.X, box.End.Y), h);
                    placed[pass]++;
                    break;
                }
            }
        // Group the larger landmarks away from the junctions. Small items share
        // the same clearance checks so a different seed never puts a fence on a road.
        float midX = ____pathsContainer.Size.X * .5f;
        if (Math.Abs(midX - start.X) > 370) midX = start.X;
        bool TryStand(int id, float h, Vector2 foot, float margin)
        {
            if (textures[id] is not { } tex) return false;
            float w = h * footprints[id];
            var box = new Rect2(foot.X - w / 2, foot.Y - h * 1.4f, w, h * 1.45f);
            if (occupied.Any(r => r.Grow(margin).Intersects(box)) ||
                points.Any(p => box.Grow(____mapPointDictionary[p.Key] is NBossMapPoint || p.Value.Y == bottom ? 116 : 43).HasPoint(p.Value)) ||
                edges.Any(e => Crosses(box.Grow(21), e.a, e.b))) return false;
            occupied.Add(box);
            Place(id, tex, foot, h);
            return true;
        }
        int[] landmarks = [24, 25, 27, 26, 7, 23, 22, 21, 20, 20, 22, 25];
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 16; i++)
            {
                float y = top - 385 + i * 227;
                int id = i < 2 ? 16 + random.Next(3) : landmarks[random.Next(landmarks.Length)];
                var foot = new Vector2(midX + side * random.Next(630, 910), y);
                TryStand(id, id < 19 ? 245 : random.Next(142, 210), foot, 3);
                for (int j = 0; j < 9; j++)
                {
                    var nearby = foot + new Vector2(random.Next(-180, 180), random.Next(-130, 131));
                    TryStand(random.Next(20, 24), random.Next(85, 173), nearby, -20);
                }
            }
        }
        // Interlock the ridges instead of applying the clearance required by houses.
        // The pass above the boss is higher than the foothills on either flank.
        var ridge = new System.Random(unchecked((int)seed ^ 0x72519));
        for (int row = 0; row < 2; row++)
        for (int i = 0; i < 14; i++)
        {
            float dx = -1390 + i * 212 + row * 69 + ridge.Next(-22,23);
            float flank = Mathf.SmoothStep(155,760,Math.Abs(dx));
            float y = top - 205 + 162 * flank - (1-row)*143 + ridge.Next(-25,26);
            var foot = new Vector2(midX + dx,y);
            int id = (i+row*2)%5 is 0 or 2 ? 16 : 18;
            float h = ridge.Next(326,422) + 38 * Mathf.Sin(i*1.93f+row);
            if (textures[id] is not { } rock) continue;
            Place(id,rock,foot,h);
            var peak = scene.Props[^1].Art;
            peak.GetParent<Node2D>().Scale *= new Vector2(1.32f+ridge.NextSingle()*.29f,1);
            peak.FlipH = (i + row) % 3 == 0;
            if (row==0) peak.SelfModulate = new Color(.71f,.80f,.92f);
            if (row==0) continue;
            if (i%3!=1 && textures[17] is { } hill)
                Place(17,hill,foot+new Vector2(82,49),ridge.Next(136,199));
            TryStand(22,ridge.Next(88,130),foot+new Vector2(-37,77),-28);
        }
        foreach (var p in scene.Props.ToArray())
        {
            if (p.Kind is 16 or 17 or 18) continue;
            var foot = p.Foot + new Vector2(random.Next(-58, 59), random.Next(15, 45));
            TryStand(random.Next(28, 32), random.Next(24, 47), foot, -9);
        }
        int[] scatter = [15, 19, 20, 28, 29, 30, 31, 12, 20, 14, 10, 22];
        for (int i = 0; i < 620; i++)
        {
            int id = scatter[random.Next(scatter.Length)];
            var foot = new Vector2(midX + random.Next(-1090, 1091), random.Next((int)top - 300, (int)bottom + 410));
            if (id == 15 && (Math.Abs(foot.X - midX) > 680 || scene.Props.Any(p => p.Kind == 15 && p.Foot.DistanceTo(foot) < 215))) continue;
            float h = id switch { 15 => 83, 20 or 22 => random.Next(75, 147), _ => random.Next(22, 52) };
            TryStand(id, h, foot, 2);
        }
        foreach (var p in scene.Props.OrderBy(p => p.Foot.Y)) layer.AddChild(p.Root);
        scene.Leaves = new VillageLeaves(layer, 48);
        layer.AddChild(scene.Border);
        var mapPoints = __instance.GetNode<Control>("TheMap/Points");
        var map = mapPoints.GetParent();
        // Draw after all route icons, within the scrolling map below the HUD.
        map.AddChild(scene.Sky);
        map.MoveChild(scene.Sky, mapPoints.GetIndex() + 1);
        scene.Sky.ZIndex = mapPoints.ZIndex;
        scene.Birds = new VillageMapBirds(scene.Sky, top, bottom, unchecked((int)seed));
        Scenes.Add(__instance, scene);
        __instance.Opened += scene.Reset;
    }
    private static void DrawRoad(Node2D layer, Vector2 a, Vector2 b, System.Random brush)
    {
        var d = (b - a).Normalized();
        var normal = d.Orthogonal();
        const float inset = 6f; // Carry both wheel tracks under the node icon.
        float length = a.DistanceTo(b) - 2 * inset;
        if (length <= 0) return;
        int count = Math.Max(3, (int)((a.DistanceTo(b) - 54f) / 6)); // Preserve the seeded brush sequence.
        var center = new Vector2[count + 1];
        var left = new Vector2[count + 1];
        var right = new Vector2[count + 1];
        float bend = brush.NextSingle() * 7 - 3.5f;
        for (int i = 0; i <= count; i++)
        {
            float t = (float)i / count;
            center[i] = a + d * (inset + t * length) + normal * (bend * Mathf.Sin(t * Mathf.Pi) + brush.NextSingle() - .5f);
            left[i] = center[i] - normal * (6 + brush.NextSingle() * 1.5f);
            right[i] = center[i] + normal * (6 + brush.NextSingle() * 1.5f);
        }
        layer.DrawPolyline(center, new Color("70463556"), 34, true);
        layer.DrawPolyline(center, new Color("b37d52cc"), 29, true);
        layer.DrawPolyline(center, new Color("dfad7df2"), 24, true);
        layer.DrawPolyline(left, new Color("86584159"), 4, true);
        layer.DrawPolyline(right, new Color("ffe59b85"), 4, true);
        // Broken strokes follow the wheel tracks, feathering into the meadow.
        Color[] paint = [new("ffe1a67d"), new("b46f465e"), new("ffce8575"), new("93594d46")];
        for (int i = 0; i < count; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                float across = brush.NextSingle() * 30 - 15;
                int end = Math.Min(count, i + brush.Next(1, 6));
                layer.DrawLine(center[i] + normal * across,
                    center[end] + normal * (across + brush.NextSingle() * 4 - 2),
                    paint[brush.Next(paint.Length)], 1.2f + brush.NextSingle() * 3, true);
            }
        }
    }

    private static bool Crosses(Rect2 box, Vector2 a, Vector2 b)
    {
        if (!box.Intersects(new Rect2(a, b - a).Abs(), includeBorders: true)) return false;
        var normal = (b - a).Orthogonal();
        return Math.Abs(normal.Dot(box.GetCenter() - a)) <= normal.Abs().Dot(box.Size) * .5f;
    }


}










