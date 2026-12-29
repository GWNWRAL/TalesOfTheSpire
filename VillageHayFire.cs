using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace VillageAct;

internal static class VillageHayFire
{
    internal const float Duration=1.08f;
    private static Shader? _paint;
    // The canvas extends above the original silhouette for flames and smoke.
    private const string Burn="""
        shader_type canvas_item;
        uniform float phase;
        varying vec2 st;
        void vertex(){
            st=(UV-vec2(.5,1.))*vec2(1.36,2.05)+vec2(.5,1.);
            VERTEX+=(st-UV)/TEXTURE_PIXEL_SIZE;
        }
        float hash(vec2 p){return fract(sin(dot(p,vec2(41.3,289.7)))*4375.45);}
        float noise(vec2 p){
            vec2 i=floor(p),f=fract(p);
            f=f*f*(3.-2.*f);
            return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+1.),f.x),f.y);
        }
        void fragment(){
            float t=phase;
            float h=1.-st.y;
            float x=st.x-.5;
            float flow=noise(vec2(9.*x,4.*h-6.*t));
            float wisp=noise(vec2(23.*x-2.*h,7.*h-13.*t));
            float grain=noise(st*vec2(27.,19.));
            float fall=smoothstep(.27,.81,t);
            float height=1.-fall*(.93+.045*sin(19.*x)+.02*grain);
            vec2 uv=vec2(.5+x/(1.+.08*fall),1.-h/height);
            vec4 hay=texture(TEXTURE,clamp(uv,vec2(0.),vec2(1.)));
            if(uv.y<0. || abs(uv.x-.5)>.5) hay.a=0.;
            float spread=abs(x+.13)*.47+h*.22;
            float age=t-spread+.065*(grain-.5);
            float charred=smoothstep(.025,.26,age);
            vec3 coal=mix(vec3(.125,.082,.076),vec3(.39,.32,.29),grain);
            hay.rgb=mix(hay.rgb,coal,charred);
            hay.rgb+=vec3(.99,.32,.04)*smoothstep(.0,.06,age)*(1.-smoothstep(.08,.22,age));
            hay.a*=1.-smoothstep(.77,.98,t+.07*grain);
            float fuel=smoothstep(0.,.24,t-.52*abs(x+.13))*(1.-smoothstep(.45,.86,t));
            float plume=fuel*(.69+.78*flow+.38*wisp)*(1.-smoothstep(.04,.57,abs(x-.09*h+.065*sin(8.*h-17.*t))));
            float tongues=.5+.5*sin(34.*x-3.7*h+3.*flow+9.*t);
            float heat=plume*(.66+.38*tongues)-h;
            float flame=smoothstep(-.035,.08,heat)*smoothstep(0.,.12,fuel)*smoothstep(.012,.12,h+.04*wisp);
            vec3 fire=mix(vec3(.88,.17,.035),vec3(1.,.57,.045),smoothstep(.01,.19,heat));
            fire=mix(fire,vec3(1.,.94,.53),smoothstep(.26,.88,heat+.16*wisp));
            float smoke=smoothstep(.21,.52,t)*(1.-smoothstep(.69,1.,t))
                *smoothstep(.36,.8,flow*.7+wisp*.3)*(1.-smoothstep(.19,.51,abs(x-.16*h)))
                *smoothstep(.04,.46,h)*(1.-smoothstep(1.05,1.9,h))*.64;
            float alpha=hay.a+(1.-hay.a)*smoke;
            vec3 color=mix(vec3(.22,.18,.19),hay.rgb,hay.a);
            color+=vec3(.29,.086,.018)*fuel;
            COLOR=vec4(mix(color,fire,flame),alpha+(1.-alpha)*flame);
        }
        """;

    internal static bool Ignite(Sprite2D body)
    {
        if(body.Texture is not {} tex || NCombatRoom.Instance?.CombatVfxContainer is not {} layer) return false;
        body.Visible=false;
        if(VillageImpact.Speed>2) return true;
        // Keep the embers alive independently of the removed combatant.
        var root=new Node2D {Name="BurningHay"};
        layer.AddChild(root);
        root.GlobalTransform=body.GlobalTransform;
        var rect=body.GetRect();
        var mat=new ShaderMaterial {Shader=_paint??=new Shader {Code=Burn}};
        root.AddChild(new Sprite2D {Texture=tex,Centered=false,Position=rect.Position,Material=mat});
        // Let the brim tip and fall into the flames before the straw collapses.
        if(body.GetNodeOrNull<Sprite2D>("VillageSkin/StrawHat") is {} worn)
        {
            var hat=new Sprite2D { Texture=worn.Texture,Offset=worn.Offset,
                Transform=worn.Transform,SelfModulate=worn.SelfModulate };
            root.AddChild(hat);
            var drop=hat.CreateTween().SetSpeedScale(VillageImpact.Speed).SetParallel();
            drop.TweenProperty(hat,"position",hat.Position+rect.Size*new Vector2(-.14f,.48f),.47)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            drop.TweenProperty(hat,"rotation",hat.Rotation-.72f,.47);
            drop.TweenProperty(hat,"modulate",new Color(1.6f,.49f,.13f,0),.24).SetDelay(.21);
        }
        var sparks=new Node2D {Position=rect.End-new Vector2(rect.Size.X*.5f,0)};
        root.AddChild(sparks);
        float t=0;
        sparks.Draw+=()=>{
            for(int i=0;i<34;i++)
            {
                float seed=i*2.39996f;
                float life=(t-.06f-.41f*(i%9)/9f)/(.34f+.045f*(i%5));
                if(life<=0 || life>=1) continue;
                float x=.29f*Mathf.Sin(seed)+.19f*life+.052f*Mathf.Sin(seed+8*life);
                var p=new Vector2(x,-.14f-life*(.72f+.13f*(i%7)))*rect.Size;
                var light=new Color(1,.48f+.082f*(i%6),.15f,Mathf.Sin(Mathf.Pi*life));
                sparks.DrawLine(p,p+new Vector2(-.007f,.034f)*rect.Size,light,rect.Size.X*.008f,true);
            }
        };
        var tween=root.CreateTween().SetSpeedScale(VillageImpact.Speed);
        tween.TweenMethod(Callable.From<float>(v=>{
            t=v;
            mat.SetShaderParameter("phase",v);
            sparks.QueueRedraw();
        }),0f,1f,Duration);
        tween.TweenCallback(Callable.From(root.QueueFree));
        return true;
    }
}
