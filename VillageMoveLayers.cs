using Godot;

namespace VillageAct;

internal sealed partial class VillageRig
{
    private Tween? _gesture;
    private float _emphasis,_progress;
    private float? _bladeAngle;
    private string? _motion;
    private Polygon2D? _club;
    private ShaderMaterial? _pelt;
    private Node2D? _traces;
    private bool _reverse;
    private float _distance;
    private Sprite2D? _shadow;
    private MegaCrit.Sts2.Core.Nodes.Combat.NCreature? _beast;
    private float _dazed;

    private void Daze(Vector2 size,float time)
    {
        _beast??=_body.GetParent().GetParent() as MegaCrit.Sts2.Core.Nodes.Combat.NCreature;
        float target=!_stopped && _beast?.Entity.IsStunned==true ? 1 : 0;
        _dazed=Mathf.MoveToward(_dazed,target,(float)_skin.GetProcessDeltaTime()*(target>0?4.8f:3.3f));
        if(_dazed==0) return;
        float dip=S(0,1,_dazed);
        float sway=Mathf.Sin(time*2.4f);
        bool bull=_kind=="bull";
        if(!bull)
        {
            // The muzzle, both tusks and chin move with a single skull pivot.
            var rect=_body.GetRect();
            var pivot=size*new Vector2(.34f,.51f);
            var drop=size*new Vector2(.014f*sway,.072f+.009f*Mathf.Sin(time*3.1f));
            float tilt=-.104f+.032f*sway;
            for(int j=0;j<UV.Length;j++)
            {
                var v=UV[j];
                float face=(1-S(.254f,.49f,v.X))*(1-S(.895f,.985f,v.Y));
                var rigid=rect.Position+pivot+(size*v-pivot).Rotated(tilt)+drop;
                float knee=S(.53f,.75f,v.Y)*(1-S(.76f,.97f,v.Y));
                float front=1-S(.36f,.8f,v.X);
                var bend=size*new Vector2(.035f*knee*front,(.018f+.049f*front)*(1-S(.62f,.97f,v.Y)));
                _points[j]=_points[j].Lerp((_points[j]+bend).Lerp(rigid,face),dip);
            }
            return;
        }
        // Rotate both horns and the muzzle together, releasing at the neck.
        var neck=size*new Vector2(.32f,.40f);
        var origin=_body.GetRect().Position;
        var nod=size*new Vector2(.011f*sway,.054f+.008f*Mathf.Sin(time*3.1f));
        for(int i=0;i<UV.Length;i++)
        {
            var p=UV[i];
            float front=1-S(.34f,.82f,p.X);
            float knee=S(.53f,.73f,p.Y)*(1-S(.75f,.96f,p.Y));
            float face=(1-S(.25f,.45f,p.X))*(1-S(.74f,.90f,p.Y));
            var head=origin+neck+(size*p-neck).Rotated(-.09f+.024f*sway)+nod;
            var bend=size*new Vector2(.026f*knee*front,(.012f+.04f*front)*(1-S(.59f,.95f,p.Y)));
            _points[i]=_points[i].Lerp((_points[i]+bend).Lerp(head,face),dip);
        }
    }

    private Texture2D? _standing;
    private void AttachClub()
    {
        string path=VillageArt.Root+"monsters/giant_";
        if(VillageArt.FindTexture(path+"raise.png") is not { } basePose ||
           VillageArt.FindTexture(path+"attack.png") is not { } weapon) return;
        _standing=_body.Texture;
        _pelt=(ShaderMaterial)_skin.Material.Duplicate();
        _pelt.SetShaderParameter("separate_club",true);
        _pelt.SetShaderParameter("lower_body",basePose);
        // Keep the entire forearm, fingers and both ends of the handle on one rigid island.
        Vector2[] outline=[new(27,652),new(41,621),new(70,606),new(265,500),
            new(267,481),new(289,457),new(307,445),new(310,422),new(323,400),
            new(336,392),new(355,359),new(373,342),new(398,331),new(433,331),
            new(460,345),new(468,369),new(459,393),new(434,412),new(414,428),
            new(395,451),new(375,466),new(367,487),new(363,511),new(349,528),
            new(315,544),new(295,542),new(289,534),new(165,638),new(119,688),
            new(88,705),new(47,702),new(29,681)];
        _club=new Polygon2D{Name="ClubAndForearm",Texture=weapon,UV=outline,Material=_skin.Material,
            Polygon=outline.Select(p=>(p-new Vector2(420,367))*.727f).ToArray()};
        _skin.AddChild(_club);
        _skin.Material=_pelt;
    }
    // This gesture runs independently of hit poses, including for non-damaging moves.
    internal void Gesture(string id)
    {
        if(_stopped) return;
        _gestureId=id;
        _gesturePhase=0;
        _reverse=false;
        var (amount,duration)=id switch {
            "CONFUSED" or "WAIT" or "WAIT_AGAIN" or "REVEAL" => (.58f,.72),
            "GUARD" or "DEFEND" or "FORTIFY" or "BRACE" or "RELOAD" => (-.85f,.51),
            "RALLY" or "TRAIN" or "ROAR" or "REINFORCE" or "REPLACE_BAG" => (1.3f,.74),
            "CHANT" or "PHASE" or "STRENGTHEN" or "PREPARE" => (.94f,.88),
            "SPIT" or "THROW" or "TORCH" or "OPENING" or "FIRE" or "ICE" or "STORM" => (.76f,.49),
            "COALS_FIRST" or "COALS_SECOND" or "SLIME" => (-.77f,.65),
            "SLASH" or "SWIPE" or "CLEAVE" or "STRIKE" or "SHELL_SHOVE" => (.66f,.41),
            "JAB" or "PECK" or "SHOT" or "PIERCE" => (-.51f,.28),
            "HAMMER" or "SMASH" or "KICK" or "HORNS" or "GORE" or "CHARGE" => (-.62f,.56),
            "BASH" or "COMBO" or "DAGGERS" or "DOUBLE" or "CLAWS" or "FLURRY" => (.67f,.63),
            "ROB" or "ROB_AGAIN" or "AMBUSH" or "CUNNING" => (.77f,.54),
            "ESCAPE" or "SWOOP" or "POUNCE" or "BITE" => (-.48f,.4),
            "RECOVER" or "FLUTTER" or "THORNS" or "REGENERATE" => (.83f,.7),
            "SLEEP" => (-.27f,1.2),
            "DRINK" => (-.28f,.81),
            _=>(.44f,.42)
        };
        _gesture?.Kill();
        _gesture=_skin.CreateTween().SetSpeedScale(VillageImpact.Speed);
        _gesture.TweenMethod(Callable.From<float>(t=>{
            _gesturePhase=t;
            _emphasis=amount*Mathf.Sin(t*Mathf.Pi)*(1+.32f*Mathf.Sin(2*t*Mathf.Tau));
            _skin.QueueRedraw();
        }),0f,1f,duration);
        _gesture.TweenCallback(Callable.From(()=>_emphasis=0));
    }

    internal void Perform(Tween tween,string trigger)
    {
        _motion=trigger;
        if(trigger is "VillageCharge" or "VillageHorns")
        {
            _shadow=_body.GetParent().GetNodeOrNull<Sprite2D>("VillageGroundShadow");
            _distance=ApproachDistance();
        }
        if(trigger=="VillageRiposte") _reverse=!_reverse;
        if(_traces==null)
        {
            _traces=new Node2D{Name="MotionTrails"};
            _skin.AddChild(_traces);
            _traces.Draw+=DrawTraces;
        }
        float duration=trigger switch {
            "VillageDrink"=>.82f, "VillageClub" or "VillageMiss"=>.75f,
            "VillageCut"=>.58f,"VillageRiposte"=>.48f,_=>.68f
        };
        tween.SetTrans(Tween.TransitionType.Linear);
        tween.TweenMethod(Callable.From<float>(t=>{
            _progress=t;
            _skin.QueueRedraw();
        }),0f,1f,duration);
        tween.TweenCallback(Callable.From(()=>{
            _motion=null;
            _progress=0;
            if(_shadow!=null) _shadow.Position=new Vector2(0,_shadow.Position.Y);
            _traces.QueueRedraw();
        }));
    }

    private float ApproachDistance()
    {
        var visual=(Node2D)_body.GetParent();
        float reach=_body.GetRect().Size.X*_body.Scale.X*.47f;
        var actor=_body.GetParent().GetParent() as MegaCrit.Sts2.Core.Nodes.Combat.NCreature;
        float nearest=float.MaxValue;
        if(actor?.Entity.Monster?.CombatState is { } combat)
            foreach(var target in combat.PlayerCreatures)
                if(target.IsAlive && VillageBattleArt.GetPosition(target) is { } pos)
                    nearest=Mathf.Min(nearest,-visual.ToLocal(pos).X);
        return nearest==float.MaxValue ? 330 : Mathf.Clamp(nearest-reach-45,0,1110);
    }

    private static float S(float lo,float hi,float x)=>Mathf.SmoothStep(lo,hi,x);
    private static float Swing(float t)=>1.71f*S(0,.29f,t)-1.93f*S(.29f,.55f,t)+.22f*S(.55f,1,t);
    private void PoseMove(Texture2D tex,Rect2 rect,float clock)
    {
        _traces?.QueueRedraw();
        _bladeAngle=null;
        float t=_progress;
        float pull=S(0,.23f,t)-S(.23f,.43f,t);
        float hit=S(.23f,.5f,t)-S(.54f,1,t);
        Vector2 size=rect.Size;
        if(_kind is "boar" or "bull") Daze(size,clock);
        if(_emphasis!=0 && _kind is not ("knight" or "horse" or "crow" or "giant"))
        {
            for(int i=0;i<UV.Length;i++)
            {
                var w=_weights[i];
                _points[i]+=size*new Vector2(.015f*w.Y-.019f*w.Z,-.019f*w.X-.02f*w.Y+.011f*w.W)*_emphasis;
            }
        }
        if(_motion is "VillageCut" or "VillageRiposte")
        {
            float b=Swing(t);
            if(_motion=="VillageRiposte" && !_reverse) b=1.49f*(S(0,.52f,t)-S(.61f,1,t));
            _bladeAngle=b;
            _body.Position=new Vector2(19*pull-87*hit,-9*pull);
            _body.Rotation=.05f*pull-.09f*hit;
        }
        if(_club!=null)
        {
            bool visible=tex==_standing;
            _club.Visible=visible;
            _skin.Material=visible?_pelt:_club.Material;
            if(!visible) return;
            bool smash=_motion is "VillageClub" or "VillageMiss";
            float angle=smash?Swing(t):0;
            float rise=Mathf.Max(0,angle)*.58f;
            if(smash)
            {
                _body.Position=new Vector2(18*pull-(_motion=="VillageMiss"?97:65)*hit,0);
                _body.Rotation=.044f*pull-.075f*hit;
            }
            for(int i=0;i<UV.Length;i++)
            {
                var p=UV[i];
                float w=S(.5f,.72f,p.X)*S(.29f,.59f,p.Y)*(1-S(.67f,.89f,p.Y))*(1-S(.83f,.99f,p.X));
                _points[i]+=new Vector2(-36*hit-13*rise,-51*rise-13*_emphasis)*w;
            }
            _club.Position=_points[11*Side+21]+new Vector2(-4,-9);
            _club.Rotation=.2f*(_handHit-_torsoHit)-.14f+angle*1.09f+.045f*Mathf.Sin(clock-.7f)+_emphasis*.19f;
            _club.Modulate=_body.SelfModulate;
        }
        if(_motion is "VillageCharge" or "VillageHorns")
        {
            bool horns=_motion=="VillageHorns";
            float run=S(.18f,.29f,t)*(1-S(.69f,.99f,t));
            float cycle=3*Mathf.Tau*t;
            float lunge=S(.16f,.5f,t)-S(.55f,1,t);
            _body.Position=new Vector2(32*pull-_distance*lunge,-13*run*Mathf.Abs(Mathf.Sin(cycle)));
            if(_shadow!=null) _shadow.Position=new Vector2(_body.Position.X,_shadow.Position.Y);
            for(int i=0;i<UV.Length;i++)
            {
                var p=UV[i];
                float legs=S(.64f,.97f,p.Y)*run;
                float step=cycle+(p.X<.5f?0:Mathf.Pi)+(p.X<.24f||p.X>.76f?1.4f:0);
                float head=_weights[i].Y*(.08f*pull+(horns?-.17f:.056f)*hit);
                _points[i]+=size*new Vector2(.068f*Mathf.Sin(step)*legs,head-.089f*Mathf.Max(0,Mathf.Cos(step))*legs);
            }
        }
        if(_motion=="VillageDrink")
        {
            float sip=S(0,.32f,t)-S(.66f,.98f,t);
            float tilt=sip*(.27f+.043f*Mathf.Sin(24*t));
            for(int i=0;i<UV.Length;i++)
            {
                var p=UV[i];
                var arm=p*size-new Vector2(219,53);
                float weight=(1-S(.17f,.34f,p.Y))*(1-S(.50f,.57f,p.X));
                _points[i]+=(arm.Rotated(tilt)-arm)*weight+new Vector2(6,-5)*sip*_weights[i].Y;
            }
        }
    }

    private void DrawTraces()
    {
        if(_motion==null || _traces is not { } n) return;
        float t=_progress;
        var r=_body.GetRect();
        if(_motion is "VillageCharge" or "VillageHorns")
        {
            for(int i=0;i<18;i++)
            {
                float u=(t-.2f-i*.021f)*2.7f;
                if(u<=0||u>=1) continue;
                var p=r.End+new Vector2(-r.Size.X*(i%2==0?.18f:.57f)+156*u,-16-u*(28+i%5*13));
                n.DrawCircle(p,9+(i%6+1)*7*u,new Color(.94f,.77f,.53f,.46f*(1-u)));
            }
        }
        else if(_motion=="VillageDrink")
        {
            for(int i=0;i<10;i++)
            {
                float u=(t-.21f-i*.035f)*2.3f;
                if(u<=0||u>=1) continue;
                var p=r.Position+new Vector2(147+i*18+12*Mathf.Sin(i+7*u),160-145*u);
                var c=new Color(.55f,1,.66f,Mathf.Sin(Mathf.Pi*u));
                n.DrawLine(p-Vector2.Up*8,p+Vector2.Up*8,c,4,true);
                n.DrawLine(p-Vector2.Right*8,p+Vector2.Right*8,c,4,true);
            }
        }
        else if(_king==null && t>.29f && t<.68f)
        {
            bool club=_club!=null;
            var center=club?_club!.Position:r.Position+new Vector2(119,122);
            float a=Mathf.Sin((t-.29f)/.39f*Mathf.Pi);
            for(int i=0;i<3;i++)
            {
                float angle=club?2.39f:2.18f;
                float b=angle+(_bladeAngle??_club!.Rotation);
                float sign=_motion=="VillageRiposte"&&!_reverse?-1:1;
                var c=club?new Color(.97f,.76f,.5f,a*.52f):new Color(1,.91f,.66f,.82f*a);
                n.DrawArc(center,(club?351:210)-i*14,b,b+sign*(1.54f-i*.29f)*a,28,c,6-i*2,true);
            }
        }
    }
}
