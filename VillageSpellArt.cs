using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace VillageAct;

internal static partial class VillageSpellArt
{
    private static readonly Color Ice=new("65dbff"), Fire=new("ff762d"), Storm=new("ae92ff");
    private const string Enemy="event:/sfx/enemy/enemy_attacks/";
    private static void Cue(string path,float volume)
    {
        if(SaveManager.Instance.PrefsSave.FastMode!=FastModeType.Instant)
            SfxCmd.Play(path,volume);
    }
    private static Color Tint(Color color,float alpha) => new(color,Mathf.Clamp(alpha,0,1));
    private static Vector2 Ray(float a,float radius) => Vector2.FromAngle(a)*radius;
    private static void Animate(string name,Vector2 origin,float duration,Action<Node2D,float> paint,Action<Node2D,float>? warp=null)
    {
        var speed=SaveManager.Instance.PrefsSave.FastMode;
        if(speed==FastModeType.Instant || NCombatRoom.Instance?.CombatVfxContainer is not { } layer) return;
        var fx=new Node2D {Name=name};
        layer.AddChild(fx);
        fx.GlobalPosition=origin;
        float t=0;
        if(name is "SpellSeal" or "Incantation")
        {
            var air=new VillageAir(fx,"SigilAir",5,new(305,305),true);
            warp=(_,u)=>air.Set(Vector2.Zero,u,.76f*Mathf.Sin(u*Mathf.Pi));
        }
        fx.Draw+=()=>paint(fx,t);
        var tween=fx.CreateTween();
        tween.TweenMethod(Callable.From<float>(v=>{ t=v;warp?.Invoke(fx,v);fx.QueueRedraw(); }),0f,1f,
            duration*(speed==FastModeType.Fast ? .56f : 1f));
        tween.TweenCallback(Callable.From(fx.QueueFree));
    }

    private static void Halo(Node2D n,Vector2 p,float r,Color color,float opacity)
    {
        for(int i=6;i>0;i--)
            n.DrawCircle(p,r*i/6,Tint(color,opacity*(7-i)*.048f));
    }

    private static void Star(Node2D n,Vector2 p,float angle,float r,Color color)
    {
        if(r<.2f) return;
        for(int i=0;i<4;i++)
        {
            var arm=Ray(angle+i*Mathf.Pi*.5f,r);
            var cross=arm.Orthogonal()*.16f;
            n.DrawColoredPolygon([p+arm,p+cross,p-cross],color);
        }
    }

    private static void Seal(Node2D n,Vector2 p,Color color,float t,float radius)
    {
        float a=Mathf.SmoothStep(0,.12f,t)*(1-Mathf.SmoothStep(.62f,1,t));
        float r=radius*(.56f+.44f*Mathf.SmoothStep(0,.28f,t));
        if(a<.01f) return;
        n.DrawArc(p,r,0,Mathf.Tau,88,Tint(color,.28f*a),10,true);
        n.DrawArc(p,r,0,Mathf.Tau,88,Tint(color.Lightened(.55f),a),2,true);
        n.DrawArc(p,r*.78f,0,Mathf.Tau,78,Tint(color,a),2,true);
        for(int i=0;i<12;i++)
        {
            float angle=i*Mathf.Tau/12;
            float b=angle+t*1.5f;
            n.DrawArc(p,r*1.09f,b,b+.36f,10,Tint(color,a),3,true);
            var v=Ray(angle-t,r*.89f);
            var s=v.Orthogonal()*.055f;
            n.DrawPolyline([p+v-s,p+v*1.07f,p+v+s,p+v*.93f,p+v-s],Tint(Colors.White,a),1.6f,true);
            if(i%2!=0) continue;
            n.DrawLine(p+Ray(b,.78f*r),p+Ray(b+Mathf.Tau/3,.78f*r),Tint(color,.75f*a),2,true);
            Star(n,p+Ray(b,1.08f*r),b,r*.12f,Tint(Colors.White,a));
        }
    }

    // Project the entire rotating design, including its runes, onto a tilted plane.
    private static void Portal(Node2D n,Color c,float t,bool floor=false)
    {
        float a=Mathf.SmoothStep(0,.12f,t)*(1-Mathf.SmoothStep(.64f,1,t));
        if(a<.01f) return;
        float r=(floor?148:104)*(.54f+.46f*Mathf.SmoothStep(0,.24f,t));
        float turn=c==Fire ? -.23f : c==Ice ? -.11f : .14f;
        Vector2 Project(float b,float size,float depth=0)
        {
            var v=Ray(b,size);
            float k=r/(1-.23f*(floor?v.Y:v.X)+depth*.22f);
            return floor ? new Vector2(k*v.X,k*v.Y*.32f+depth*r)
                         : new Vector2(k*v.X*(.49f+.12f*t)+depth*r,k*v.Y).Rotated(turn);
        }
        void Arc(float size,float depth,float start,float span,int count,Color color,float width)
        {
            var points=new Vector2[count+1];
            for(int i=0;i<=count;i++) points[i]=Project(start+span*i/count,size,depth);
            n.DrawPolyline(points,color,width,true);
        }
        var hot=Tint(c.Lightened(.63f),a);
        var ink=Tint(c,a*.93f);
        float spin=t*(c==Ice?-1.6f:1.6f);
        float gap=(floor?-.09f:.32f)*Mathf.Sin(Mathf.Pi*t);
        Arc(.86f,gap,0,Mathf.Tau,64,Tint(c,.52f*a),2);
        Arc(1,0,0,Mathf.Tau,72,Tint(c,.23f*a),10);
        Arc(1,0,0,Mathf.Tau,72,hot,2);
        Arc(.76f,0,0,Mathf.Tau,64,ink,2);
        for(int i=0;i<12;i++)
        {
            float b=i*Mathf.Tau/12+spin;
            Arc(1.09f,0,b,.36f,7,ink,3);
            float h=b-2*spin;
            n.DrawPolyline([Project(h-.065f,.87f),Project(h,.97f),Project(h+.065f,.87f),Project(h,.79f),Project(h-.065f,.87f)],hot,1.6f,true);
            if(i%2!=0) continue;
            var tip=Project(b,.76f);
            n.DrawLine(Project(b,.86f,gap),Project(b,1),Tint(c,.48f*a),1.7f,true);
            if(c==Ice)
            {
                n.DrawLine(Vector2.Zero,tip,hot,2,true);
                n.DrawPolyline([Project(b-.23f,.63f),tip*.58f,Project(b+.23f,.63f)],ink,2,true);
            }
            else if(c==Storm)
                n.DrawPolyline([tip,Project(b+.55f,.33f),Project(b+.12f,.42f),Vector2.Zero],hot,2,true);
            else
                n.DrawPolyline([tip,Project(b+.82f,.41f),Project(b+Mathf.Tau/3,.76f)],ink,2,true);
            Star(n,Project(b,1.09f),b,r*.105f,Tint(Colors.White,a));
        }
        Halo(n,Vector2.Zero,r*.61f,c,a);
        Star(n,Vector2.Zero,turn,r*.34f*a,Tint(Colors.White,a));
    }

    internal static void Enchant(Creature caster,bool phase)
    {
        if(caster.GetCreatureNode() is not { } actor) return;
        Cue(phase ? Enemy+"aeonglass/aeonglass_ebb" : Enemy+"aeonglass/aeonglass_buff",.49f);
        Cue(phase ? Enemy+"soul_fysh/soul_fysh_reappear" : "event:/sfx/ui/enchant_shimmer",.29f);
        Animate(phase?"Veil":"Incantation",actor.VfxSpawnPosition,.92f,(n,t)=>
        {
            Color c=phase ? new("96aaff") : new("ffc769");
            float a=Mathf.Sin(t*Mathf.Pi);
            Halo(n,Vector2.Zero,145,c,.46f*a);
            if(phase) Veil(n,t);
            else
            {
                Glyphs(n,c,t);
                Seal(n,Vector2.Zero,c,t,146);
            }
            for(int i=0;i<26;i++)
            {
                float u=(t+i*.618f)%1, angle=i*2.4f+t*4;
                var p=new Vector2(Mathf.Cos(angle)*(phase?132*(1-u):103),124-290*u+24*Mathf.Sin(angle));
                Star(n,p,angle,(4+i%7)*Mathf.Sin(u*Mathf.Pi),Tint(c.Lightened(.38f),a));
            }
            if(!phase) return;
            for(int i=0;i<4;i++)
            {
                float y=128-285*((t+i*.25f)%1);
                n.DrawSetTransform(new(0,y),-.18f,new(1,.24f));
                n.DrawArc(Vector2.Zero,129-39*t,t*8+i,t*8+i+4.6f,48,Tint(c,a*.85f),6,true);
            }
        });
    }

    internal static async Task Cast(Creature caster,IReadOnlyList<Creature> targets,string spell,int index)
    {
        if(caster.GetCreatureNode() is not { } source) return;
        float flight=spell=="ICE" ? .29f : .46f;
        Color color=spell=="FIRE"?Fire:spell=="ICE"?Ice:Storm;
        var from=VillageMonsterArt.RigFor(source)?.StaffRelease() ?? source.VfxSpawnPosition+new Vector2(-123,-23);
        Cue(spell switch {
            "FIRE"=>Enemy+"knowledge_demon/knowledge_demon_flame",
            "ICE"=>Enemy+"infested_prisms/infested_prisms_attack",
            _=>"event:/sfx/characters/fugitive/fugitive_shock"
        },spell=="ICE"?.34f:.55f);
        if(VillageMonsterArt.RigFor(source)==null)
            Animate("SpellSeal",from,flight+.17f,(n,t)=>Portal(n,color,t));
        foreach(var target in targets)
        {
            if(!target.IsAlive || target.GetCreatureNode() is not { } actor) continue;
            var end=actor.VfxSpawnPosition;
            VillageAir? lens=null;
            Animate("Witch"+spell,end,flight+.39f,(n,t)=>
            {
                float u=t*(flight+.39f)/flight;
                float v=Mathf.Clamp(u,0,1);
                float impact=Mathf.Clamp((u-1)*flight/.39f,0,1);
                var start=n.ToLocal(from);
                if(spell=="STORM") Thunder(n,v,impact);
                else if(u<1) Missile(n,start,spell=="ICE",v,index);
                if(u>=1) Burst(n,color,impact,spell=="ICE");
            },(n,t)=>{
                float v=Mathf.Clamp(t*(flight+.39f)/flight,0,1);
                bool bolt=spell=="STORM",ice=spell=="ICE";
                lens??=new VillageAir(n,"SpellAir",bolt?4:ice?3:2,bolt?new(292,510):Vector2.One*(ice?161:248),true);
                var p=bolt?new Vector2(0,-100):Flight(n.ToLocal(from),v,ice,index);
                lens.Set(p,t,Mathf.Sin(Mathf.Pi*t)*(bolt?1.22f:1));
            });
        }
        await Cmd.CustomScaledWait(flight*.56f,flight);
        if(spell=="FIRE")
            foreach(var target in targets)
                if(target.IsAlive && target.GetCreatureNode() is { } hit) FireExplosion(hit.VfxSpawnPosition);
        Cue(spell switch {
            "FIRE"=>"event:/sfx/characters/attack_fire",
            "ICE"=>"event:/sfx/ui/enchant_simple",
            _=>Enemy+"living_fog/living_fog_explode"
        },spell=="ICE"?.23f:.47f);
    }

    // Each ribbon follows a sampled trajectory, tapering to a fine point.
    private static void Ribbon(Node2D n,Func<float,Vector2> path,float width,Color c)
    {
        var p=path(0);
        for(int i=1;i<=24;i++)
        {
            float s=i/24f;
            var q=path(s);
            if(p.DistanceSquaredTo(q)>.04f)
            {
                float w=Mathf.Max(.6f,width*(1-s*s));
                n.DrawLine(p,q,Tint(c,c.A*(1-.72f*s)),w,true);
                if(w>3) n.DrawCircle(q,w*.46f,Tint(c,c.A*(1-s)));
            }
            p=q;
        }
    }

    private static void Glyphs(Node2D n,Color c,float t)
    {
        float glow=Mathf.Sin(t*Mathf.Pi);
        for(int i=0;i<12;i++)
        {
            float angle=i*Mathf.Tau/12-.95f*t;
            var p=Ray(angle,167+10*Mathf.Sin(7*t+i));
            Vector2 Tip(float x,float y) => p+new Vector2(x,y).Rotated(angle+Mathf.Pi/2);
            var color=Tint(c.Lightened(.44f),glow);
            n.DrawPolyline([Tip(-7,-5),Tip(0,-12),Tip(7,-5),Tip(0,0),Tip(0,12)],color,2.7f,true);
            n.DrawLine(Tip(-7,7),Tip(6,i%2==0 ? 0 : 10),color,2,true);
            if(i%3==0) Halo(n,p,30,c,glow);
        }
    }

    private static void Veil(Node2D n,float t)
    {
        var c=new Color("b2a2ff");
        float a=Mathf.Sin(Mathf.Pi*t);
        for(int i=0;i<4;i++)
        {
            float phase=i*Mathf.Pi*.5f;
            Vector2 Helix(float u)
            {
                float b=phase+6*t-4.8f*u;
                return new Vector2(Mathf.Cos(b)*(154-68*t),105-256*u-32*t+32*Mathf.Sin(b));
            }
            Ribbon(n,Helix,13,Tint(c,a*.49f));
            Ribbon(n,Helix,2,Tint(Colors.White,a*.94f));
            Star(n,Helix(.5f),t*3,15*a,Tint(Colors.White,a));
        }
        for(int i=0;i<17;i++)
        {
            var p=Ray(i*2.4f+t,100+74*t);
            var h=new Vector2(0,(17+i%12)*a);var w=new Vector2(8*a,0);
            if(a>.01f) n.DrawColoredPolygon([p-h,p+w,p+h,p-w],Tint(c,a*.42f));
        }
    }

    private static Vector2 Flight(Vector2 start,float u,bool ice,int index) =>
        start*(1-u)+Vector2.Up*(Mathf.Sin(u*Mathf.Pi)*(ice?36+index*88:143));

    private static void Missile(Node2D n,Vector2 start,bool ice,float t,int index)
    {
        Vector2 Path(float u) => Flight(start,u,ice,index);
        var p=Path(t);
        var d=(Path(t+.01f)-p).Normalized();
        var perp=d.Orthogonal();
        float tail=Mathf.Min(t,ice ? .39f:.32f);
        Vector2 Wake(float s)=>Path(t-s*tail);
        var c=ice?Ice:Fire;
        Ribbon(n,Wake,ice?32:69,Tint(c,.33f));
        for(int i=0;i<5;i++)
        {
            float phase=i*2.4f+t*(ice?7:12);
            float len=.61f+.34f*Mathf.Cos(i*3.7f);
            Vector2 Stream(float s) => Wake(s*len)+perp*((ice?17:31)*Mathf.Sin(phase+7*s)*(1-s*.69f));
            Ribbon(n,Stream,ice?4:17,Tint(ice?c.Lightened(.2f):new Color("ff491c"),.8f));
            if(i%2==0) Ribbon(n,Stream,ice?1.8f:6,Tint(ice?Colors.White:new Color("ffde59"),.92f));
        }
        for(int i=0;i<25;i++)
        {
            float s=(.618f*i+t*1.3f)%1;
            var ember=Wake(s)+perp*(Mathf.Sin(16*i)*Mathf.Sqrt(s)*(ice?51:76));
            var light=Tint(c.Lightened(i%3*.32f),1-s);
            if(ice) Star(n,ember,t*4+i,4+i%7,light);
            else n.DrawLine(ember,ember+d*(4+i%15),light,2+i%4,true);
        }
        Halo(n,p,ice?62:97,c,.95f);
        if(!ice)
        {
            for(int i=0;i<4;i++)
            {
                float b=t*11+i*Mathf.Pi*.5f;
                var edge=Ray(b,31);
                n.DrawColoredPolygon([p+edge,p+edge.Orthogonal(),p-d*(57+i*8)+edge],new Color("ff8e21"));
            }
            n.DrawCircle(p,33,new Color("ff9d1a"));
            n.DrawCircle(p+d*6,25,new Color("ffe665"));
            n.DrawCircle(p+d*9,16,new Color("fffce2"));
            n.DrawArc(p,42,d.Angle()-1.48f,d.Angle()+1.48f,28,new Color("ffea8a"),4,true);
            for(int i=0;i<3;i++)
            {
                float b=i*Mathf.Tau/3+t*13;
                Vector2 Flare(float s)=>p+Ray(b+1.82f*s,30+s*32)-d*s*s*65;
                Ribbon(n,Flare,8,new Color("ffbb35"));
                Ribbon(n,Flare,2,new Color("fff1a3"));
            }
            return;
        }
        for(int i=-1;i<=1;i++)
        {
            float k=i==0?1:.45f;
            var mid=p+perp*(31*i)-d*(1-k)*94;
            var a=mid+d*(79*k);var b=mid-d*(53*k);var r=perp*(22*k);
            n.DrawColoredPolygon([a,b+r,b-d*18*k,b-r],new Color("276ca8"));
            n.DrawColoredPolygon([a,b+r,b],Ice);
            n.DrawColoredPolygon([a,b,b-r],new Color("d7ffff"));
            n.DrawPolyline([b-r,a,b+r],Colors.White,1.8f,true);
            n.DrawLine(a,b,Colors.White,2.5f,true);
            var ridge=b+d*(29*k);
            n.DrawPolyline([b+r,ridge,b-r],new Color("a6faff"),2,true);
            n.DrawColoredPolygon([ridge,b+r,a],new Color("69aff6ac"));
            Star(n,ridge+d*(k*75*((t*2)%1)),t*3,13*k,Colors.White);
            Star(n,b+r,t*5,12*k,Colors.White);
        }
    }

    private static void Thunder(Node2D n,float t,float impact)
    {
        float flash=1-Mathf.SmoothStep(.18f,.8f,impact);
        float seed=Mathf.Floor(9*t+impact*6);
        var top=new Vector2(50,-440);
        for(int j=0;j<3;j++)
        {
            var p=top+new Vector2((j-1)*117,0);
            float intensity=(j==1?1:.54f)*flash;
            for(int i=1;i<=21;i++)
            {
                float u=i/21f;
                if(u>Mathf.SmoothStep(.20f+j*.07f,.88f+j*.05f,t)) break;
                float noise=Mathf.Sin(i*17.41f+seed*3+j*8)*22+Mathf.Sin(2.45f*i+seed+j)*19;
                float dx=(1-u)*(50+(j-1)*117)+(i==21?0:noise);
                var next=new Vector2(dx,-440*(1-u));
                n.DrawLine(p,next,Tint(Storm,.18f*intensity),40,true);
                n.DrawLine(p,next,Tint(Storm,.75f*intensity),13,true);
                n.DrawLine(p,next,Tint(Colors.White,intensity),j==1?4:2,true);
                if(i%4==0)
                {
                    var side=Vector2.Right*(i%8==0?1:-1);
                    var fork=next+side*43;
                    n.DrawPolyline([p,fork,fork-side*9+Vector2.Down*24,fork+side*49+Vector2.Down*58],Tint(Storm.Lightened(.48f),intensity),2,true);
                    Star(n,p,seed,14*intensity,Tint(Colors.White,intensity));
                }
                p=next;
            }
        }
        Halo(n,Vector2.Zero,169,Storm,t*flash);
        if(impact>0)
        {
            for(int i=0;i<7;i++)
            {
                var v=Ray(i*Mathf.Tau/7+impact*.4f,66+impact*108);
                var k=v.Orthogonal()*.19f;
                n.DrawPolyline([v*.24f,v*.51f+k,v*.58f-k*.3f,v,v*1.09f-k],Tint(Storm.Lightened(.58f),flash),3,true);
            }
        }
        n.DrawSetTransform(new(0,100));
        Portal(n,Storm,t*.65f+impact*.35f,true);
        n.DrawSetTransform(Vector2.Zero);
    }

    private static void Burst(Node2D n,Color c,float t,bool ice)
    {
        float a=1-t;
        Halo(n,Vector2.Zero,170,c,a);
        if(ice)
        {
            // Each shard blooms from the impact, fractures and falls under gravity.
            float spread=Mathf.Sqrt(t),growth=Mathf.SmoothStep(0,.14f,t);
            for(int i=0;i<12;i++)
            {
                float angle=i*Mathf.Tau/12+.16f*Mathf.Sin(i*13);
                var ray=Ray(angle,1);
                float length=(i%2==0?86:48)*growth*a;
                var joint=ray*(15+spread*(58+i%4*15))+Vector2.Down*119*t*t;
                var axis=ray.Rotated(t*t*(i%2==0?2.3f:-2.6f));
                var wing=axis.Orthogonal()*length*.18f;
                var point=joint+axis*length*.72f;
                var root=joint-axis*length*.32f;
                if(length<1)continue;
                n.DrawColoredPolygon([root,joint-wing,point],Tint(new Color("4083cb"),a));
                n.DrawColoredPolygon([root,point,joint+wing],Tint(new Color("b5faff"),a));
                n.DrawLine(point,joint+wing,Tint(Colors.White,a),2,true);
                Star(n,point,angle,8*a,Tint(Colors.White,a));
            }
        }
        else n.DrawArc(Vector2.Zero,26+Mathf.Sqrt(t)*118,0,Mathf.Tau,64,Tint(c,a*.7f),4,true);
        if(c==Fire)
        {
            for(int i=0;i<10;i++)
            {
                var ember=Ray(i*2.4f,89*Mathf.Sqrt(t))+Vector2.Up*88*t;
                Halo(n,ember,38*a,Fire,.65f*a);
                var tip=ember+new Vector2(21*Mathf.Sin(i*7+t*8),-47-i%4*13)*a;
                var side=Vector2.Right*19*a;
                if(a>.01f)
                {
                    n.DrawColoredPolygon([ember-side,tip,ember+side,ember+Vector2.Down*12*a],Tint(new Color("ff541b"),.82f*a));
                    n.DrawColoredPolygon([ember-side*.6f,ember.Lerp(tip,.62f),ember+side*.6f],Tint(new Color("ffe478"),a));
                }
                n.DrawCircle(ember,15*a,Tint(new Color("ffca58"),a*.83f));
            }
        }
        for(int i=0;i<23;i++)
        {
            float angle=i*2.4f;
            var p=Ray(angle,(49+4*(i%19))*Mathf.Sqrt(t))+Vector2.Down*66*t*t;
            var v=Ray(angle+2*t,(ice?28:18)*a);
            if(a>.02f) n.DrawColoredPolygon([p+v,p-v*.4f+v.Orthogonal()*.22f,p-v*.4f-v.Orthogonal()*.22f],Tint(c.Lightened(i%3*.32f),a));
            if(i%3==0) Star(n,p,angle,11*a,Tint(Colors.White,a));
        }
    }
}
