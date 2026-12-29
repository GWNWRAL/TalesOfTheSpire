using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace VillageAct;

// Both wrists stay locked to the handle. The elbows solve against the two
// moving grips, so the weapon can go over the helmet without bending.
internal sealed class VillageHammer
{
    internal static void ForgeCards() => SfxCmd.Play("event:/sfx/characters/regent/regent_forge",.72f);

    private readonly Node2D _root, _torso, _hammer;
    private readonly Polygon2D _farUpper, _nearUpper, _farLower, _nearLower;
    private static readonly Vector2 Waist=new(236,218);
    private static readonly Vector2 Grip=new(216,246);
    private static readonly Vector2 Left=new(145,238),Right=new(287,243);
    private readonly Vector2 _base;
    private readonly Node2D _skin;
    private readonly Line2D _arc;
    private readonly Vector2[] _trail=new Vector2[9];
    private readonly TaskCompletionSource _contact=new();
    private bool _hit;

    internal static Task Slam(NCreature? actor)
    {
        var mode=SaveManager.Instance.PrefsSave.FastMode;
        if (mode==FastModeType.Instant || actor?.Visuals.GetNodeOrNull<Sprite2D>("%Visuals") is not { } sprite ||
            sprite.GetNodeOrNull<Node2D>("VillageSkin") is not { } skin || !sprite.IsInsideTree())
            return Task.CompletedTask;
        var swing=new VillageHammer(sprite,skin);
        return swing.Animate(mode==FastModeType.Fast?1.55f:1f);
    }

    private VillageHammer(Sprite2D sprite,Node2D skin)
    {
        _skin=skin;
        _base=sprite.GetRect().Position;
        _root=new Node2D { Name="HammerStrike",Position=_base };
        sprite.AddChild(_root);
        Polygon2D Cut(Node2D parent,string name,Vector2 pivot,params Vector2[] uv)
        {
            var part=new Polygon2D { Name=name,Texture=sprite.Texture,UV=uv,Position=parent==_root ? pivot : Vector2.Zero,
                Material=skin.Material,Polygon=uv.Select(p=>p-pivot).ToArray() };
            parent.AddChild(part);
            return part;
        }
        _torso=new Node2D{Name="Lean"};
        _hammer=new Node2D{Name="Sledge"};
        _farUpper=Cut(_root,"FarSleeve",new(184,112),new(124,172),new(153,112),new(186,87),
            new(208,128),new(185,198),new(132,191));
        _farLower=Cut(_root,"FarBracer",new(159,178),new(135,165),new(186,182),new(162,237),
            new(127,237),new(125,215));
        Cut(_root,"Boots",Vector2.Zero,new(125,260),new(325,265),new(383,299),new(383,445),new(79,445),new(85,304));
        _root.AddChild(_torso);
        Cut(_torso,"HelmetAndChest",Waist,new(167,10),new(245,11),new(317,69),new(307,149),
            new(260,227),new(171,225),new(199,191),new(182,107));
        // Continue the uninterrupted leather from below the old handle up to the belt.
        var apron=Cut(_torso,"Apron",Waist,new(157,268),new(343,270),new(365,314),new(303,333),new(152,327));
        apron.Polygon=[new(-58,-10),new(46,-9),new(102,67),new(68,85),new(-97,80)];
        _nearUpper=Cut(_root,"NearSleeve",new(305,110),new(273,120),new(285,67),new(320,62),
            new(363,121),new(373,172),new(351,197),new(291,183));
        _nearLower=Cut(_root,"NearBracer",new(326,177),new(299,167),new(356,181),new(344,214),
            new(310,246),new(269,228));
        _root.AddChild(_hammer);
        Cut(_hammer,"HeadHandleAndGloves",Grip,new(42,173),new(110,182),new(119,225),
            new(129,226),new(141,212),new(161,217),new(168,234),new(261,240),new(274,222),
            new(306,227),new(316,246),new(341,247),new(343,267),new(309,263),new(296,271),
            new(264,266),new(259,257),new(166,251),new(154,264),new(127,258),new(119,250),
            new(111,252),new(106,301),new(41,293));
        _arc=new Line2D { Name="SwingTrace", Width=12,Antialiased=true,
            Gradient=new Gradient { Colors=[new Color(1,.55f,.21f,0),new Color(1,.78f,.49f,.42f)] } };
        _root.AddChild(_arc);
        _root.MoveChild(_arc,0);
        skin.Hide();
        _root.TreeExiting+=()=>{if(GodotObject.IsInstanceValid(skin)) skin.Show();_contact.TrySetResult();};
    }

    private static void Arm(Polygon2D upper,Polygon2D lower,Vector2 shoulder,Vector2 wrist,
        Vector2 upperAxis,Vector2 lowerAxis,float side)
    {
        Vector2 span=wrist-shoulder;
        float distance=Mathf.Max(1,span.Length());
        float bend=Mathf.Sqrt(Mathf.Max(0,74*74-distance*distance*.25f));
        Vector2 elbow=(shoulder+wrist)*.5f+span.Orthogonal()*side*(bend/distance);
        static void Segment(Polygon2D part,Vector2 start,Vector2 end,Vector2 axis)
        {
            part.Position=start;
            part.Rotation=axis.AngleTo(end-start);
            float length=(end-start).Length()/axis.Length();
            part.Scale=new Vector2(1,Mathf.Max(.82f,length));
        }
        Segment(upper,shoulder,elbow,upperAxis);
        Segment(lower,elbow,wrist,lowerAxis);
    }

    private void Pose(Vector2 grip,float angle,float tilt,float stride)
    {
        _root.Position=_base+new Vector2(-stride*.57f,0);
        grip.X-=stride*.43f;
        _torso.Rotation=tilt;
        _torso.Position=Waist+new Vector2(tilt*76,Mathf.Abs(tilt)*14);
        _hammer.Position=grip;
        _hammer.Rotation=angle;
        Vector2 Shoulder(Vector2 point)=>_torso.Position+(point-Waist).Rotated(tilt);
        Arm(_farUpper,_farLower,Shoulder(new(184,112)),grip+(Left-Grip).Rotated(angle),
            new(-25,66),new(-14,60),-1);
        Arm(_nearUpper,_nearLower,Shoulder(new(305,110)),grip+(Right-Grip).Rotated(angle),
            new(21,67),new(-39,66),1);
    }

    private Task Animate(float speed)
    {
        var tween=_root.CreateTween().SetSpeedScale(speed);
        var high=new Vector2(223,15);
        var low=new Vector2(107,293);
        Pose(Grip,0,0,0);
        tween.TweenMethod(Callable.From<float>(u=>Pose(Grip.Lerp(new(192,267),u),-.1f*u,-.12f*u,0)),0f,1f,.12);
        tween.TweenMethod(Callable.From<float>(u=>Pose(new Vector2(192,267).Lerp(high,u)-Vector2.Right*(82*Mathf.Sin(u*Mathf.Pi)),
            -.1f+2.54f*u,-.12f+.26f*u,0)),0f,1f,.41).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.TweenInterval(.13);
        Vector2 GripAt(float u)=>high.Lerp(low,u)-Vector2.Right*(50*Mathf.Sin(u*Mathf.Pi));
        tween.TweenMethod(Callable.From<float>(u=>
        {
            Pose(GripAt(u),2.44f-3.02f*u,.14f-.53f*u,87*u);
            for(int i=0;i<_trail.Length;i++)
            {
                float v=Mathf.Max(0,u-(8-i)*.031f);
                _trail[i]=GripAt(v)+new Vector2(-137,-8).Rotated(2.44f-3.02f*v)+Vector2.Right*(87*(.57f*u-v));
            }
            _arc.Points=_trail;
            _arc.Modulate=new Color(1,1,1,u);
        }),0f,1f,.205).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(Impact));
        tween.TweenInterval(.052);
        tween.TweenMethod(Callable.From<float>(u=>Pose(low+Vector2.Up*(24*u),-.58f+.1f*u,-.39f+.08f*u,87-5*u)),0f,1f,.105);
        tween.TweenMethod(Callable.From<float>(u=>Pose(new Vector2(107,269).Lerp(Grip,u),-.48f*(1-u),
            -.31f*(1-u),82*(1-u))),0f,1f,.32).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.TweenCallback(Callable.From(()=>{_skin.Show();_root.Hide();_root.QueueFree();}));
        return _contact.Task;
    }

    private void Impact()
    {
        if (_hit) return;
        _hit=true;
        _arc.Hide();
        SfxCmd.Play("event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_heavy_attack",.8f);
        var sparks=new Node2D{Name="ForgeImpact",Position=_root.Position+new Vector2(-32,408),ZIndex=2};
        _root.GetParent().AddChild(sparks);
        float t=0;
        sparks.Draw+=()=>
        {
            for(int i=0;i<29;i++)
            {
                float side=i%2==0?1:-1;
                var v=new Vector2(side*(100+i*67%490),-130-i*97%380);
                var p=v*(t+.025f)+Vector2.Down*(1000*t*t);
                if(p.Y>1)continue;
                sparks.DrawLine(p,p-(v+Vector2.Down*(2000*t))*.024f,
                    new Color(i%3==0?"ff8b32":"ffda80",1-t*2),2+i%3,true);
            }
            sparks.DrawSetTransform(Vector2.Zero,0,new Vector2(1,.15f));
            sparks.DrawArc(Vector2.Zero,8+t*410,0,Mathf.Tau,42,new Color(1,.75f,.46f,Mathf.Max(0,.83f-t*3)),5,true);
        };
        var fx=sparks.CreateTween();
        fx.TweenMethod(Callable.From<float>(v=>{t=v;sparks.QueueRedraw();}),0f,.49f,.49);
        fx.TweenCallback(Callable.From(sparks.QueueFree));
        _contact.TrySetResult();
    }
}
