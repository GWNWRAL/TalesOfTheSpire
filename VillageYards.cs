using Godot;

namespace VillageAct;

internal static class VillageYards
{
    // Shared canvas shader, with a separate material for each active courtyard.
    private static readonly Shader Air = new() { Code = """
        shader_type canvas_item;
        uniform int yard;
        uniform sampler2D timber : source_color, filter_linear_mipmap, repeat_disable;
        uniform float gust;
        float zone(vec2 p,vec2 center,vec2 radius){
            return 1.-smoothstep(.60,1.,length((p-center)/radius));
        }
        float redCloth(vec3 c){
            return smoothstep(.012,.047,c.r-max(c.g,c.b)*1.48);
        }
        float stream(vec2 p,float t){
            return sin(46.*p.x-3.*t+sin(23.*p.y+t))*.65+sin(77.*p.x-5.*t)*.35;
        }
        float grain(vec2 p){
            vec3 a=fract(p.xyx*vec3(.1031,.1030,.0973));
            a+=dot(a,a.yzx+33.33);
            return fract((a.x+a.y)*a.z);
        }
        float driftNoise(vec2 p){
            vec2 b=floor(p),u=fract(p);
            u=u*u*(3.-2.*u);
            return mix(mix(grain(b),grain(b+vec2(1.,0.)),u.x),
                       mix(grain(b+vec2(0.,1.)),grain(b+vec2(1.)),u.x),u.y);
        }
        // Flattened pools with a low contact shadow and broken bands of reflected sky.
        vec3 slime(vec3 col,vec2 q,float t){
            if(abs(q.x)>1.3 || abs(q.y)>1.55) return col;
            float x=q.x;
            float bend=.27*sin(4.6*x)+.09*sin(13.*x+t*.45);
            q.y+=bend;
            float ripple=driftNoise(q*vec2(9.,2.)+vec2(t*.16,0.))-.5;
            float r=length(q)+.25*ripple+.10*sin(11.*x+1.6*q.y)+.033*sin(28.*x-3.*q.y);
            float body=1.-smoothstep(.93,1.,r);
            col*=1.-.29*(1.-smoothstep(.90,1.12,r));
            float depth=smoothstep(-.87,.79,q.y+.35*ripple);
            vec3 gel=mix(vec3(.10,.29,.21),vec3(.57,.68,.29),depth);
            float glint=driftNoise(vec2(x*6.-t*.23,q.y*2.5+.08*t));
            float rim=smoothstep(.72,.94,r)*smoothstep(.27,.7,glint);
            float gleam=(1.-smoothstep(.014,.105,abs(q.y+.43+.25*ripple)))*smoothstep(.40,.62,glint);
            float streak=driftNoise(vec2(9.*x+t*.17,q.y*14.+2.*ripple));
            col=mix(col,gel,body*(.51+.21*glint));
            col+=body*(rim*.43+gleam*.48+.19*smoothstep(.74,.94,streak))*vec3(1.,.98,.71);
            return col;
        }
        // xy refracts only the scenery. z carries the slower, rising smoke.
        vec3 plume(vec2 q,float t){
            float h=q.y;
            if(h<.22 || h>2.52 || abs(q.x)>2.25) return vec3(0.);
            float x=q.x-.22*h-.11*h*sin(3.4*h-1.6*t);
            vec2 flow=vec2(x,h);
            float curl=driftNoise(flow*vec2(2.1,2.6)-vec2(.17,1.36)*t)-.5;
            flow.x+=.49*curl;
            float wisps=driftNoise(flow*vec2(5.,4.3)-vec2(.32,2.19)*t);
            float density=smoothstep(.42,.93,h)*(1.-smoothstep(1.14,2.52,h));
            density*=1.-smoothstep(.1,.72+.31*h,abs(flow.x+.29*(wisps-.5)));
            density*=.13+.39*smoothstep(.18,.79,.5+curl*.78+.4*(wisps-.5));
            float heat=smoothstep(.22,.56,h)*(1.-smoothstep(.8,1.65,h))
                *(1.-smoothstep(.12,.94,abs(x)));
            float shimmer=sin(24.*h-9.*t+6.*curl+3.*x);
            return vec3(heat*vec2(.00155*shimmer+.002*curl,.0013*(wisps-.5)),density);
        }
        vec3 blaze(vec3 col,vec2 q,float t,float pile){
            if(abs(q.x)<1.08 && q.y>-.15 && q.y<.69){
                vec2 wood=vec2(.5+q.x/2.16,.638-q.y*.86);
                if(pile==3.) wood.x=1.-wood.x;
                vec4 logs=texture(timber,vec2((wood.x+mod(pile,3.))/3.,wood.y));
                float shadow=1.-smoothstep(.52,1.,length(vec2(q.x,(q.y+.045)*8.)));
                col=mix(col*(1.-.55*shadow),logs.rgb,logs.a);
            }
            q.y-=.097*(1.-smoothstep(.15,.99,abs(q.x)));
            if(abs(q.x)>1.9 || q.y>1.95 || q.y<-.62) return col;
            float h=max(0.,q.y);
            float wind=.20*h+.095*sin(4.*h-2.*t)*h;
            vec2 uv=vec2(q.x-wind,h);
            float billow=driftNoise(uv*vec2(2.8,2.)-vec2(.27,1.6)*t);
            float glow=1.-smoothstep(.06,1.55,length(vec2(q.x,(q.y-.15)*(q.y<.15?2.1:1.))));
            col+=vec3(.44,.14,.025)*glow*(.48+.76*billow);
            if(abs(q.x)>1.28 || h>1.28 || q.y<-.11) return col;
            uv.x+=(billow-.5)*(.21+.38*h)+.062*sin(11.*h-5.*t);
            float rolls=driftNoise(uv*vec2(5.8,2.8)-vec2(.22,2.7)*t);
            float tips=driftNoise(uv*vec2(13.,4.6)-vec2(.4,4.7)*t);
            float fuel=1.-smoothstep(.1,1.05,abs(uv.x));
            float f=(.22+.62*rolls+.32*tips+.28*(billow-.55))*fuel-h;
            float base=smoothstep(-.061,.038,q.y+.044*(tips-.5)+.026*sin(16.*q.x));
            float flame=base*smoothstep(.025,.107,f);
            vec3 heat=mix(vec3(.97,.19,.025),vec3(1.,.55,.063),smoothstep(.11,.28,f));
            heat=mix(heat,vec3(1.,.9,.47),smoothstep(.315,.47,f+.09*tips));
            return mix(col,heat,flame*(.74+.23*rolls)*mix(.32,1.,smoothstep(.0,.23,h)));
        }
        void fragment(){
            vec3 fabric=vec3(0.); float fabricMix=0.;
            vec2 p=UV;
            float t=TIME;
            float w=stream(p,yard==4 ? gust*2. : t);
            float sky=0.;
            float flare=sin(11.*t)*.37+sin(16.7*t)*.22+sin(7.5*t)*.41;
            float fire=0.;
            float water=0.;
            if(yard==0){
                sky=zone(p,vec2(.453,.025),vec2(.263,.211));
                float hem=zone(p,vec2(.873,.423),vec2(.077,.038))
                        +zone(p,vec2(.188,.405),vec2(.058,.040));
                p.y+=w*.0038*hem;
            }else if(yard==1){
                sky=zone(p,vec2(.567,.01),vec2(.28,.188));
                fire=zone(p,vec2(.197,.523),vec2(.041,.059));
                p.y+=fire*(.013*sin(p.x*327.+8.*t)+.008*flare);
                p.x+=fire*.003*sin(96.*p.y-9.*t);
            }else if(yard==2){
                sky=zone(p,vec2(.50,.042),vec2(.263,.22));
                water=smoothstep(.476,.50,p.y)*(1.-smoothstep(.535,.56,p.y))
                    *smoothstep(.22,.36,p.x)*(1.-smoothstep(.7,.798,p.x));
                p.y+=water*.0031*sin(p.y*665.+5.4*t+sin(37.*p.x-t));
                p.x+=water*.004*cos(422.*p.y-3.3*t);
                float canopy=zone(p,vec2(.203,.207),vec2(.128,.18))+zone(p,vec2(.858,.291),vec2(.121,.152));
                p.x+=canopy*w*.0046;
            }else if(yard==3){
                sky=zone(p,vec2(.472,0.),vec2(.344,.224));
                // Only the fabric moves. Holes expose the original stationary palisade.
                if(p.y>.403 && p.y<.553){
                    vec2 q=p*vec2(680.,340.);
                    bool east=q.x>340.;
                    float u=(q.x-(east?529.:235.))/(east?31.:38.);
                    float v=(q.y-137.)/51.;
                    float edge=1.-smoothstep(.69,1.,abs(u)+.52*v);
                    float loose=smoothstep(.12,.76,v)*(1.-smoothstep(.88,1.,v));
                    float phase=2.2*t-2.7*u-2.*v+(east?2.5:.1);
                    if(edge*loose>.001){
                        vec2 shift=edge*loose*vec2(2.65*sin(phase)+.68*sin(phase*2.1),1.35*cos(phase+v))/vec2(680.,340.);
                        vec3 base=texture(TEXTURE,p).rgb;
                        vec3 moved=texture(TEXTURE,p-shift).rgb;
                        float here=redCloth(base),there=redCloth(moved);
                        // Continue the grain vertically behind a lifted hem.
                        vec3 boards=texture(TEXTURE,vec2(p.x,(186.+(q.y-166.)*.13)/340.)).rgb;
                        vec3 fixedWall=mix(base,boards,here);
                        fabric=mix(fixedWall,moved,there);
                        fabricMix=smoothstep(0.,.05,edge*loose);
                    }
                }
            }else{
                sky=zone(p,vec2(.628,.022),vec2(.333,.29));
                float trees=zone(p,vec2(.704,.385),vec2(.077,.093));
                p.x-=trees*(1.-smoothstep(.348,.454,p.y))*(.008*sin(3.*t)+.004*w);
                // The fence spans the full field. Keep its original texture coordinates.
            }
            vec2 fire0,fire1,fire2,fire3;
            vec3 air=vec3(0.);
            if(yard==3){
                vec2 floor_uv=vec2(UV.x,.582-UV.y);
                fire0=(floor_uv-vec2(.105,.001))/vec2(.071,.185);
                air+=plume(fire0,t);
                fire1=(floor_uv-vec2(.463,.004))/vec2(.045,.122);
                air+=plume(fire1,t+4.);
                fire2=(floor_uv-vec2(.842,.003))/vec2(.080,.203);
                air+=plume(fire2,t+1.2);
                fire3=(floor_uv-vec2(.952,.0))/vec2(.041,.132);
                air+=plume(fire3,t+2.3);
                p+=air.xy;
            }
            vec3 col=mix(texture(TEXTURE,p).rgb,fabric,fabricMix);
            if(sky>.001){
                float s=yard==4 ? .085*gust : .049*t;
                float a=fract(s),b=fract(s+.5);
                float drift=sky*(.088-.16*p.y);
                col=mix(texture(TEXTURE,p-vec2(drift*(b-.5),0.)).rgb,
                    texture(TEXTURE,p-vec2(drift*(a-.5),0.)).rgb,
                    smoothstep(0.,.5,min(a,1.-a)));
            }
            if(yard==1){
                float warmth=zone(p,vec2(.206,.551),vec2(.24,.36));
                col+=vec3(1.,.54,.13)*(.08*flare*warmth+.125*fire*(.55+flare));
            }
            if(yard==2){
                float glint=sin(925.*p.y+t*4.2+sin(p.x*107.+t*2.));
                col+=vec3(1.,.77,.56)*water*.071*smoothstep(.66,1.,glint);
            }
            float bank=.5+.5*sin(12.*p.x-11.*p.y-t*.33+sin(8.*p.x+t*.19));
            col*=1.-.106*bank*smoothstep(.425,.7,p.y);
            col=mix(col,vec3(.79,.67,.61),.071*bank*zone(p,vec2(.5,.373),vec2(.29,.091)));
            float haze=(1.-smoothstep(.05,.33,abs(p.y-.395)))*(.64+.36*bank);
            col=mix(col,vec3(.77,.74,.70),haze*(yard==0?.31:.115));
            if(yard==4){
                float y=p.y+.012*sin(10.*p.x+5.*p.y)+.027*p.x;
                float band=floor(y*47.);
                float seed=fract(sin(band*28.31)*438.2);
                float x=fract(p.x*1.33+seed*9.-gust*(.56+seed*.67));
                float streak=(1.-smoothstep(.012,.103,abs(fract(y*47.)-.5)))
                    *(1.-smoothstep(.01,.16,abs(x-.5)));
                float plume=sin(35.*y+sin(p.x*7.-gust*3.))*sin(11.*p.x-6.*gust+17.*y);
                col=mix(col,vec3(.98,.91,.76),(.23*streak+.115*smoothstep(.18,1.,plume))
                    *(1.-smoothstep(.55,.82,p.y)));
            }
            float chroma=max(col.r,max(col.g,col.b))-min(col.r,min(col.g,col.b));
            float fade=(yard==0?.224:yard==1?.20:yard==2?.09:.155)*smoothstep(.08,.45,chroma);
            col=mix(col,vec3(dot(col,vec3(.255,.655,.09))),fade*(1.-.52*fire));
            if(yard==2 && p.y>.584 && p.y<.85){
                col=slime(col,(p-vec2(.782,.675))/vec2(.193,.036),t);
                col=slime(col,(p-vec2(.543,.659))/vec2(.102,.016),t+3.);
                col=slime(col,(p-vec2(.927,.614))/vec2(.065,.012),t+2.);
                col=slime(col,(p-vec2(.586,.727))/vec2(.028,.009),t+1.);
            }
            if(yard==3){
                vec3 soot=mix(vec3(.155,.133,.158),vec3(.46,.29,.205),smoothstep(.29,.49,UV.y));
                col=mix(col,soot,min(.53,air.z));
            }
            if(yard==3 && UV.y>.19 && UV.y<.72){
                col=blaze(col,fire0,t,0.);
                col=blaze(col,fire1,t+4.,1.);
                col=blaze(col,fire2,t+1.2,2.);
                col=blaze(col,fire3,t+2.3,3.);
            }
            COLOR=vec4(col,1.)*COLOR.a;
        }
        """ };

    private static readonly string[] Stages =
        ["VillageSquare","VillageForgeYard","VillageOrchard","VillageTollgate","VillageMillYard"];

    private static float _direction = 1;
    internal static void SetWind(float sign) => _direction = sign;

    internal static void Dress(Node background)
    {
        for (int i=0;i<Stages.Length;i++)
        {
            if (background.FindChild(Stages[i],true,false) is not TextureRect stage) continue;
            if (stage.HasNode("VillageSails") || stage.HasNode("AutumnLeaves") || stage.HasNode("Sparks") || stage.HasNode("BanditEmbers")) return;
            var mat = new ShaderMaterial { Shader=Air };
            mat.SetShaderParameter("yard",i);
            if(i==3) mat.SetShaderParameter("timber",GD.Load<Texture2D>(VillageArt.Landscape("gate_fuel")));
            stage.Material = mat;
            if (i==4)
            {
                _direction=1;
                float phase=0, velocity=1;
                stage.CreateTween().SetLoops().TweenMethod(Callable.From<float>(_ =>
                {
                    float dt=(float)stage.GetProcessDeltaTime();
                    velocity=Mathf.MoveToward(velocity,_direction,dt*6);
                    phase+=dt*velocity;
                    mat.SetShaderParameter("gust",phase);
                }),0f,1f,1);
            }
            stage.PivotOffset=stage.Size*.5f;
            int yard=i;
            void Fit()
            {
                var view=stage.GetViewportRect().Size;
                stage.Scale=new Vector2(Mathf.Clamp((view.X+255)/stage.Size.X,.81f,1f),
                    Mathf.Clamp((view.Y+115)/stage.Size.Y,.925f,1f));
                float margin=Math.Max(0,(stage.Size.Y*stage.Scale.Y-view.Y)*.5f);
                stage.Position=-stage.Size*.5f+new Vector2(0,yard==0?Math.Min(32,margin*.63f):0);
            }
            Fit();
            var viewport=stage.GetViewport();
            viewport.SizeChanged+=Fit;
            stage.TreeExiting+=()=>viewport.SizeChanged-=Fit;
            if(i==0) Sails(stage,stage.Size*new Vector2(.722f,.167f),stage.Size.Y*.071f,true);
            if(i is 2 or 3) BossDetails(stage,i==3);
            if(i==1) Sparks(stage);
            else if(i!=3)
            {
                var leaves=new VillageLeaves(stage,i==2?24:i==4?20:9);
                leaves.Node.CreateTween().SetLoops().TweenMethod(Callable.From<float>(time =>
                    leaves.Fall(time,stage.Size)),0f,120f,120);
            }
            return;
        }
    }

    private static void BossDetails(TextureRect stage, bool fire)
    {
        var layer=new Node2D { Name=fire ? "BanditEmbers" : "SnailBubbles" };
        stage.AddChild(layer);
        float time=0;
        Vector2[] anchors=fire
            ? [new(.105f,.58f),new(.463f,.578f),new(.842f,.579f),new(.935f,.582f)]
            : [new(.782f,.675f),new(.543f,.659f),new(.927f,.614f),new(.586f,.727f)];
        layer.Draw+=()=>
        {
            for(int i=0;i<(fire?48:20);i++)
            {
                int group=i%4;
                float u=(time*(fire?5+i%5:3+i%3)/10+i*.618034f)%1;
                var p=stage.Size*anchors[group];
                if(fire)
                {
                    float size=group is 0 or 2 ? 1f : .62f;
                    p+=size*new Vector2(96*Mathf.Sin(i*37)+u*38+12*Mathf.Sin(8*u+i),-u*(145+25*(i%7)));
                    layer.DrawLine(p,p+new Vector2(-1.5f,3+i%5),new Color(1,.7f,.22f,Mathf.Sin(u*Mathf.Pi)),2,true);
                }
                else
                {
                    float scale=group==0?1:group==3?.25f:.5f;
                    p+=scale*new Vector2(240*Mathf.Sin(i*19),13*Mathf.Cos(i*5));
                    float radius=(4+i%8)*Mathf.Sqrt(u)*Mathf.Sqrt(scale);
                    float alpha=1-Mathf.SmoothStep(.78f,1,u);
                    layer.DrawCircle(p,radius,new Color(.35f,.53f,.16f,.52f*alpha));
                    layer.DrawArc(p,radius,3.4f,5.8f,10,new Color(.95f,1,.69f,.8f*alpha),1.7f,true);
                    if(u>.8f)
                    {
                        layer.DrawSetTransform(p,0,new Vector2(1,.28f));
                        layer.DrawArc(Vector2.Zero,radius*(1+9*(u-.8f)),0,Mathf.Tau,24,new Color(.87f,1,.65f,.6f*alpha),1.6f,true);
                        layer.DrawSetTransform(Vector2.Zero);
                    }
                }
            }
        };
        layer.CreateTween().SetLoops().TweenMethod(Callable.From<float>(v=>{time=v;layer.QueueRedraw();}),0f,10f,10);
    }

    private static void Sparks(TextureRect stage)
    {
        var sparks=new Node2D {Name="Sparks",Position=stage.Size*new Vector2(.195f,.554f)};
        stage.AddChild(sparks);
        float t=0;
        sparks.Draw+=()=>
        {
            for(int i=0;i<25;i++)
            {
                float u=(t*(8+i%6)/10+i*.38197f)%1;
                var pos=new Vector2(47*Mathf.Sin(i*23)+17*Mathf.Sin(u*6+i)+u*16,-u*(54+i%5*18));
                sparks.DrawLine(pos,pos+new Vector2(-1,3+i%4),new Color(1,.69f,.24f,1-u),2f,true);
            }
        };
        sparks.CreateTween().SetLoops().TweenMethod(Callable.From<float>(v=>{t=v;sparks.QueueRedraw();}),0f,10f,10);
    }

    internal static void Sails(Node parent,Vector2 pivot,float radius,bool distant)
    {
        var hub=new Node2D {Name="VillageSails",Position=pivot,Scale=new Vector2(.92f,1)*radius};
        var wheel=new Node2D {Name="Rotor"};
        var wood=new Color(distant?"463642":"704126");
        var cloth=new Color(distant?"77544a":"ffdc98");
        Vector2[] panel=[new(.205f,-.044f),new(.958f,-.076f),new(.974f,.167f),new(.233f,.074f)];
        wheel.Draw+=()=>
        {
            for(int i=0;i<4;i++){
                wheel.DrawSetTransform(Vector2.Zero,i*Mathf.Pi*.5f);
                wheel.DrawColoredPolygon(panel,cloth);
                wheel.DrawPolyline([..panel,panel[0]],wood,.022f,true);
                wheel.DrawLine(Vector2.Zero,new(1,-.051f),wood,.05f,true);
                for(int j=1;j<=4;j++){
                    float x=.22f+j*.15f;
                    wheel.DrawLine(new(x,-.034f),new(x,.04f+x*.128f),new Color(wood,.65f),.018f,true);
                }
            }
            wheel.DrawCircle(Vector2.Zero,.097f,wood,true,-1,true);
            wheel.DrawCircle(Vector2.Zero,.044f,cloth,true,-1,true);
        };
        hub.AddChild(wheel);
        wheel.Ready+=()=>
        {
            float start=pivot.X*.012f;
            wheel.CreateTween().SetLoops().TweenMethod(Callable.From<float>(v=>
                wheel.Rotation=start+v+.13f*Mathf.Sin(2*v+start)),0f,Mathf.Tau,distant?15:10.8);
        };
        parent.AddChild(hub);
    }
}
