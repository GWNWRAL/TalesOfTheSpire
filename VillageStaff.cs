using Godot;

namespace VillageAct;

internal sealed partial class VillageRig
{
    private Polygon2D? _wand,_sleeve;
    private Vector2[] _armRest=[],_armPose=[];
    private float _aim,_kick,_targetAngle;
    private Node2D? _seal;
    private VillageAir? _sigilAir;
    private string _spell="";
    private float _sealAge;
    private static Vector2 Gem=>new Vector2(143,233)-Grip;
    private Tween? _raiseStaff;
    private static readonly Vector2 Grip=new(164,347);
    private void BindStaff()
    {
        var paint=(ShaderMaterial)_skin.Material;
        var coat=(ShaderMaterial)paint.Duplicate();
        coat.SetShaderParameter("separate_staff",true);
        _skin.Material=coat;
        Polygon2D Piece(string name,Vector2 pivot,params Vector2[] outline)
        {
            var part=new Polygon2D{Name=name,Texture=_body.Texture,Material=paint,
                UV=outline,Polygon=outline.Select(p=>p-pivot).ToArray(),ShowBehindParent=true};
            _skin.AddChild(part);
            _skin.MoveChild(part,0);
            return part;
        }
        _wand=Piece("Wand",Grip,new(75,159),new(176,159),new(180,193),new(211,255),new(178,299),
            new(197,369),new(178,384),new(191,472),new(205,634),new(218,785),new(232,971),
            new(205,971),new(192,785),new(180,634),new(163,472),new(155,380),new(137,355),new(137,294),new(79,275));
        _sleeve=Piece("CastingArm",new(263,393),new(166,322),new(215,356),new(269,371),
            new(296,389),new(263,449),new(177,417),new(185,406),new(164,367));
        _armRest=_sleeve.Polygon;
        _armPose=new Vector2[_armRest.Length];
        _seal=new Node2D{Name="StaffSeal",Visible=false};
        _body.AddChild(_seal);
        _sigilAir=new VillageAir(_seal,"SigilAir",5,new(270,270),true);
        _seal.Draw+=()=>VillageSpellArt.StaffPortal(_seal,_spell,_sealAge,_aim);
        _veil=new VillageAir(_body,"PhaseAir",0,_body.GetRect().Size*new Vector2(1.3f,1.12f));
    }

    internal void AimStaff(string spell,Vector2? point)
    {
        if(_wand==null||_stopped)return;
        var aim=point.HasValue?_body.ToLocal(point.Value)-(_body.GetRect().Position+new Vector2(115,306)):Vector2.Left;
        _targetAngle=-.65f-Mathf.Clamp(Mathf.Atan2(aim.Y,Mathf.Abs(aim.X))*.25f,-.045f,.045f);
        _spell=spell;
        _sealAge=0;
        _raiseStaff?.Kill();
        _raiseStaff=_body.CreateTween().SetSpeedScale(VillageImpact.Speed);
        var drive=Callable.From<float>(u=>_aim=u);
        _raiseStaff.TweenMethod(drive,_aim,1.09f,.30).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        _raiseStaff.TweenMethod(drive,1.09f,1f,.095);
    }
    internal Vector2? StaffRelease()
    {
        if(_wand==null || !GodotObject.IsInstanceValid(_wand))return null;
        _kick=1;
        return _wand.ToGlobal(Gem);
    }
    internal void LowerStaff()
    {
        if(_wand==null || !GodotObject.IsInstanceValid(_body)||!_body.IsInsideTree())return;
        _raiseStaff?.Kill();
        _raiseStaff=_body.CreateTween().SetSpeedScale(VillageImpact.Speed);
        _raiseStaff.TweenMethod(Callable.From<float>(u=>_aim=u),_aim,0f,.34)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }
    private void PoseStaff(Rect2 rect,float dt)
    {
        if(_wand==null || _sleeve==null)return;
        _kick=Mathf.Max(0,_kick-4.6f*dt*VillageImpact.Speed);
        float recoil=Mathf.Sin(_kick*Mathf.Pi);
        var pivot=SampleSkin(new Vector2(263,393)/rect.Size);
        float raise=S(0,.6f,_aim),extend=S(.29f,1.09f,_aim);
        var shoulder=pivot+new Vector2(-36*extend+6*recoil,-18*raise);
        var upper=new Bone(new Transform2D(0,shoulder-new Vector2(263,393)))
            .Child(new(263,393),.23f*raise-.59f*extend);
        var hand=upper.Child(new(212,377),.25f*raise-.73f*extend+.1f*recoil);
        _wand.Position=hand.Map*Grip+new Vector2(-14*extend,0);
        _sleeve.Position=shoulder;
        var reach=_wand.Position-_sleeve.Position;
        var rest=Grip-new Vector2(263,393);
        _sleeve.Rotation=reach.Angle()-rest.Angle();
        var along=rest.Normalized();
        var stretch=reach.Length()/rest.Length()-1;
        for(int i=0;i<_armRest.Length;i++)
        {
            var v=_armRest[i];
            _armPose[i]=v+along*(v.Dot(along)*stretch);
        }
        _sleeve.Polygon=_armPose;
        _wand.Rotation=_targetAngle*(.27f*raise+.73f*extend)+.055f*recoil+.012f*Mathf.Sin(_clock);
        _sealAge+=dt*VillageImpact.Speed;
        _seal!.Visible=!_stopped && _aim>.52f;
        if(_seal.Visible)
        {
            _seal.Position=_wand.Transform*Gem;
            _seal.Scale=Vector2.One*(.64f/_body.Scale.X);
            _sigilAir!.Set(Vector2.Zero,_sealAge,.7f*S(.52f,1,_aim));
            _seal.QueueRedraw();
        }
        _wand.Modulate=_sleeve.Modulate=_body.SelfModulate;
    }
}

internal static partial class VillageSpellArt
{
    internal static void StaffPortal(Node2D n,string spell,float age,float aim)
    {
        float a=Mathf.SmoothStep(.52f,.97f,aim);
        n.Modulate=new Color(1,1,1,a);
        n.Rotation=.16f*Mathf.Sin(age*4);
        Portal(n,spell=="ICE"?Ice:spell=="STORM"?Storm:Fire,.14f+.44f*a);
    }

    private static void FireExplosion(Vector2 center)
    {
        VillageAir? shock=null;
        Animate("FireImpact",center,.54f,(n,t)=>{
            float u=Mathf.Sqrt(t),a=1-t;
            for(int i=0;i<12;i++)
            {
                var p=Ray(i*2.4f,(68+13*(i%5))*u)+Vector2.Up*(t*t*87);
                float r=(23+6*(i%4))*a;
                n.DrawCircle(p,r,Tint(new Color("7d271b"),.58f*a));
                n.DrawCircle(p+Vector2.Down*r*.14f,r*.82f,Tint(Fire,.93f*a));
                n.DrawCircle(p,r*.5f,Tint(new Color("ffe187"),a*a));
                var ember=p*1.6f+Vector2.Down*(110*t*t);
                n.DrawLine(ember,ember-p*.13f,Tint(new Color("ffc767"),a),3*a,true);
            }
            Halo(n,Vector2.Zero,177*a,new Color("ffbc46"),a);
            n.DrawCircle(Vector2.Zero,75*a*a,Tint(new Color("fff5ce"),a*a*a));
        },(n,t)=>{
            shock??=new VillageAir(n,"BlastAir",5,new(436,436),true);
            shock.Set(Vector2.Zero,t,1.5f*(1-t));
        });
    }
}
