using Godot;

namespace VillageAct;

internal sealed partial class VillageRig
{
    // Rest-space pivots. Transform is the accumulated skinning transform from
    // the root through this bone. A child inherits its parent's moving pivot.
    private readonly record struct Bone(Transform2D Map)
    {
        internal Bone Child(Vector2 pivot,float radians,Vector2 shift=default)
        {
            var local=new Transform2D(radians,Vector2.Zero);
            local.Origin=pivot+shift-local.BasisXform(pivot);
            return new Bone(Map*local);
        }
    }

    private readonly record struct Blend(float Spine,float Skull,float Forearm,float Tip);
    private Blend[] _binding=null!;
    private Vector2 _elbow,_hand;
    private bool _beastRig;
    private float _mass,_torsoHit,_headHit,_handHit,_flash,_follow,_settle;
    private string _gestureId="";
    private float _gesturePhase;
    private readonly float[] _impacts=[10,10,10,10];
    private int _nextImpact;

    private void BindBones()
    {
        _beastRig=_kind is "boar" or "horse" or "lion" or "bull";
        _mass=_kind switch {
            "giant" or "snail"=>.46f, "blacksmith" or "bull" or "horse"=>.68f,
            "knight" or "lion" or "boar"=>.78f, "crow" or "spearman" or "goblin"=>1.21f,
            _=>1
        };
        (_elbow,_hand)=_kind switch {
            "spearman"=>(new Vector2(.37f,.45f),new Vector2(.26f,.39f)),
            "goblin"=>(new Vector2(.36f,.55f),new Vector2(.24f,.55f)),
            "crow"=>(new Vector2(.64f,.29f),new Vector2(.78f,.19f)),
            "poacher"=>(new Vector2(.37f,.39f),new Vector2(.26f,.34f)),
            "mercenary" or "blacksmith"=>(new Vector2(.4f,.5f),new Vector2(.31f,.59f)),
            "knight"=>(new Vector2(.51f,.34f),new Vector2(.41f,.34f)),
            "giant"=>(new Vector2(.72f,.43f),new Vector2(.78f,.63f)),
            _=>(_bones.Shoulder+new Vector2(-.08f,.096f),_bones.Shoulder+new Vector2(-.20f,.14f))
        };
        _binding=new Blend[UV.Length];
        for(int i=0;i<UV.Length;i++)
        {
            var p=UV[i];
            float spine=1-S(.47f,.9f,p.Y);
            if(_kind=="knight") spine*=1-S(.34f,.54f,p.Y);
            if(_kind=="giant") spine*=S(.19f,.42f,p.X)*S(.21f,.4f,p.Y);
            if(_kind=="witch") spine*=S(.24f,.41f,p.X);
            if(_kind=="horse") spine*=1-S(.29f,.52f,p.X);
            if(_kind=="snail") spine*=1-S(.2f,.47f,p.X);
            float outward=(_kind is "crow" or "giant"?1:-1)*(p.X-_elbow.X);
            _binding[i]=new(spine,1-S(_bones.Neck.Y-.15f,_bones.Neck.Y+.05f,p.Y),
                S(-.11f,.08f,outward),S(.036f,.19f,outward));
        }
    }

    // Independent hit pulses overlay an existing action. A flurry never resets
    // a moving sprite to the origin or cuts short its cast, jump or recovery.
    internal void Impact()
    {
        if(_stopped) return;
        _impacts[_nextImpact++%_impacts.Length]=0;
        if(_kind=="bag") _velocity=Mathf.Clamp(_velocity*.5f+6.3f,4.2f,8);
        _flash=1;
        _skin.QueueRedraw();
    }

    private void AdvanceBones(float dt)
    {
        float speed=VillageImpact.Speed;
        dt*=speed;
        _torsoHit=_headHit=_handHit=0;
        _flash=Mathf.Max(0,_flash-dt*4.6f);
        float stiffness=1.28f-.28f/_mass;
        static float Kick(float t) => t<=0?0:Mathf.Sin(t*19)*Mathf.Exp(-8.8f*t)*1.85f;
        for(int i=0;i<_impacts.Length;i++)
        {
            if(_impacts[i]>.75f) continue;
            float t=(_impacts[i]+=dt)*stiffness;
            _torsoHit+=Kick(t);
            _headHit+=Kick(t-.029f);
            _handHit+=Kick(t-.056f);
        }
        _torsoHit=Mathf.Clamp(_torsoHit,-.42f,1.26f)*_mass;
        _headHit=Mathf.Clamp(_headHit,-.45f,1.28f)*_mass;
        _handHit=Mathf.Clamp(_handHit,-.48f,1.3f)*_mass;
        _follow=Mathf.Lerp(_follow,_impulse,1-Mathf.Exp(-24*dt));
        _settle=Mathf.Lerp(_settle,_follow,1-Mathf.Exp(-13*dt));
        _skin.Modulate=new Color(1+.13f*_flash,1-.48f*_flash,1-.58f*_flash);
    }

    private void SkinBones(Rect2 rect,float t,float pace,float breath,float nod,float arm,float cloth,Vector2 lift)
    {
        var size=rect.Size;
        float sway=(.72f*Mathf.Sin(.53f*t)+.28f*Mathf.Sin(1.23f*t+.45f))*pace;
        float alert=Mathf.Pow(Mathf.Max(0,Mathf.Sin(.31f*t+.83f)),8)*pace;
        float brace=_gestureId is "GUARD" or "DEFEND" or "FORTIFY" or "BRACE" ? -_emphasis:0;
        float rise=_gestureId is "RALLY" or "ROAR" or "CHANT" or "REINFORCE" or "TRAIN" or "PHASE" ? _emphasis:0;
        float beats=_gestureId is "RELOAD" or "WAIT" or "CONFUSED" or "REVEAL" ?
            _emphasis*Mathf.Sin(_gesturePhase*4*Mathf.Pi):0;
        float drive=_impulse;
        if(_motion is "VillageCharge" or "VillageHorns" or "VillageCut" or "VillageRiposte" or "VillageClub" or "VillageMiss")
            drive=S(.24f,.5f,_progress)-S(.53f,.95f,_progress)-.7f*(S(0,.2f,_progress)-S(.2f,.42f,_progress));
        float flex=(_kind is "bag" or "haystack" or "large_haystack")?.48f:1;
        if(_stopped) flex=0;
        float twist=flex*(.028f*sway-.086f*drive+.134f*_torsoHit+.026f*rise-.04f*brace);
        float dip=flex*(.035f*brace-.03f*rise+.017f*_torsoHit+.013f*Mathf.Abs(drive));
        var root=new Bone(Transform2D.Identity);
        var waist=root.Child(size*new Vector2(.54f,.67f),twist*.46f,size*new Vector2(.009f*sway,dip));
        var chest=waist.Child(size*new Vector2(.49f,.47f),twist*.54f,size*lift);
        var neck=chest.Child(size*_bones.Neck,nod+.11f*_headHit+.067f*alert+.071f*beats+.068f*rise);
        var skull=neck.Child(size*(_bones.Neck+new Vector2(-.04f,-.085f)),.05f*(alert-breath)+.086f*(_headHit-_torsoHit));
        var shoulder=(_beastRig||_kind=="snake"?neck:chest).Child(size*_bones.Shoulder,
            arm+.092f*(_handHit-_torsoHit)+.059f*brace);
        float whip=_follow-_settle;
        float elbowAngle=.054f*Mathf.Sin(t-1.5f)*pace-.21f*whip+.12f*_handHit+.11f*rise-.096f*brace;
        if(_beastRig || _kind is "blacksmith" or "giant" or "snake") elbowAngle*=.32f;
        var forearm=shoulder.Child(size*_elbow,elbowAngle);
        var grip=forearm.Child(size*_hand,-.16f*whip+.046f*beats+.05f*_handHit);
        var train=chest.Child(size*_bones.Tail,cloth-.105f*_handHit+.087f*whip);
        for(int i=0;i<UV.Length;i++)
        {
            var p=UV[i]*size;
            var w=_weights[i];
            var b=_binding[i];
            var torso=chest.Map*p;
            var q=p.Lerp(torso,b.Spine);
            if(w.Y>0) q=q.Lerp((neck.Map*p).Lerp(skull.Map*p,b.Skull),w.Y);
            if(w.Z>0)
            {
                var limb=(shoulder.Map*p).Lerp(forearm.Map*p,b.Forearm);
                q=q.Lerp(limb.Lerp(grip.Map*p,b.Tip),w.Z);
            }
            if(w.W>0) q=q.Lerp(train.Map*p,w.W);
            _points[i]=rect.Position+(_kind=="crow" ? q : q.Lerp(p,S(.78f,.97f,UV[i].Y)));
        }
    }
}
