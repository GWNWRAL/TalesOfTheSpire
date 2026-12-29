using Godot;

namespace VillageAct;

// A shared triangle topology with per-character bone weights in normalized sprite space.
// Joint coordinates are independent of resolution and the combat hitbox.
internal sealed partial class VillageRig
{
    private const int Cells = 28;
    private const int Side = Cells + 1;
    private static readonly int[] Indices = Triangles();
    private static readonly Vector2[] UV = Enumerable.Range(0, Side * Side)
        .Select(i => new Vector2(i % Side, i / Side) / Cells).ToArray();
    private static readonly ShaderMaterial Proxy = new()
    {
        Shader = new Shader { Code = "shader_type canvas_item; void vertex(){ VERTEX=vec2(0.); }" }
    };

    private readonly record struct Layout(Vector2 Neck, Vector2 Shoulder, Vector2 Tail, float Rate);
    private static Layout? Anatomy(string kind) => kind switch
    {
        "goblin" => new(new(.45f,.38f),new(.48f,.46f),new(.74f,.4f),3.65f),
        "spearman" => new(new(.50f,.36f),new(.51f,.45f),new(.63f,.41f),3.3f),
        "witch" => new(new(.49f,.29f),new(.45f,.36f),new(.68f,.27f),2.4f),
        "poacher" => new(new(.45f,.25f),new(.42f,.29f),new(.61f,.29f),2.35f),
        "thief" => new(new(.36f,.30f),new(.44f,.33f),new(.52f,.24f),2.7f),
        "scarecrow" => new(new(.49f,.26f),new(.37f,.32f),new(.61f,.30f),1.95f),
        "bandit" => new(new(.39f,.30f),new(.42f,.34f),new(.58f,.26f),2.8f),
        "bandit_king" => new(new(.45f,.23f),new(.42f,.31f),new(.59f,.25f),1.96f),
        "blacksmith" => new(new(.56f,.24f),new(.47f,.45f),new(.75f,.32f),1.88f),
        "mercenary" => new(new(.55f,.29f),new(.47f,.4f),new(.67f,.32f),2.1f),
        "knight" => new(new(.62f,.21f),new(.54f,.39f),new(.69f,.22f),2.18f),
        "giant" => new(new(.37f,.29f),new(.64f,.38f),new(.78f,.29f),1.83f),
        "snake" => new(new(.48f,.19f),new(.31f,.15f),new(.58f,.71f),3.15f),
        "bag" or "haystack" or "large_haystack" => new(new(.5f,.36f),new(.38f,.48f),new(.65f,.44f),1.45f),
        "snail" => new(new(.28f,.63f),new(.17f,.57f),new(.4f,.68f),1.58f),
        "bull" or "horse" => new(new(.31f,.31f),new(.23f,.23f),new(.81f,.32f),2.24f),
        "boar" => new(new(.36f,.46f),new(.21f,.66f),new(.84f,.33f),3.3f),
        "lion" => new(new(.31f,.42f),new(.16f,.42f),new(.78f,.4f),2.46f),
        "crow" => new(new(.36f,.48f),new(.51f,.44f),new(.57f,.67f),13.09f),
        _ => null
    };

    private static int[] Triangles()
    {
        int[] indices = new int[Cells * Cells * 6];
        int j = 0;
        for (int y=0; y<Cells; y++)
        for (int x=0; x<Cells; x++)
        {
            int v = y * Side + x;
            indices[j++] = v; indices[j++] = v+1; indices[j++] = v+Side;
            indices[j++] = v+1; indices[j++] = v+Side+1; indices[j++] = v+Side;
        }
        return indices;
    }

    private readonly Sprite2D _body;
    private readonly Node2D _skin;
    private readonly Layout _bones;
    private readonly string _kind;
    private readonly Vector4[] _weights;
    private readonly Vector2[] _points = new Vector2[UV.Length];
    private readonly Color[] _color = new Color[1];
    private float _clock, _impulse, _swing;
    private Tween? _action;
    private bool _stopped;
    private readonly VillageKingLayers? _king;

    internal static VillageRig? Attach(Sprite2D body, string kind) =>
        Anatomy(kind) is { } bones ? new VillageRig(body, kind, bones) : null;

    private VillageRig(Sprite2D body, string kind, Layout bones)
    {
        _body = body;
        _kind = kind;
        _bones = bones;
        _weights = UV.Select(Weights).ToArray();
        BindBones();
        _skin = new Node2D { Name = "VillageSkin", Material = body.Material };
        body.Material = Proxy;
        body.AddChild(_skin);
        if (kind=="bandit_king") _king=new VillageKingLayers(_skin,body);
        else if(kind!="lion") BuildLayers();
        if(kind=="lion") BindLion();
        if(kind=="witch") BindStaff();
        if(kind=="giant") AttachClub();
        if(kind=="scarecrow") AttachStrawHat();
        _skin.Draw += Draw;
        float phase = (body.GetInstanceId() % 101) * .062f;
        _clock = phase;
        if (kind=="poacher") AttachFire(phase);
        _skin.CreateTween().SetLoops().TweenMethod(Callable.From<float>(time =>
        {
            if (!_skin.IsVisibleInTree()) return;
            _clock += (float)_skin.GetProcessDeltaTime()*bones.Rate*(.955f+.014f*phase);
            _skin.QueueRedraw();
        }), 0f, Mathf.Tau * 10, Mathf.Tau * 10 / bones.Rate);
    }

    // X: rib cage, Y: head, Z: forelimb or weapon, W: trailing cloth, mane or tail.
    private Vector4 Weights(Vector2 p)
    {
        static float Ramp(float a,float b,float x) => Mathf.SmoothStep(a,b,x);
        float x = p.X, y = p.Y;
        float feet = 1 - Ramp(.62f,.91f,y);
        float chest = (1 - Ramp(.28f,.79f,y)) * feet;
        float head = 1 - Ramp(.12f,.28f,(p-_bones.Neck).Length());
        head = Mathf.Max(head, (1-Ramp(_bones.Neck.Y-.05f,_bones.Neck.Y+.07f,y)) *
            (1-Ramp(.14f,.255f,Mathf.Abs(x-_bones.Neck.X))));
        float hand = (1-Ramp(_bones.Shoulder.X-.17f,_bones.Shoulder.X+.03f,x)) * feet;
        float tail = Ramp(_bones.Tail.X-.035f,_bones.Tail.X+.16f,x)*feet;
        switch (_kind)
        {
            case "bag": case "haystack": case "large_haystack":
                return new Vector4(chest*.16f,0,0,0);
            case "witch":
                hand = 0; // The staff is planted on the ground.
                chest *= Ramp(.27f,.43f,x);
                tail *= 1-Ramp(.36f,.54f,y);
                break;
            case "goblin":
                tail = 0;
                hand *= 1-Ramp(.61f,.73f,y);
                break;
            case "bull": case "horse": case "boar": case "lion":
                head = (1-Ramp(.20f,.43f,x))*feet;
                hand = head * Ramp(_bones.Shoulder.Y,.75f,y);
                tail = 0; // Separate tail joints keep the rear legs planted.
                if (_kind=="horse") chest *= head;
                break;
            case "snake":
                chest = 1-Ramp(.18f,.73f,y);
                head = 1-Ramp(.19f,.35f,y);
                hand = head*Ramp(.12f,.25f,y)*(1-Ramp(.22f,.42f,x));
                tail = 0;
                break;
            case "snail":
                head = (1-Ramp(.13f,.34f,x))*feet;
                chest = head*.6f; hand = head*(1-Ramp(.39f,.59f,y)); tail = 0;
                break;
            case "giant":
                // The crook and the separate targetable eye have fixed anchors.
                chest *= Ramp(.15f,.34f,x)*Ramp(.23f,.44f,y);
                head = 0; hand = Ramp(.49f,.68f,x)*feet; tail *= .4f;
                break;
            case "crow":
                hand = Ramp(.33f,.55f,x)*(1-Ramp(.43f,.69f,y));
                tail *= Ramp(.52f,.69f,y); break;
            case "spearman":
                tail *= 1-Ramp(.39f,.53f,y);
                hand *= 1-Ramp(.55f,.7f,y); break;
            case "knight":
                chest *= 1-Ramp(.34f,.53f,y);
                hand *= 1-Ramp(.44f,.54f,y);
                tail *= 1-Ramp(.54f,.69f,y); break;
            case "blacksmith":
                hand = (1-Ramp(.57f,.72f,y))*Ramp(.25f,.47f,y);
                tail = 0; break;
        }
        return new(chest,head,hand,tail);
    }

    internal void Cue(string trigger)
    {
        if (trigger=="Revive") _stopped=false;
        if (_stopped) return;
        _action?.Kill();
        _motion=null;
        if(_shadow!=null) _shadow.Position=new Vector2(0,_shadow.Position.Y);
        _traces?.QueueRedraw();
        _progress=0;
        if(trigger=="Dead") { _gesture?.Kill(); _emphasis=0; }
        if(trigger=="VillageSnakeBite") { SnakeStrike(); return; }
        _reach=_clamp=_fall=_run=0;
        if (trigger=="Dead") { _stopped=true; _impulse=_swing=0; return; }
        if (_kind=="lion" && trigger is "VillageBite" or "VillageClaws" or "VillageRoar")
        {
            AnimateLion(trigger);
            return;
        }
        var (pull, strike, windup, contact) = trigger switch
        {
            "VillageReload" => (-.55f,.46f,.17,.16),
            "VillageSpearThrow" => (-.95f,1f,.12,.075),
            "VillageShot" => (-.32f,.24f,.12,.06),
            "VillageDrink" or "Cast" or "PowerUp" => (-.52f,-.4f,.14,.12),
            "Idle" or "Revive" => (0f,0f,.04,.04),
            _ => (-.68f,1f,.061,.09)
        };
        _action = _skin.CreateTween().SetSpeedScale(VillageImpact.Speed).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        var drive = Callable.From<float>(v => _impulse = v);
        _action.TweenMethod(drive,_impulse,pull,windup);
        _action.TweenMethod(drive,pull,strike,contact);
        _action.TweenMethod(drive,strike,-strike*.12f,.215);
        _action.TweenMethod(drive,-strike*.12f,0f,.155);
    }

    private Node2D? _edge;
    internal void Highlight(bool on)
    {
        if (_edge == null && on)
        {
            var edge = new Node2D
            {
                Name = "VillageAimEdge", ShowBehindParent = true,
                Material = new ShaderMaterial
                {
                    Shader = new Shader { Code = "shader_type canvas_item; void fragment(){ COLOR=vec4(1.,0.72,0.1,texture(TEXTURE,UV).a); }" }
                }
            };
            _skin.AddChild(edge);
            edge.Draw += () =>
            {
                if (_body.Texture is not { } tex) return;
                for (int i=0; i<8; i++)
                {
                    edge.DrawSetTransform(Vector2.FromAngle(i*Mathf.Tau/8)*(4/_body.Scale.X));
                    if(_kind=="lion") DrawLionMesh(edge,tex);
                    else RenderingServer.CanvasItemAddTriangleArray(edge.GetCanvasItem(),Indices,_points,_color,UV,texture:tex.GetRid());
                }
            };
            _edge = edge;
        }
        if (_edge != null) _edge.Visible = on;
    }

    private Vector2 SampleSkin(Vector2 uv)
    {
        float u=uv.X*Cells,v=uv.Y*Cells;
        int col=(int)u,row=(int)v,i=col+row*Side;
        u-=col;v-=row;
        return u+v<=1
            ? _points[i]*(1-u-v)+_points[i+1]*u+_points[i+Side]*v
            : _points[i+1]*(1-v)+_points[i+Side]*(1-u)+_points[i+Side+1]*(u+v-1);
    }

    private void Draw()
    {
        if (_body.Texture is not { } tex) return;
        var rect = _body.GetRect();
        float t = _clock + .19f*Mathf.Sin(.53f*_clock);
        float dt=Mathf.Min(.06f,(float)_skin.GetProcessDeltaTime());
        AdvanceBones(dt);
        // Secondary motion follows the weapon, then settles after the arm.
        _swing = Mathf.Lerp(_swing,_impulse,1f-Mathf.Exp(-12f*(float)_skin.GetProcessDeltaTime()));
        float pace = _stopped || tex.ResourcePath.EndsWith("snail_hit.png") ? 0 : 1;
        if (_kind=="crow" && tex.ResourcePath.EndsWith("crow_ground.png")) pace *= .08f;
        float breath = (.82f*Mathf.Sin(t)+.18f*Mathf.Sin(2*t-.54f))*pace;
        float glance = Mathf.Pow(Mathf.Max(0,Mathf.Sin(.39f*t+.3f)),10)*pace;
        float nod = .054f*Mathf.Sin(t-.56f)*pace - _impulse*.078f;
        float arm = .067f*Mathf.Sin(t-.94f)*pace - _impulse*.157f;
        float cloth = (.104f*Mathf.Sin(t-1.38f)+.031f*Mathf.Sin(2*t-.2f))*pace + _swing*.165f;
        if (_kind is "goblin" or "spearman" or "bandit" or "thief" or "witch" or "mercenary" or "poacher")
            nod += .084f*glance;
        if (_kind=="crow") arm = .32f*breath - _impulse*.12f;
        if (_kind=="snake") nod *= 1.65f;
        if (_kind=="snail") arm -= .34f*_impulse;
        if (_kind=="horse") cloth *= 1.6f;
        if (_kind=="giant") arm *= -.62f;
        if (_kind=="poacher" && tex.ResourcePath.EndsWith("_attack.png")) arm = 0;
        Vector2 lift = new(-.007f*breath - .031f*_impulse,-.016f*breath + .014f*_impulse);
        if (_kind=="snake") lift.X += .037f*Mathf.Sin(t-.54f)*pace;
        if (_kind=="scarecrow") lift.X += .024f*breath;
        if (_kind=="giant") lift *= .6f;
        if(_kind=="bag") PoseBag(rect,breath,dt);
        else if(_kind=="lion") SkinLion(rect,t,breath);
        else SkinBones(rect,t,pace,breath,nod,arm,cloth,lift);
        if(_kind!="lion") PoseLayers(tex,rect.Size,t,pace,dt,glance);
        PoseAction(rect.Size);
        if(_kind!="lion") PoseMove(tex,rect,t);
        if(_kind=="witch"){ PhaseAir(rect,dt); PoseStaff(rect,dt); }
        if(_thorns!=null) UpdateThorns();
        if(_strawHat!=null) PoseStrawHat(tex);
        if (_flame!=null) Burn(tex,_clock);
        if (_edge is { Visible:true }) _edge.QueueRedraw();
        _color[0]=_body.SelfModulate;
        if (_king != null)
        {
            _skin.Modulate*=_body.SelfModulate;
            _king.Pose(t,breath,_impulse,_swing,_bladeAngle,_emphasis,_torsoHit,_headHit,_handHit);
            return;
        }
        if(_kind=="lion") RenderLion(tex);
        foreach (var layer in _layers) layer.Render(tex,_points,_color);
    }
}
