using Godot;
using MegaCrit.Sts2.Core.Commands;

namespace VillageAct;

internal sealed partial class VillageRig
{
    private Node2D? _lionFace;
    private float _lionTime, _gape;
    private Transform2D _muzzle;
    private void BindLion()
    {
        BuildLionMesh();
        BindRoarAir();
        _lionFace=new Node2D { Name="LionMuzzle" };
        _skin.AddChild(_lionFace);
        _lionFace.Draw+=DrawLion;
    }

    private void AnimateLion(string id)
    {
        _motion=id;
        _lionTime=0;
        _impulse=0;
        bool sounded=false;
        float length=id=="VillageRoar"?1.17f:id=="VillageBite"?.68f:.88f;
        _action=_skin.CreateTween().SetSpeedScale(VillageImpact.Speed);
        _action.TweenMethod(Callable.From<float>(t=>{
            _lionTime=t;
            if(!sounded && id=="VillageRoar" && t>=.28f)
            {
                sounded=true;
                SfxCmd.Play("event:/sfx/enemy/enemy_attacks/mawler/mawler_roar",.62f);
                VillageActionEffects.Dust(_body.GetParent(),new Vector2(-105,0),1.12f);
            }
        }),0f,length,length);
        _action.TweenCallback(Callable.From(()=>_motion=null));
    }

    // Transforms use the original 322 x 280 painting as bind space.
    private void SkinLion(Rect2 rect,float clock,float breath)
    {
        float t=_lionTime;
        bool roar=_motion=="VillageRoar", bite=_motion=="VillageBite", claws=_motion=="VillageClaws";
        float Pulse(float a,float b,float c,float d)=>S(a,b,t)-S(c,d,t);
        float crouch=roar?Pulse(0,.19f,.20f,.34f):bite?Pulse(0,.15f,.16f,.25f):claws?Pulse(0,.105f,.11f,.21f):0;
        float arch=roar?Pulse(.18f,.38f,.76f,1.12f):0;
        float bellow=roar?Pulse(.21f,.405f,.735f,1.07f):0;
        float ripple=bellow*Mathf.Sin(29*t);
        float leap=bite?Pulse(.14f,.30f,.36f,.67f):0;
        float air=bite?Pulse(.16f,.245f,.25f,.39f):0;
        float rake=claws?Pulse(.09f,.21f,.22f,.34f)+Pulse(.31f,.41f,.43f,.54f)+Pulse(.5f,.63f,.65f,.86f):0;
        float lean=claws?Pulse(.07f,.21f,.64f,.87f):0;
        _gape=.81f*bellow+.019f*ripple+(bite?.72f*Pulse(.12f,.24f,.27f,.35f):0)+.19f*rake;
        var origin=new Bone(Transform2D.Identity);
        var pelvis=origin.Child(new(218,142),.025f*air,new(-68*leap-24*lean,-22*air));
        var ribs=pelvis.Child(new(180,143),.075f*arch-.078f*crouch+.06f*_torsoHit,
            new(10*crouch-10*leap-14*rake+7*_torsoHit,7*crouch-5*arch-2*breath+4*lean));
        var neck=ribs.Child(new(111,119),.19f*arch-.08f*crouch-.125f*leap,
            new(-6*bellow-6*leap,4*crouch-5*arch+1.4f*ripple));
        var skull=neck.Child(new(56,103),.35f*arch+.025f*ripple+.04f*breath+.12f*_headHit+.16f*leap-.08f*rake);
        _mandible=skull.Child(new(35,119),-_gape,new(-3.5f*_gape,2f*_gape));
        var mane=neck.Child(new(85,105),.085f*bellow*Mathf.Sin(29*t-.75f)+.035f*breath-.11f*leap);
        var tail=pelvis.Child(new(256,136),-.33f-.13f*Mathf.Sin(clock*1.25f)-.24f*arch-.28f*leap);
        _tailBase=tail;
        _tailTip=tail.Child(new(281,200),.32f*Mathf.Sin(clock*1.25f-.85f)-.22f*arch);
        float sweep=claws?Pulse(.15f,.24f,.27f,.35f)+Pulse(.35f,.44f,.47f,.55f)+Pulse(.57f,.67f,.72f,.85f):0;
        // Protract the shoulder first. Uncurl the wrist as the paw moves down.
        var shoulder=ribs.Child(new(115,154),.85f*rake+.21f*air,new(-14*rake,-11*rake));
        var wrist=shoulder.Child(new(113,214),-.22f*rake-.26f*sweep+.31f*air,new(-13*rake,-3*rake+11*sweep));
        _lionArm=shoulder;
        _lionWrist=wrist;
        var rear=pelvis.Child(new(221,162),-.24f*air);
        var scale=rect.Size/new Vector2(322,280);
        for(int i=0;i<UV.Length;i++)
        {
            Vector2 p=UV[i]*new Vector2(322,280);
            float x=p.X,y=p.Y;
            var q=(ribs.Map*p).Lerp(pelvis.Map*p,S(140,218,x));
            var head=(mane.Map*p).Lerp(skull.Map*p,1-S(48,99,x));

            q=q.Lerp(head,(1-S(87,159,x))*(1-S(126,189,y)));

            var fore=(shoulder.Map*p).Lerp(wrist.Map*p,S(192,229,y));
            float moving=(claws?0:S(96,114,x))*(1-S(132,166,x));
            var paws=(pelvis.Map*p).Lerp(fore,moving).Lerp(rear.Map*p,S(158,205,x));
            q=q.Lerp(paws,S(147,209,y));
            q=q.Lerp(p,S(192,239,y)*(1-Mathf.Max(air,leap)));
            _points[i]=rect.Position+q*scale;
        }
        _lionHead=skull;
        _muzzle=new Transform2D(Vector2.Right*scale.X,Vector2.Down*scale.Y,rect.Position)*skull.Map;
        UpdateRoarAir();
        _lionFace!.QueueRedraw();
    }

    private void DrawLion()
    {
        var face=_lionFace!;
        if(_gape<.035f || _stopped) return;
        face.DrawSetTransformMatrix(_muzzle);
        DrawMouth(face);
    }
}
