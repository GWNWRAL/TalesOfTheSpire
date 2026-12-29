using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Nodes.Vfx;

namespace VillageAct;

internal sealed partial class VillageRig
{
    private float _reach, _clamp, _fall, _stride, _run;
    private void SnakeStrike()
    {
        var tween = _action = _skin.CreateTween().SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        if (SaveManager.Instance.PrefsSave.FastMode == FastModeType.Fast) tween.SetSpeedScale(2);
        var reach = Callable.From<float>(v => _reach=v);
        var jaw = Callable.From<float>(v => _clamp=v);
        tween.TweenMethod(reach,_reach,-.19f,.092);
        tween.Parallel().TweenMethod(jaw,_clamp,-.18f,.092);
        tween.TweenMethod(reach,-.19f,1f,.128);
        tween.Parallel().TweenMethod(jaw,-.18f,1f,.062).SetDelay(.074);
        tween.TweenInterval(.042);
        tween.TweenMethod(reach,1f,-.045f,.23);
        tween.Parallel().TweenMethod(jaw,1f,0f,.16);
        tween.TweenMethod(reach,-.045f,0f,.12);
    }

    internal void Collapse(float fraction) => _fall=fraction;
    internal void Stride(float phase, float weight) { _stride=phase; _run=weight; }

    private void PoseAction(Vector2 size)
    {
        static float S(float a,float b,float x) => Mathf.SmoothStep(a,b,x);
        if (_reach!=0 || _clamp!=0)
        {
            // The jaw hinges below the eye. The lower neck uncoils while the base stays planted.
            for(int i=0;i<UV.Length;i++)
            {
                var uv=UV[i];
                float x=uv.X,y=uv.Y;
                if(y>.72f) continue;
                float head=1-S(.235f,.39f,x);
                float neck=(1-S(.24f,.662f,y))*(1-S(.435f,.59f,x)*S(.462f,.56f,y));
                // Keep the forked tongue with the jaw and out of the neck bend.
                head*=1-S(.195f,.29f,x)*S(.276f,.372f,y);
                float jaw=head*S(.14f,.26f,y)*(1-S(.36f,.43f,y));
                float skull=head*(1-S(.36f,.43f,y));
                var p=(uv-new Vector2(.325f,.14f))*size;
                float angle=.77f*_clamp*jaw-.15f*_clamp*skull;
                neck=Mathf.Lerp(neck,1,skull);
                float taper=S(.318f,.423f,y)*(1-S(.438f,.576f,y))*(1-S(.485f,.64f,x));
                float narrow=(x-.395f)*.36f*taper*Mathf.Max(0,_reach);
                _points[i]+=p.Rotated(angle)-p+size*(new Vector2(-.54f,-.058f)*(_reach*neck)-new Vector2(narrow,0));
            }
        }
        else if (_fall>0)
        {
            float fore=S(.13f,.49f,_fall), hind=S(.29f,.67f,_fall);
            float drop=S(.31f,.63f,_fall)-.078f*Mathf.Sin(Mathf.Pi*S(.63f,.77f,_fall));
            float flinch=Mathf.Sin(Mathf.Pi*S(0,.23f,_fall));
            for(int i=0;i<UV.Length;i++)
            {
                var p=UV[i];
                float x=p.X,y=p.Y;
                float front=1-S(.37f,.77f,x);
                float bend=Mathf.Lerp(hind,fore,front);
                float head=1-S(.19f,.42f,x);
                float tail=S(.81f,.95f,x);
                float shin=S(.56f,.87f,y);
                float fold=1-S(.55f,.985f,y);
                float lift=(.259f*fore*front+.246f*hind*(1-front))*fold;
                float nod=head*(drop*.136f-flinch*.06f)*(1-S(.54f,.81f,y));
                float lag=tail*S(.5f,.82f,_fall)*(1-S(.68f,.96f,y));
                float slide=bend*shin*(-.12f*front+(1-front)*(.068f-.166f*S(.72f,.96f,x)));
                _points[i]+=size*new Vector2(slide+(.066f*flinch-.075f*fore)*fold+.038f*lag,
                    Mathf.Min(lift+nod-.038f*flinch*fold+.073f*lag,(1-y)*.83f));
            }
        }
        else if (_run>0)
        {
            float cycle=Mathf.Sin(_stride),kick=Mathf.Cos(_stride);
            bool goblin=_kind=="goblin";
            for(int i=0;i<UV.Length;i++)
            {
                var p=UV[i];
                float x=p.X,y=p.Y;
                float legs=S(.61f,.94f,y);
                float side=2*S(.42f,.61f,x)-1;
                float arm=(1-S(.38f,.49f,x))*S(.34f,.56f,y)*(1-S(.6f,.73f,y));
                float trailing=S(.62f,.88f,x)*(1-S(.69f,.85f,y));
                float torso=1-S(.21f,.77f,y);
                float dx=legs*side*cycle*.114f-.084f*torso+arm*.087f*cycle;
                float dy=-legs*Mathf.Max(0,side*kick)*.127f+arm*kick*.069f;
                dx+=trailing*(goblin ? .048f : .114f);
                dy+=trailing*(.05f*cycle-(goblin ? .02f : .095f));
                _points[i]+=size*new Vector2(dx,dy)*_run;
            }
        }
    }
}

internal static class VillageActionEffects
{
    // Dust stays at the footfall instead of following the running sprite.
    internal static void Dust(Node parent, Vector2 foot, float size)
    {
        var cloud=new Node2D { Name="VillageFootfall", Position=foot, Scale=Vector2.One*size };
        parent.AddChild(cloud);
        float age=0;
        cloud.Draw+=()=>
        {
            for(int i=0;i<7;i++)
            {
                float u=Mathf.Clamp(age*1.22f-i*.035f,0,1);
                float x=(i-3)*(4+10*u)-u*12;
                float y=-u*(9+(i*17)%19);
                float radius=(6+i%4*2)*Mathf.Sqrt(u);
                cloud.DrawSetTransform(new Vector2(x,y),0,new Vector2(1.6f,.68f));
                cloud.DrawCircle(Vector2.Zero,radius,new Color(.92f,.72f,.48f,.38f*(1-u)));
            }
        };
        var puff=cloud.CreateTween();
        puff.TweenMethod(Callable.From<float>(v=>{age=v;cloud.QueueRedraw();}),0f,1f,.32);
        puff.TweenCallback(Callable.From(cloud.QueueFree));
    }

    internal static async Task Flee(Creature creature)
    {
        var mode=SaveManager.Instance.PrefsSave.FastMode;
        if(mode!=FastModeType.Instant && creature.GetCreatureNode() is { } node && creature.IsAlive)
        {
            bool goblin=creature.Monster is VillageGoblin;
            float duration=(goblin ? .75f : .85f)*(mode==FastModeType.Fast ? .56f : 1f);
            node.AnimHideIntent();
            node.AnimateOutStateDisplay();
            VillageMonsterArt.Flee(node,duration,goblin);
            await Cmd.Wait(duration);
        }
        await CreatureCmd.Escape(creature);
    }

    internal static Node2D? Bite(Creature target)
    {
        if(target.GetCreatureNode() is not { } node) return null;
        var hit=new Node2D { Name="VillageFangStrike", Rotation=-.19f };
        var center=node.VfxSpawnPosition+Vector2.Down*16;
        float t=0;
        hit.Draw+=()=>
        {
            float close=Mathf.SmoothStep(0,.25f,t);
            float fade=1-Mathf.SmoothStep(.31f,.61f,t);
            float gap=54*(1-close)+6;
            foreach(int side in new[]{-1,1})
            {
                float x=side*34;
                if(fade>0)
                {
                    Vector2[] tooth=[new(x-side*14,-gap-56),new(x+side*17,-gap-58),new(x+side*13,-gap-26),
                        new(x-side*7,-gap+10),new(x-side*11,-gap-24)];
                    hit.DrawColoredPolygon(tooth,new Color(.98f,1,.71f,fade));
                    hit.DrawPolyline([..tooth,tooth[0]],new Color(.19f,.31f,.06f,fade),3,true);
                    hit.DrawLine(new(x+side*6,-gap-48),new(x-side*4,-gap),new Color(1,1,1,fade),4,true);
                    hit.DrawColoredPolygon([new(x-10,gap+24),new(x,gap+1),new(x+10,gap+24)],new Color(.87f,.98f,.51f,fade));
                }
                if(close>.7f)
                {
                    var puncture=new Vector2(x-side*5,0);
                    float a=1-Mathf.SmoothStep(.47f,1,t);
                    hit.DrawCircle(puncture,10*a,new Color(.68f,.96f,.2f,a));
                    hit.DrawCircle(puncture,6*a,new Color(.19f,.07f,.11f,a));
                    hit.DrawLine(puncture,puncture+Vector2.Down*(23*t),new Color(.62f,.83f,.12f,a),4*a,true);
                }
            }
            float u=Mathf.Clamp((t-.16f)/.84f,0,1);
            if(u>0)
            for(int i=0;i<12;i++)
            {
                var dir=Vector2.FromAngle(i*2.4f);
                var p=dir*((65+i%4*11)*Mathf.Sqrt(u))+Vector2.Down*(52*u*u);
                hit.DrawLine(p,p-dir*(16*(1-u)),new Color(.78f,.98f,.34f,1-u),3,true);
            }
        };
        hit.Ready+=()=>
        {
            hit.GlobalPosition=center;
            var tween=hit.CreateTween();
            tween.TweenMethod(Callable.From<float>(v=>{ t=v; hit.QueueRedraw(); }),0f,1f,
                SaveManager.Instance.PrefsSave.FastMode==FastModeType.Fast ? .23 : .42);
            tween.TweenCallback(Callable.From(hit.QueueFree));
        };
        return hit;
    }
}
